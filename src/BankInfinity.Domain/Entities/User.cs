// src/BankInfinity.Domain/Entities/User.cs
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Domain.Entities;

public sealed class User : AuditableEntity, IAggregateRoot
{
    private User() { } // EF Core

    private User(string fullName, EmailAddress email, string passwordHash)
    {
        FullName = fullName;
        Email = email;
        PasswordHash = passwordHash;
        Role = UserRole.Customer;
        Status = UserStatus.PendingEmailVerification;
    }

    public string FullName { get; private set; } = string.Empty;

    public EmailAddress Email { get; private set; } = null!;

    public string PasswordHash { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    public UserStatus Status { get; private set; }

    public static User Register(string fullName, EmailAddress email, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainValidationException("Full name is required.");

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainValidationException("A password hash is required.");

        return new User(fullName.Trim(), email, passwordHash);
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
