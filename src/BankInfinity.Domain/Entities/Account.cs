// src/BankInfinity.Domain/Entities/Account.cs
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Events;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Domain.Entities;

public sealed class Account : AuditableEntity, IAggregateRoot
{
    private const decimal CheckingOverdraftLimit = 500m;
    private const decimal SavingsOverdraftLimit = 0m;
    private const decimal DailyInterestDivisor = 365m;

    private Account() { } // EF Core

    private Account(
        Guid userId,
        Iban iban,
        AccountType type,
        Currency currency,
        decimal overdraftLimit,
        decimal interestRate)
    {
        UserId = userId;
        Iban = iban;
        Type = type;
        Balance = Money.Zero(currency);
        Status = AccountStatus.Active;
        OverdraftLimit = overdraftLimit;
        InterestRate = interestRate;
    }

    public Guid UserId { get; private set; }

    public Iban Iban { get; private set; } = null!;

    public AccountType Type { get; private set; }

    public Money Balance { get; private set; }

    public AccountStatus Status { get; private set; }

    public decimal OverdraftLimit { get; private set; }

    public decimal InterestRate { get; private set; }

    public DateTime? LastInterestAccrualUtc { get; private set; }

    public static Account Open(Guid userId, AccountType type, Currency currency, decimal interestRate = 0m)
    {
        var overdraftLimit = type == AccountType.Checking ? CheckingOverdraftLimit : SavingsOverdraftLimit;
        var appliedInterestRate = type == AccountType.Savings ? interestRate : 0m;

        return new Account(userId, Iban.Generate(), type, currency, overdraftLimit, appliedInterestRate);
    }

    public Transaction Debit(Money amount, string description, Guid? transferGroupId, TransactionType type) =>
        DebitCore(amount, description, transferGroupId, type, cardId: null);

    /// <summary>
    /// A purchase paid with <paramref name="card"/>. The card is checked before the account, so a
    /// blocked card is reported as such even when the account is also unusable.
    /// </summary>
    public Transaction DebitByCard(Card card, Money amount, string merchantDescription, DateTime now)
    {
        if (card.AccountId != Id)
            throw new DomainValidationException("A card can only pay from the account it is issued on.");

        if (!card.IsUsable(now))
            throw new CardNotUsableException(card.Id, card.Status);

        return DebitCore(amount, merchantDescription, transferGroupId: null, TransactionType.CardPurchase, card.Id);
    }

    private Transaction DebitCore(Money amount, string description, Guid? transferGroupId, TransactionType type, Guid? cardId)
    {
        EnsureActive();
        EnsurePositiveAmount(amount);

        var projectedBalance = Balance - amount;

        if (projectedBalance.Amount < -OverdraftLimit)
            throw new InsufficientFundsException(Id, amount, Balance);

        Balance = projectedBalance;
        MarkUpdated();

        return Transaction.Create(Id, type, amount, Balance, description, transferGroupId, cardId);
    }

    public Transaction Credit(Money amount, string description, Guid? transferGroupId, TransactionType type)
    {
        EnsureActive();
        EnsurePositiveAmount(amount);

        Balance += amount;
        MarkUpdated();

        return Transaction.Create(Id, type, amount, Balance, description, transferGroupId);
    }

    /// <summary>
    /// Savings-only. Guards against double accrual on the same calendar day. Returns null
    /// (no ledger entry, no event) when the computed daily amount is not positive — the
    /// accrual day is still marked processed either way.
    /// </summary>
    public Transaction? ApplyInterest(DateTime utcNow)
    {
        if (Type != AccountType.Savings)
            throw new InterestNotApplicableException("Interest can only be applied to savings accounts.");

        EnsureActive();

        if (LastInterestAccrualUtc is { } last && last.Date == utcNow.Date)
            throw new InterestNotApplicableException("Interest has already been accrued for this account today.");

        LastInterestAccrualUtc = utcNow;
        MarkUpdated();

        var dailyAmount = decimal.Round(Balance.Amount * InterestRate / DailyInterestDivisor, 2, MidpointRounding.ToEven);

        if (dailyAmount <= 0m)
            return null;

        var interest = Money.Create(dailyAmount, Balance.Currency);
        Balance += interest;

        var transaction = Transaction.Create(Id, TransactionType.InterestAccrual, interest, Balance, "Daily interest accrual", null);
        RaiseDomainEvent(new InterestAppliedDomainEvent(Id, interest.Amount, interest.Currency, utcNow));

        return transaction;
    }

    public void Freeze()
    {
        if (Status != AccountStatus.Active)
            throw new InvalidAccountStateTransitionException(Status, AccountStatus.Frozen);

        Status = AccountStatus.Frozen;
        MarkUpdated();
    }

    public void Unfreeze()
    {
        if (Status != AccountStatus.Frozen)
            throw new InvalidAccountStateTransitionException(Status, AccountStatus.Active);

        Status = AccountStatus.Active;
        MarkUpdated();
    }

    public void Close()
    {
        if (Status == AccountStatus.Closed)
            throw new InvalidAccountStateTransitionException(Status, AccountStatus.Closed);

        if (Balance.Amount != 0m)
            throw new DomainValidationException("An account must have a zero balance before it can be closed.");

        Status = AccountStatus.Closed;
        MarkUpdated();
    }

    private void EnsureActive()
    {
        if (Status != AccountStatus.Active)
            throw new AccountNotActiveException(Id, Status);
    }

    private static void EnsurePositiveAmount(Money amount)
    {
        if (amount.Amount <= 0m)
            throw new NonPositiveAmountException(amount.Amount);
    }
}
