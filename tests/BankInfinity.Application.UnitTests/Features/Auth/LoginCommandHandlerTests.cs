// tests/BankInfinity.Application.UnitTests/Features/Auth/LoginCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Auth.Commands.Login;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Auth;

public class LoginCommandHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IJwtTokenGenerator _jwtTokenGenerator = Substitute.For<IJwtTokenGenerator>();

    private LoginCommandHandler CreateHandler() =>
        new(_userRepository, _refreshTokenRepository, _passwordHasher, _jwtTokenGenerator);

    private static User CreateActiveUser()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password");
        user.VerifyEmail();
        user.ApproveKyc();
        return user;
    }

    [Fact]
    public async Task Handle_ValidCredentials_ReturnsTokensAndPersistsRefreshToken()
    {
        var user = CreateActiveUser();
        _userRepository.GetByEmailAsync(user.Email.Value, Arg.Any<CancellationToken>()).Returns(user);
        _passwordHasher.Verify("correct-password", user.PasswordHash).Returns(true);
        _jwtTokenGenerator.GenerateAccessToken(user).Returns(new GeneratedAccessToken("access-token", DateTime.UtcNow.AddMinutes(15)));
        _jwtTokenGenerator.GenerateRefreshToken().Returns(new GeneratedRefreshToken("raw-refresh", "hashed-refresh", DateTime.UtcNow.AddDays(30)));

        var command = new LoginCommand(user.Email.Value, "correct-password", "127.0.0.1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.AccessToken.Should().Be("access-token");
        result.Value.RefreshToken.Should().Be("raw-refresh");
        await _refreshTokenRepository.Received(1).AddAsync(Arg.Any<RefreshToken>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownEmail_ReturnsInvalidCredentialsWithoutRevealingUserExistence()
    {
        _userRepository.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        var command = new LoginCommand("nobody@example.com", "whatever", null);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.User.InvalidCredentials);
    }

    [Fact]
    public async Task Handle_WrongPassword_ReturnsSameErrorAsUnknownEmail()
    {
        var user = CreateActiveUser();
        _userRepository.GetByEmailAsync(user.Email.Value, Arg.Any<CancellationToken>()).Returns(user);
        _passwordHasher.Verify("wrong-password", user.PasswordHash).Returns(false);

        var command = new LoginCommand(user.Email.Value, "wrong-password", null);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.User.InvalidCredentials);
    }

    [Fact]
    public async Task Handle_AccountNotActive_ReturnsForbidden()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password");
        _userRepository.GetByEmailAsync(user.Email.Value, Arg.Any<CancellationToken>()).Returns(user);
        _passwordHasher.Verify("correct-password", user.PasswordHash).Returns(true);

        var command = new LoginCommand(user.Email.Value, "correct-password", null);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
    }
}
