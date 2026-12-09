// tests/BankInfinity.Domain.UnitTests/Entities/UserTests.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.Entities;

public class UserTests
{
    private const string TermsVersion = "2026-12-01";

    private static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private static User CreateUser() =>
        User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsVersion, Now);

    [Fact]
    public void Register_CreatesPendingEmailVerificationCustomer()
    {
        var user = CreateUser();

        user.Status.Should().Be(UserStatus.PendingEmailVerification);
        user.Role.Should().Be(UserRole.Customer);
    }

    [Fact]
    public void Register_WithEmptyFullName_ThrowsDomainValidationException()
    {
        var act = () => User.Register("   ", EmailAddress.Create("ada@example.com"), "hashed-password", TermsVersion, Now);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Register_RecordsAcceptedTermsVersionAndTime()
    {
        var user = CreateUser();

        user.TermsVersion.Should().Be(TermsVersion);
        user.TermsAcceptedAtUtc.Should().Be(Now);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Register_WithoutTermsVersion_ThrowsDomainValidationException(string termsVersion)
    {
        var act = () => User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", termsVersion, Now);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Register_WithoutTermsAcceptanceTime_ThrowsDomainValidationException()
    {
        var act = () => User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsVersion, default);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void CreateAdministrator_CreatesActiveAdminWithAcceptedTerms()
    {
        var admin = User.CreateAdministrator(" Grace Hopper ", EmailAddress.Create("grace@example.com"), "hashed-password", TermsVersion, Now);

        admin.Role.Should().Be(UserRole.Admin);
        admin.Status.Should().Be(UserStatus.Active);
        admin.FullName.Should().Be("Grace Hopper");
        admin.TermsVersion.Should().Be(TermsVersion);
        admin.TermsAcceptedAtUtc.Should().Be(Now);
    }

    [Theory]
    [InlineData("", "hashed-password", TermsVersion)]
    [InlineData("Grace Hopper", " ", TermsVersion)]
    [InlineData("Grace Hopper", "hashed-password", "")]
    public void CreateAdministrator_WithMissingInput_ThrowsDomainValidationException(
        string fullName,
        string passwordHash,
        string termsVersion)
    {
        var act = () => User.CreateAdministrator(fullName, EmailAddress.Create("grace@example.com"), passwordHash, termsVersion, Now);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void CreateAdministrator_WithoutTermsAcceptanceTime_ThrowsDomainValidationException()
    {
        var act = () => User.CreateAdministrator("Grace Hopper", EmailAddress.Create("grace@example.com"), "hashed-password", TermsVersion, default);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void RegisterFailedLogin_BelowThreshold_CountsWithoutLockingOut()
    {
        var user = CreateUser();

        for (var attempt = 1; attempt < User.MaxFailedLoginAttempts; attempt++)
            user.RegisterFailedLogin(Now);

        user.FailedLoginAttempts.Should().Be(User.MaxFailedLoginAttempts - 1);
        user.LockoutEndUtc.Should().BeNull();
        user.IsLockedOut(Now).Should().BeFalse();
    }

    [Fact]
    public void RegisterFailedLogin_AtThreshold_LocksOutForLockoutDurationAndResetsCounter()
    {
        var user = CreateUser();

        for (var attempt = 0; attempt < User.MaxFailedLoginAttempts; attempt++)
            user.RegisterFailedLogin(Now);

        user.LockoutEndUtc.Should().Be(Now + User.LockoutDuration);
        user.FailedLoginAttempts.Should().Be(0);
    }

    [Fact]
    public void IsLockedOut_IsTrueUntilLockoutEndsAndFalseFromThen()
    {
        var user = CreateUser();

        for (var attempt = 0; attempt < User.MaxFailedLoginAttempts; attempt++)
            user.RegisterFailedLogin(Now);

        user.IsLockedOut(Now + User.LockoutDuration - TimeSpan.FromSeconds(1)).Should().BeTrue();
        user.IsLockedOut(Now + User.LockoutDuration).Should().BeFalse();
    }

    [Fact]
    public void RegisterSuccessfulLogin_ResetsCounterAndLockout()
    {
        var user = CreateUser();

        for (var attempt = 0; attempt < User.MaxFailedLoginAttempts + 2; attempt++)
            user.RegisterFailedLogin(Now);

        user.RegisterSuccessfulLogin();

        user.FailedLoginAttempts.Should().Be(0);
        user.LockoutEndUtc.Should().BeNull();
        user.IsLockedOut(Now).Should().BeFalse();
    }

    [Fact]
    public void ChangePassword_ReplacesHash()
    {
        var user = CreateUser();

        user.ChangePassword("new-hash");

        user.PasswordHash.Should().Be("new-hash");
    }

    [Fact]
    public void ChangePassword_OnClosedUser_Throws()
    {
        var user = CreateUser();
        user.Close();

        var act = () => user.ChangePassword("new-hash");

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void ChangePassword_WithEmptyHash_Throws()
    {
        var act = () => CreateUser().ChangePassword(" ");

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void FullValidTransitionSequence_Succeeds()
    {
        var user = CreateUser();

        user.VerifyEmail();
        user.Status.Should().Be(UserStatus.PendingKyc);

        user.ApproveKyc();
        user.Status.Should().Be(UserStatus.Active);

        user.Suspend();
        user.Status.Should().Be(UserStatus.Suspended);
    }

    [Fact]
    public void VerifyEmail_WhenNotPendingEmailVerification_ThrowsInvalidUserStateTransitionException()
    {
        var user = CreateUser();
        user.VerifyEmail();

        var act = () => user.VerifyEmail();

        act.Should().Throw<InvalidUserStateTransitionException>();
    }

    [Fact]
    public void ApproveKyc_WhenNotPendingKyc_ThrowsInvalidUserStateTransitionException()
    {
        var user = CreateUser();

        var act = () => user.ApproveKyc();

        act.Should().Throw<InvalidUserStateTransitionException>();
    }

    [Fact]
    public void Suspend_FromActive_Succeeds()
    {
        var user = CreateUser();
        user.VerifyEmail();
        user.ApproveKyc();

        user.Suspend();

        user.Status.Should().Be(UserStatus.Suspended);
    }

    [Fact]
    public void Suspend_FromPendingEmailVerification_ThrowsInvalidUserStateTransitionException()
    {
        var user = CreateUser();

        var act = () => user.Suspend();

        act.Should().Throw<InvalidUserStateTransitionException>();
    }

    [Fact]
    public void Close_FromAnyNonClosedState_Succeeds()
    {
        var user = CreateUser();

        user.Close();

        user.Status.Should().Be(UserStatus.Closed);
    }

    [Fact]
    public void Close_WhenAlreadyClosed_ThrowsInvalidUserStateTransitionException()
    {
        var user = CreateUser();
        user.Close();

        var act = () => user.Close();

        act.Should().Throw<InvalidUserStateTransitionException>();
    }
}
