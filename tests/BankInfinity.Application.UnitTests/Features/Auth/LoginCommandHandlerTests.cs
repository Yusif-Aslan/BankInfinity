// tests/BankInfinity.Application.UnitTests/Features/Auth/LoginCommandHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Auth.Commands.Login;
using BankInfinity.Application.UnitTests.TestSupport;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Auth;

public class LoginCommandHandlerTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IJwtTokenGenerator _jwtTokenGenerator = Substitute.For<IJwtTokenGenerator>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly FakeTransactionScope _transactionScope = new();

    public LoginCommandHandlerTests()
    {
        _unitOfWork.BeginTransactionAsync(Arg.Any<System.Data.IsolationLevel>(), Arg.Any<CancellationToken>()).Returns(_transactionScope);
        _dateTimeProvider.UtcNow.Returns(Now);
        _jwtTokenGenerator.GenerateAccessToken(Arg.Any<User>()).Returns(new GeneratedAccessToken("access-token", Now.AddMinutes(15)));
        _jwtTokenGenerator.GenerateRefreshToken().Returns(new GeneratedRefreshToken("raw-refresh", "hashed-refresh", Now.AddDays(30)));
    }

    public void Dispose()
    {
        _transactionScope.DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    private LoginCommandHandler CreateHandler() =>
        new(_userRepository, _refreshTokenRepository, _unitOfWork, _passwordHasher, _jwtTokenGenerator, _dateTimeProvider);

    private static User CreateActiveUser()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, Now);
        user.VerifyEmail();
        user.ApproveKyc();
        return user;
    }

    private void GivenUser(User user, string correctPassword)
    {
        _userRepository.GetByEmailForUpdateAsync(user.Email.Value, Arg.Any<CancellationToken>()).Returns(user);
        _passwordHasher.Verify(Arg.Any<string>(), user.PasswordHash).Returns(false);
        _passwordHasher.Verify(correctPassword, user.PasswordHash).Returns(true);
    }

    [Fact]
    public async Task Handle_ValidCredentials_ReturnsTokensAndPersistsRefreshToken()
    {
        var user = CreateActiveUser();
        GivenUser(user, "correct-password");

        var command = new LoginCommand(user.Email.Value, "correct-password", "127.0.0.1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.AccessToken.Should().Be("access-token");
        result.Value.RefreshToken.Should().Be("raw-refresh");
        await _refreshTokenRepository.Received(1).AddAsync(Arg.Any<RefreshToken>(), Arg.Any<CancellationToken>());
        _transactionScope.Committed.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_UnknownEmail_ReturnsInvalidCredentialsWithoutRevealingUserExistence()
    {
        _userRepository.GetByEmailForUpdateAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        var command = new LoginCommand("nobody@example.com", "whatever", null);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.User.InvalidCredentials);
        _transactionScope.Committed.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WrongPassword_ReturnsSameErrorAsUnknownEmailAndCommitsTheFailedAttempt()
    {
        var user = CreateActiveUser();
        GivenUser(user, "correct-password");

        var command = new LoginCommand(user.Email.Value, "wrong-password", null);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.User.InvalidCredentials);
        user.FailedLoginAttempts.Should().Be(1);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _transactionScope.Committed.Should().BeTrue();
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_FifthWrongPassword_LocksTheAccountOut()
    {
        var user = CreateActiveUser();
        GivenUser(user, "correct-password");

        for (var attempt = 1; attempt < User.MaxFailedLoginAttempts; attempt++)
            user.RegisterFailedLogin(Now);

        var command = new LoginCommand(user.Email.Value, "wrong-password", null);
        await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        user.IsLockedOut(Now).Should().BeTrue();
        user.LockoutEndUtc.Should().Be(Now + User.LockoutDuration);
    }

    [Fact]
    public async Task Handle_LockedOutUserWithCorrectPassword_ReturnsInvalidCredentialsAndIssuesNoTokens()
    {
        var user = CreateActiveUser();
        GivenUser(user, "correct-password");

        for (var attempt = 0; attempt < User.MaxFailedLoginAttempts; attempt++)
            user.RegisterFailedLogin(Now);

        var command = new LoginCommand(user.Email.Value, "correct-password", null);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.User.InvalidCredentials);
        _jwtTokenGenerator.DidNotReceiveWithAnyArgs().GenerateAccessToken(default!);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, TestContext.Current.CancellationToken);
        _transactionScope.Committed.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_AfterLockoutExpires_CorrectPasswordSucceedsAndResetsTheCounter()
    {
        var user = CreateActiveUser();
        GivenUser(user, "correct-password");

        for (var attempt = 0; attempt < User.MaxFailedLoginAttempts + 1; attempt++)
            user.RegisterFailedLogin(Now);

        _dateTimeProvider.UtcNow.Returns(Now + User.LockoutDuration);

        var command = new LoginCommand(user.Email.Value, "correct-password", null);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        user.FailedLoginAttempts.Should().Be(0);
        user.LockoutEndUtc.Should().BeNull();
    }

    [Fact]
    public async Task Handle_AccountNotActive_ReturnsForbidden()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, Now);
        GivenUser(user, "correct-password");

        var command = new LoginCommand(user.Email.Value, "correct-password", null);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
        _transactionScope.Committed.Should().BeFalse();
    }
}
