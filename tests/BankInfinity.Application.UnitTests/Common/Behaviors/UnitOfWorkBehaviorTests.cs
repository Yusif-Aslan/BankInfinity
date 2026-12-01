// tests/BankInfinity.Application.UnitTests/Common/Behaviors/UnitOfWorkBehaviorTests.cs
using System.Data;
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Behaviors;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Common.Behaviors;

public class UnitOfWorkBehaviorTests
{
    // Public for the same reason as in IdempotencyBehaviorTests: the logger proxy closes over it.
    public sealed record TransactionalCommand : ITransactionalCommand;

    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ITransactionScope _transaction = Substitute.For<ITransactionScope>();

    public UnitOfWorkBehaviorTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<IsolationLevel>(), Arg.Any<CancellationToken>()).Returns(_transaction);
    }

    private UnitOfWorkBehavior<TransactionalCommand, Result<Guid>> CreateBehavior() =>
        new(_unitOfWork, Substitute.For<ILogger<UnitOfWorkBehavior<TransactionalCommand, Result<Guid>>>>());

    private void SaveChangesThrowsUniqueViolation(string constraintName) =>
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new UniqueConstraintViolationException(constraintName));

    [Fact]
    public async Task Handle_MappedUniqueConstraintViolation_ReturnsMappedConflictAndRollsBack()
    {
        SaveChangesThrowsUniqueViolation("IX_Accounts_UserId_Type_Currency_Open");

        var result = await CreateBehavior().Handle(
            new TransactionalCommand(),
            () => Task.FromResult(Result.Success(Guid.NewGuid())),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.Account.AlreadyExists);
        await _transaction.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnmappedUniqueConstraintViolation_RethrowsAndRollsBack()
    {
        SaveChangesThrowsUniqueViolation("IX_Users_Email");

        var act = () => CreateBehavior().Handle(
            new TransactionalCommand(),
            () => Task.FromResult(Result.Success(Guid.NewGuid())),
            TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<UniqueConstraintViolationException>())
            .Which.ConstraintName.Should().Be("IX_Users_Email");
        await _transaction.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }
}
