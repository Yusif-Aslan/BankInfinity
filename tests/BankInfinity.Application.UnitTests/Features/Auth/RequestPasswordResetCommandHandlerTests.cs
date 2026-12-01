// tests/BankInfinity.Application.UnitTests/Features/Auth/RequestPasswordResetCommandHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Features.Auth.Commands.RequestPasswordReset;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Features.Auth;

public class RequestPasswordResetCommandHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IPasswordResetTokenService _tokenService = Substitute.For<IPasswordResetTokenService>();
    private readonly IEventPublisher _eventPublisher = Substitute.For<IEventPublisher>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly ICorrelationIdAccessor _correlationIdAccessor = Substitute.For<ICorrelationIdAccessor>();
    private readonly ILogger<RequestPasswordResetCommandHandler> _logger = Substitute.For<ILogger<RequestPasswordResetCommandHandler>>();

    public RequestPasswordResetCommandHandlerTests()
    {
        _dateTimeProvider.UtcNow.Returns(DateTime.UtcNow);
        _correlationIdAccessor.CorrelationId.Returns("test-correlation-id");
        _tokenService.GenerateToken(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTime>()).Returns("reset-token");
    }

    private RequestPasswordResetCommandHandler CreateHandler() =>
        new(_userRepository, _tokenService, _eventPublisher, _dateTimeProvider, _correlationIdAccessor, _logger);

    private static User CreateUser() =>
        User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, DateTime.UtcNow);

    [Fact]
    public async Task Handle_KnownEmail_PublishesEventWithTokenBoundToCurrentHash()
    {
        var user = CreateUser();
        _userRepository.GetByEmailAsync("ada@example.com", Arg.Any<CancellationToken>()).Returns(user);

        var result = await CreateHandler().Handle(new RequestPasswordResetCommand("ada@example.com"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        _tokenService.Received(1).GenerateToken(user.Id, "hashed-password", Arg.Any<DateTime>());
        await _eventPublisher.Received(1).PublishAsync(
            Arg.Is<PasswordResetRequestedEvent>(e => e.UserId == user.Id && e.ResetToken == "reset-token" && e.Email == "ada@example.com"),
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

    [Fact]
    public async Task Handle_BrokerDown_StillSucceeds()
    {
        _userRepository.GetByEmailAsync("ada@example.com", Arg.Any<CancellationToken>()).Returns(CreateUser());
        _eventPublisher
            .PublishAsync(Arg.Any<PasswordResetRequestedEvent>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new ExternalServiceException("RabbitMq", "down")));

        var result = await CreateHandler().Handle(new RequestPasswordResetCommand("ada@example.com"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }
}
