// tests/BankInfinity.Application.UnitTests/Features/Users/VerifyEmailCommandHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Users.Commands.VerifyEmail;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Users;

public class VerifyEmailCommandHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IEmailVerificationTokenService _verificationTokenService = Substitute.For<IEmailVerificationTokenService>();

    private VerifyEmailCommandHandler CreateHandler() => new(_userRepository, _verificationTokenService);

    [Fact]
    public async Task Handle_ValidToken_TransitionsUserToPendingKyc()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, DateTime.UtcNow);

        _verificationTokenService.TryValidateToken("valid-token", out Arg.Any<Guid>())
            .Returns(x =>
            {
                x[1] = user.Id;
                return true;
            });
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var result = await CreateHandler().Handle(new VerifyEmailCommand("valid-token"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        user.Status.Should().Be(UserStatus.PendingKyc);
        _userRepository.Received(1).Update(user);
    }

    [Fact]
    public async Task Handle_InvalidToken_ReturnsValidationErrorWithoutTouchingRepository()
    {
        _verificationTokenService.TryValidateToken(Arg.Any<string>(), out Arg.Any<Guid>()).Returns(false);

        var result = await CreateHandler().Handle(new VerifyEmailCommand("bad-token"), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Validation);
        await _userRepository.DidNotReceiveWithAnyArgs().GetByIdAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_UserNoLongerExists_ReturnsNotFound()
    {
        var userId = Guid.NewGuid();

        _verificationTokenService.TryValidateToken("valid-token", out Arg.Any<Guid>())
            .Returns(x =>
            {
                x[1] = userId;
                return true;
            });
        _userRepository.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns((User?)null);

        var result = await CreateHandler().Handle(new VerifyEmailCommand("valid-token"), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_AlreadyVerifiedUser_ReturnsDomainMappedError()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, DateTime.UtcNow);
        user.VerifyEmail(); // already past PendingEmailVerification

        _verificationTokenService.TryValidateToken("valid-token", out Arg.Any<Guid>())
            .Returns(x =>
            {
                x[1] = user.Id;
                return true;
            });
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var result = await CreateHandler().Handle(new VerifyEmailCommand("valid-token"), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
    }
}
