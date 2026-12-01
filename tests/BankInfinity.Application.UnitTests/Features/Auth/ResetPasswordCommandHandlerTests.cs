// tests/BankInfinity.Application.UnitTests/Features/Auth/ResetPasswordCommandHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Auth.Commands.ResetPassword;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Auth;

public class ResetPasswordCommandHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly IPasswordResetTokenService _tokenService = Substitute.For<IPasswordResetTokenService>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();

    public ResetPasswordCommandHandlerTests()
    {
        _passwordHasher.Hash(Arg.Any<string>()).Returns("new-hash");
    }

    private ResetPasswordCommandHandler CreateHandler() =>
        new(_userRepository, _refreshTokenRepository, _tokenService, _passwordHasher);

    private User ArrangeUserForToken(string token, bool valid)
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "old-hash", TermsOfService.CurrentVersion, DateTime.UtcNow);

        _tokenService.TryReadUserId(token, out Arg.Any<Guid>())
            .Returns(x =>
            {
                x[1] = user.Id;
                return true;
            });
        _tokenService.IsValid(token, user.Id, "old-hash").Returns(valid);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        return user;
    }

    [Fact]
    public async Task Handle_ValidToken_ChangesPasswordAndRevokesSessions()
    {
        var user = ArrangeUserForToken("token", valid: true);

        var result = await CreateHandler().Handle(new ResetPasswordCommand("token", "NewPassword123"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        user.PasswordHash.Should().Be("new-hash");
        _userRepository.Received(1).Update(user);
        await _refreshTokenRepository.Received(1).RevokeAllForUserAsync(user.Id, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_TokenFailsSignatureOrExpiry_ReturnsInvalidResetToken()
    {
        var user = ArrangeUserForToken("token", valid: false);

        var result = await CreateHandler().Handle(new ResetPasswordCommand("token", "NewPassword123"), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.User.InvalidResetToken);
        user.PasswordHash.Should().Be("old-hash");
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().RevokeAllForUserAsync(default, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_MalformedToken_ReturnsInvalidResetTokenWithoutLoadingUser()
    {
        _tokenService.TryReadUserId(Arg.Any<string>(), out Arg.Any<Guid>()).Returns(false);

        var result = await CreateHandler().Handle(new ResetPasswordCommand("garbage", "NewPassword123"), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.User.InvalidResetToken);
        await _userRepository.DidNotReceiveWithAnyArgs().GetByIdAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_UnknownUser_ReturnsSameInvalidResetTokenError()
    {
        var userId = Guid.NewGuid();
        _tokenService.TryReadUserId("token", out Arg.Any<Guid>())
            .Returns(x =>
            {
                x[1] = userId;
                return true;
            });
        _userRepository.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns((User?)null);

        var result = await CreateHandler().Handle(new ResetPasswordCommand("token", "NewPassword123"), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.User.InvalidResetToken);
    }
}
