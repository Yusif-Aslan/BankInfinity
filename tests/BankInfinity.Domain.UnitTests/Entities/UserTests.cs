// tests/BankInfinity.Domain.UnitTests/Entities/UserTests.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.Entities;

public class UserTests
{
    private static User CreateUser() =>
        User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password");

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
        var act = () => User.Register("   ", EmailAddress.Create("ada@example.com"), "hashed-password");

        act.Should().Throw<DomainValidationException>();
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
