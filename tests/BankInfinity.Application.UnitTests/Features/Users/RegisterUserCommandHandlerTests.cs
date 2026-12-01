// tests/BankInfinity.Application.UnitTests/Features/Users/RegisterUserCommandHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Users.Commands.RegisterUser;
using BankInfinity.Application.UnitTests.TestSupport;
using BankInfinity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Features.Users;

public class RegisterUserCommandHandlerTests : IDisposable
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IEventPublisher _eventPublisher = Substitute.For<IEventPublisher>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IEmailVerificationTokenService _verificationTokenService = Substitute.For<IEmailVerificationTokenService>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly ICorrelationIdAccessor _correlationIdAccessor = Substitute.For<ICorrelationIdAccessor>();
    private readonly ILogger<RegisterUserCommandHandler> _logger = Substitute.For<ILogger<RegisterUserCommandHandler>>();
    private readonly FakeTransactionScope _transactionScope = new();

    public RegisterUserCommandHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<System.Data.IsolationLevel>(), Arg.Any<CancellationToken>()).Returns(_transactionScope);
        _dateTimeProvider.UtcNow.Returns(DateTime.UtcNow);
        _correlationIdAccessor.CorrelationId.Returns("test-correlation-id");
        _passwordHasher.Hash(Arg.Any<string>()).Returns("hashed-password");
        _verificationTokenService.GenerateToken(Arg.Any<Guid>(), Arg.Any<DateTime>()).Returns("verification-token");
    }

    public void Dispose()
    {
        _transactionScope.DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    private RegisterUserCommandHandler CreateHandler() => new(
        _userRepository, _unitOfWork, _eventPublisher, _passwordHasher, _verificationTokenService,
        _dateTimeProvider, _correlationIdAccessor, _logger);

    [Fact]
    public async Task Handle_NewEmail_RegistersUserAndPublishesUserRegisteredEvent()
    {
        _userRepository.EmailExistsAsync("ada@example.com", Arg.Any<CancellationToken>()).Returns(false);

        var command = new RegisterUserCommand("Ada Lovelace", "ada@example.com", "SuperSecret123!", AcceptTerms: true);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Email.Should().Be("ada@example.com");
        await _userRepository.Received(1).AddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>());
        _transactionScope.Committed.Should().BeTrue();
        await _eventPublisher.Received(1).PublishAsync(Arg.Any<UserRegisteredEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NewEmail_RecordsCurrentTermsVersionAndAcceptanceTime()
    {
        var now = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        _dateTimeProvider.UtcNow.Returns(now);
        _userRepository.EmailExistsAsync("ada@example.com", Arg.Any<CancellationToken>()).Returns(false);

        var command = new RegisterUserCommand("Ada Lovelace", "ada@example.com", "SuperSecret123!", AcceptTerms: true);
        await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        await _userRepository.Received(1).AddAsync(
            Arg.Is<User>(u => u.TermsVersion == TermsOfService.CurrentVersion && u.TermsAcceptedAtUtc == now),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_EmailAlreadyUsed_ReturnsConflictWithoutStartingTransaction()
    {
        _userRepository.EmailExistsAsync("ada@example.com", Arg.Any<CancellationToken>()).Returns(true);

        var command = new RegisterUserCommand("Ada Lovelace", "ada@example.com", "SuperSecret123!", AcceptTerms: true);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.User.EmailAlreadyUsed);
        await _unitOfWork.DidNotReceiveWithAnyArgs().BeginTransactionAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_InvalidEmailFormat_RollsBackAndReturnsValidationError()
    {
        _userRepository.EmailExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var command = new RegisterUserCommand("Ada Lovelace", "not-an-email", "SuperSecret123!", AcceptTerms: true);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Validation);
        _transactionScope.RolledBack.Should().BeTrue();
    }
}
