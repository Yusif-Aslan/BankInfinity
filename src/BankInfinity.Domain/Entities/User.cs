// src/BankInfinity.Domain/Entities/User.cs
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Domain.Entities;

public sealed class User : AuditableEntity, IAggregateRoot
{
    private User() { } // EF Core

    public const int MaxFailedLoginAttempts = 5;

    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private User(
        string fullName,
        EmailAddress email,
        string passwordHash,
        UserRole role,
        UserStatus status,
        string termsVersion,
        DateTime termsAcceptedAtUtc)
    {
        FullName = fullName;
        Email = email;
        PasswordHash = passwordHash;
        Role = role;
        Status = status;
        TermsVersion = termsVersion;
        TermsAcceptedAtUtc = termsAcceptedAtUtc;
    }

    public string FullName { get; private set; } = string.Empty;

    public EmailAddress Email { get; private set; } = null!;

    public string PasswordHash { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    public UserStatus Status { get; private set; }

    public int FailedLoginAttempts { get; private set; }

    public DateTime? LockoutEndUtc { get; private set; }

    /// <summary>Null only for users registered before consent was recorded.</summary>
    public string? TermsVersion { get; private set; }

    public DateTime? TermsAcceptedAtUtc { get; private set; }

    public static User Register(
        string fullName,
        EmailAddress email,
        string passwordHash,
        string termsVersion,
        DateTime termsAcceptedAtUtc) =>
        Create(fullName, email, passwordHash, UserRole.Customer, UserStatus.PendingEmailVerification, termsVersion, termsAcceptedAtUtc);

    /// <summary>
    /// An administrator provisioned by the operator rather than through self-registration: the
    /// operator vouches for the address and the identity, so onboarding starts complete.
    /// </summary>
    public static User CreateAdministrator(
        string fullName,
        EmailAddress email,
        string passwordHash,
        string termsVersion,
        DateTime termsAcceptedAtUtc) =>
        Create(fullName, email, passwordHash, UserRole.Admin, UserStatus.Active, termsVersion, termsAcceptedAtUtc);

    private static User Create(
        string fullName,
        EmailAddress email,
        string passwordHash,
        UserRole role,
        UserStatus status,
        string termsVersion,
        DateTime termsAcceptedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainValidationException("Full name is required.");

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainValidationException("A password hash is required.");

        if (string.IsNullOrWhiteSpace(termsVersion))
            throw new DomainValidationException("The accepted terms version is required.");

        if (termsAcceptedAtUtc == default)
            throw new DomainValidationException("The terms acceptance time is required.");

        return new User(fullName.Trim(), email, passwordHash, role, status, termsVersion.Trim(), termsAcceptedAtUtc);
    }

    public bool IsLockedOut(DateTime now) => LockoutEndUtc is { } lockoutEnd && now < lockoutEnd;

    /// <summary>
    /// The counter restarts when a lockout begins, so once it expires the account gets the full
    /// number of attempts again instead of being locked by the next single mistake.
    /// </summary>
    public void RegisterFailedLogin(DateTime now)
    {
        FailedLoginAttempts++;

        if (FailedLoginAttempts >= MaxFailedLoginAttempts)
        {
            LockoutEndUtc = now.Add(LockoutDuration);
            FailedLoginAttempts = 0;
        }

        MarkUpdated();
    }

    public void RegisterSuccessfulLogin()
    {
        if (FailedLoginAttempts == 0 && LockoutEndUtc is null)
            return;

        FailedLoginAttempts = 0;
        LockoutEndUtc = null;
        MarkUpdated();
    }

    public void VerifyEmail()
    {
        if (Status != UserStatus.PendingEmailVerification)
            throw new InvalidUserStateTransitionException(Status, UserStatus.PendingKyc);

        Status = UserStatus.PendingKyc;
        MarkUpdated();
    }

    public void ChangePassword(string newPasswordHash)
    {
        if (string.IsNullOrWhiteSpace(newPasswordHash))
            throw new DomainValidationException("A password hash is required.");

        if (Status == UserStatus.Closed)
            throw new DomainValidationException("A closed account's password cannot be changed.");

        PasswordHash = newPasswordHash;
        MarkUpdated();
    }

    public void ApproveKyc()
    {
        if (Status != UserStatus.PendingKyc)
            throw new InvalidUserStateTransitionException(Status, UserStatus.Active);

        Status = UserStatus.Active;
        MarkUpdated();
    }

    public void Suspend()
    {
        if (Status is not (UserStatus.Active or UserStatus.PendingKyc))
            throw new InvalidUserStateTransitionException(Status, UserStatus.Suspended);

        Status = UserStatus.Suspended;
        MarkUpdated();
    }

    public void Close()
    {
        if (Status == UserStatus.Closed)
            throw new InvalidUserStateTransitionException(Status, UserStatus.Closed);

        Status = UserStatus.Closed;
        MarkUpdated();
    }
}
