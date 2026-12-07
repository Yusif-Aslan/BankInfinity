// tests/BankInfinity.Application.UnitTests/Features/Transfers/TransferFundsCommandHandlerTests.cs
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Transfers.Commands.TransferFunds;
using BankInfinity.Application.UnitTests.TestSupport;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Features.Transfers;

public class TransferFundsCommandHandlerTests : IDisposable
{
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ITransactionRepository _transactionRepository = Substitute.For<ITransactionRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IEventPublisher _eventPublisher = Substitute.For<IEventPublisher>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly ICorrelationIdAccessor _correlationIdAccessor = Substitute.For<ICorrelationIdAccessor>();
    private readonly ILogger<TransferFundsCommandHandler> _logger = Substitute.For<ILogger<TransferFundsCommandHandler>>();
    private readonly FakeTransactionScope _transactionScope = new();

    public TransferFundsCommandHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<System.Data.IsolationLevel>(), Arg.Any<CancellationToken>())
            .Returns(_transactionScope);
        _dateTimeProvider.UtcNow.Returns(DateTime.UtcNow);
        _correlationIdAccessor.CorrelationId.Returns("test-correlation-id");
    }

    public void Dispose()
    {
        _transactionScope.DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    private TransferFundsCommandHandler CreateHandler() => new(
        _accountRepository,
        _transactionRepository,
        _unitOfWork,
        _eventPublisher,
        _currentUser,
        _dateTimeProvider,
        _correlationIdAccessor,
        _logger);

    private static Account CreateFundedAccount(Guid userId, decimal balance, Currency currency = Currency.Usd)
    {
        var account = Account.Open(userId, AccountType.Checking, currency);

        if (balance > 0)
            account.Credit(Money.Create(balance, currency), "seed", null, TransactionType.Deposit);

        return account;
    }

    [Fact]
    public async Task Handle_SuccessfulTransfer_DebitsSenderCreditsReceiverAndPublishesEvent()
    {
        var callerId = Guid.NewGuid();
        var sender = CreateFundedAccount(callerId, 500m);
        var receiver = CreateFundedAccount(Guid.NewGuid(), 100m);

        _currentUser.UserId.Returns(callerId);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([sender, receiver]);

        var command = new TransferFundsCommand(sender.Id, receiver.Id, 150m, "rent", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        sender.Balance.Amount.Should().Be(350m);
        receiver.Balance.Amount.Should().Be(250m);
        _transactionScope.Committed.Should().BeTrue();
        await _eventPublisher.Received(1).PublishAsync(Arg.Any<TransferCompletedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Unauthenticated_ReturnsUnauthorizedWithoutStartingTransaction()
    {
        _currentUser.UserId.Returns((Guid?)null);

        var command = new TransferFundsCommand(Guid.NewGuid(), Guid.NewGuid(), 50m, "x", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Unauthorized);
        await _unitOfWork.DidNotReceiveWithAnyArgs().BeginTransactionAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_AccountsNotFound_RollsBackAndReturnsNotFound()
    {
        var callerId = Guid.NewGuid();
        var sender = CreateFundedAccount(callerId, 500m);

        _currentUser.UserId.Returns(callerId);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([sender]); // only one account found

        var command = new TransferFundsCommand(sender.Id, Guid.NewGuid(), 50m, "x", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        _transactionScope.RolledBack.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_CallerDoesNotOwnSenderAccount_RollsBackAndReturnsForbidden()
    {
        var callerId = Guid.NewGuid();
        var actualOwnerId = Guid.NewGuid();
        var sender = CreateFundedAccount(actualOwnerId, 500m);
        var receiver = CreateFundedAccount(Guid.NewGuid(), 100m);

        _currentUser.UserId.Returns(callerId);
        _currentUser.IsInRole(UserRole.Admin).Returns(false);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([sender, receiver]);

        var command = new TransferFundsCommand(sender.Id, receiver.Id, 50m, "x", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
        _transactionScope.RolledBack.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_CurrencyMismatch_RollsBackAndReturnsValidationError()
    {
        var callerId = Guid.NewGuid();
        var sender = CreateFundedAccount(callerId, 500m, Currency.Usd);
        var receiver = CreateFundedAccount(Guid.NewGuid(), 100m, Currency.Eur);

        _currentUser.UserId.Returns(callerId);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([sender, receiver]);

        var command = new TransferFundsCommand(sender.Id, receiver.Id, 50m, "x", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be(ErrorCodes.Account.CurrencyMismatch);
        _transactionScope.RolledBack.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_InsufficientFunds_RollsBackAndMapsDomainExceptionToConflict()
    {
        var callerId = Guid.NewGuid();
        var sender = CreateFundedAccount(callerId, 10m);
        var receiver = CreateFundedAccount(Guid.NewGuid(), 100m);

        _currentUser.UserId.Returns(callerId);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([sender, receiver]);

        var command = new TransferFundsCommand(sender.Id, receiver.Id, 10_000m, "x", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.Transfer.InsufficientFunds);
        _transactionScope.RolledBack.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ConcurrencyConflictOnSave_RollsBackAndReturnsConflictWithoutRethrow()
    {
        var callerId = Guid.NewGuid();
        var sender = CreateFundedAccount(callerId, 500m);
        var receiver = CreateFundedAccount(Guid.NewGuid(), 100m);

        _currentUser.UserId.Returns(callerId);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([sender, receiver]);
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new ConcurrencyConflictException("stale row version"));

        var command = new TransferFundsCommand(sender.Id, receiver.Id, 50m, "x", "key-1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.Account.ConcurrencyConflict);
        _transactionScope.RolledBack.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_SuccessfulTransfer_WritesEventBeforeSavingSoItSharesTheTransferTransaction()
    {
        var callerId = Guid.NewGuid();
        var sender = CreateFundedAccount(callerId, 500m);
        var receiver = CreateFundedAccount(Guid.NewGuid(), 100m);

        _currentUser.UserId.Returns(callerId);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([sender, receiver]);

        var command = new TransferFundsCommand(sender.Id, receiver.Id, 50m, "x", "key-1");
        await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            _eventPublisher.PublishAsync(
                Arg.Is<TransferCompletedEvent>(e => e.SenderAccountId == sender.Id && e.Amount == 50m),
                Arg.Any<CancellationToken>());
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_ConcurrencyConflictOnSave_RollsBackTheTransactionHoldingTheOutboxRow()
    {
        var callerId = Guid.NewGuid();
        var sender = CreateFundedAccount(callerId, 500m);
        var receiver = CreateFundedAccount(Guid.NewGuid(), 100m);

        _currentUser.UserId.Returns(callerId);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([sender, receiver]);
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new ConcurrencyConflictException("stale row version"));

        var command = new TransferFundsCommand(sender.Id, receiver.Id, 50m, "x", "key-1");
        await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        await _eventPublisher.Received(1).PublishAsync(Arg.Any<TransferCompletedEvent>(), Arg.Any<CancellationToken>());
        _transactionScope.RolledBack.Should().BeTrue();
        _transactionScope.Committed.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_InsufficientFunds_PublishesNothing()
    {
        var callerId = Guid.NewGuid();
        var sender = CreateFundedAccount(callerId, 10m);
        var receiver = CreateFundedAccount(Guid.NewGuid(), 100m);

        _currentUser.UserId.Returns(callerId);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([sender, receiver]);

        var command = new TransferFundsCommand(sender.Id, receiver.Id, 10_000m, "x", "key-1");
        await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        await _eventPublisher.DidNotReceiveWithAnyArgs().PublishAsync<TransferCompletedEvent>(default!, TestContext.Current.CancellationToken);
    }
}
