// tests/BankInfinity.Application.UnitTests/Features/Auth/RequestPasswordResetCommandHandlerTests.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Features.Auth.Commands.RequestPasswordReset;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Auth;

public class RequestPasswordResetCommandHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IEventPublisher _eventPublisher = Substitute.For<IEventPublisher>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly ICorrelationIdAccessor _correlationIdAccessor = Substitute.For<ICorrelationIdAccessor>();

    public RequestPasswordResetCommandHandlerTests()
    {
        _dateTimeProvider.UtcNow.Returns(Now);
        _correlationIdAccessor.CorrelationId.Returns("test-correlation-id");
    }

    private RequestPasswordResetCommandHandler CreateHandler() =>
        new(_userRepository, _eventPublisher, _dateTimeProvider, _correlationIdAccessor);

    private static User CreateUser() =>
        User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, DateTime.UtcNow);

    [Fact]
    public void Command_IsTransactional_SoTheOutboxRowIsSavedWithTheRequest()
    {
        new RequestPasswordResetCommand("ada@example.com").Should().BeAssignableTo<ITransactionalCommand>();
    }

    [Fact]
    public async Task Handle_KnownEmail_PublishesEventWithOneHourExpiryAndNoToken()
    {
        var user = CreateUser();
        _userRepository.GetByEmailAsync("ada@example.com", Arg.Any<CancellationToken>()).Returns(user);

        var result = await CreateHandler().Handle(new RequestPasswordResetCommand("ada@example.com"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        await _eventPublisher.Received(1).PublishAsync(
            Arg.Is<PasswordResetRequestedEvent>(e =>
                e.UserId == user.Id
                && e.Email == "ada@example.com"
                && e.ExpiresAtUtc == Now.AddHours(1)
                && e.CorrelationId == "test-correlation-id"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownEmail_SucceedsWithoutPublishing()
    {
        _userRepository.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        var result = await CreateHandler().Handle(new RequestPasswordResetCommand("nobody@example.com"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        await _eventPublisher.DidNotReceiveWithAnyArgs().PublishAsync<PasswordResetRequestedEvent>(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_ClosedUser_SucceedsWithoutPublishing()
    {
        var user = CreateUser();
        user.Close();
        _userRepository.GetByEmailAsync("ada@example.com", Arg.Any<CancellationToken>()).Returns(user);

        var result = await CreateHandler().Handle(new RequestPasswordResetCommand("ada@example.com"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        await _eventPublisher.DidNotReceiveWithAnyArgs().PublishAsync<PasswordResetRequestedEvent>(default!, TestContext.Current.CancellationToken);
    }
}
