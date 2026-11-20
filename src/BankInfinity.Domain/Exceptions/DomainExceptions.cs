// src/BankInfinity.Domain/Exceptions/DomainExceptions.cs
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Domain.Exceptions;

public abstract class DomainException(string message) : Exception(message);

public sealed class InsufficientFundsException(Guid accountId, Money requestedDebit, Money availableBalance)
    : DomainException(
        $"Account {accountId} has insufficient funds for a debit of {requestedDebit}; available balance is {availableBalance}.")
{
    public Guid AccountId { get; } = accountId;
}

public sealed class AccountNotActiveException(Guid accountId, AccountStatus currentStatus)
    : DomainException($"Account {accountId} is {currentStatus} and cannot process this operation.")
{
    public Guid AccountId { get; } = accountId;
    public AccountStatus CurrentStatus { get; } = currentStatus;
}

public sealed class CurrencyMismatchException(Currency expected, Currency actual)
    : DomainException($"Expected currency {expected} but received {actual}.")
{
    public Currency Expected { get; } = expected;
    public Currency Actual { get; } = actual;
}

public sealed class NonPositiveAmountException(decimal amount)
    : DomainException($"Amount must be strictly positive; received {amount}.")
{
    public decimal Amount { get; } = amount;
}

public sealed class InvalidTransferException(string reason) : DomainException(reason);

public sealed class InvalidUserStateTransitionException(UserStatus from, UserStatus to)
    : DomainException($"Cannot transition a user from {from} to {to}.")
{
    public UserStatus From { get; } = from;
    public UserStatus To { get; } = to;
}

public sealed class InvalidAccountStateTransitionException(AccountStatus from, AccountStatus to)
    : DomainException($"Cannot transition an account from {from} to {to}.")
{
    public AccountStatus From { get; } = from;
    public AccountStatus To { get; } = to;
}

public sealed class InterestNotApplicableException(string reason) : DomainException(reason);

public sealed class InvalidEmailAddressException(string email)
    : DomainException($"'{email}' is not a valid email address.")
{
    public string Email { get; } = email;
}

public sealed class InvalidAccountNumberException(string accountNumber)
    : DomainException($"'{accountNumber}' is not a valid BankInfinity account number.")
{
    public string AccountNumber { get; } = accountNumber;
}

/// <summary>Catch-all for Domain invariant violations not covered by a more specific exception.</summary>
public sealed class DomainValidationException(string message) : DomainException(message);
