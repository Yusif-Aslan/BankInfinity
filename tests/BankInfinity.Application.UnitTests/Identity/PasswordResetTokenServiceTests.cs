// tests/BankInfinity.Application.UnitTests/Identity/PasswordResetTokenServiceTests.cs
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Infrastructure.Identity;
using BankInfinity.Infrastructure.Notifications;
using Microsoft.Extensions.Options;

namespace BankInfinity.Application.UnitTests.Identity;

public class PasswordResetTokenServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly PasswordResetTokenService _service;
    private readonly Guid _userId = Guid.NewGuid();

    public PasswordResetTokenServiceTests()
    {
        _clock.UtcNow.Returns(Now);
        _service = new PasswordResetTokenService(
            Options.Create(new JwtOptions { SigningKey = "unit-test-signing-key-at-least-32-characters-long" }),
            _clock);
    }

    [Fact]
    public void RoundTrip_ValidTokenValidatesAndExposesUserId()
    {
        var token = _service.GenerateToken(_userId, "hash-1", Now.AddHours(1));

        _service.TryReadUserId(token, out var userId).Should().BeTrue();
        userId.Should().Be(_userId);
        _service.IsValid(token, _userId, "hash-1").Should().BeTrue();
    }

    [Fact]
    public void IsValid_AfterPasswordChanged_IsFalse_SoLinkIsSingleUse()
    {
        var token = _service.GenerateToken(_userId, "hash-1", Now.AddHours(1));

        _service.IsValid(token, _userId, "hash-2").Should().BeFalse();
    }

    [Fact]
    public void IsValid_AfterExpiry_IsFalse()
    {
        var token = _service.GenerateToken(_userId, "hash-1", Now.AddHours(1));
        _clock.UtcNow.Returns(Now.AddHours(1).AddSeconds(1));

        _service.IsValid(token, _userId, "hash-1").Should().BeFalse();
    }

    [Fact]
    public void IsValid_ForDifferentUser_IsFalse()
    {
        var token = _service.GenerateToken(_userId, "hash-1", Now.AddHours(1));

        _service.IsValid(token, Guid.NewGuid(), "hash-1").Should().BeFalse();
    }

    [Fact]
    public void EmailVerificationToken_IsNotAcceptedAsResetToken()
    {
        var verification = new EmailVerificationTokenService(
            Options.Create(new JwtOptions { SigningKey = "unit-test-signing-key-at-least-32-characters-long" }));
        var token = verification.GenerateToken(_userId, Now.AddHours(1));

        _service.IsValid(token, _userId, "hash-1").Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-base64!!")]
    [InlineData("Zm9v")] // "foo"
    public void Malformed_IsRejected(string token)
    {
        _service.TryReadUserId(token, out _).Should().BeFalse();
        _service.IsValid(token, _userId, "hash-1").Should().BeFalse();
    }

    [Fact]
    public void FrontendLinkBuilder_BuildsClickableUrlWithEscapedToken()
    {
        var links = new FrontendLinkBuilder(Options.Create(new FrontendOptions { BaseUrl = "https://app.example.com/" }));

        links.ResetPassword("a+b/c=").AbsoluteUri.Should().Be("https://app.example.com/reset-password?token=a%2Bb%2Fc%3D");
        links.VerifyEmail("abc").AbsoluteUri.Should().Be("https://app.example.com/verify-email?token=abc");
    }
}
