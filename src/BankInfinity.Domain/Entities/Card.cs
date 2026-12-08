// src/BankInfinity.Domain/Entities/Card.cs
using BankInfinity.Domain.Common;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Domain.Entities;

/// <summary>
/// A payment card linked to one account. The card number exists here only as a
/// <see cref="ProtectedPan"/>; the CVV is never held at all.
/// </summary>
public sealed class Card : AuditableEntity, IAggregateRoot
{
    public const int MaxNonTerminatedCardsPerAccount = 3;
    public const int ValidityMonths = 36;

    private Card() { } // EF Core

    private Card(Guid accountId, Guid userId, ProtectedPan pan, int expiryMonth, int expiryYear, string cardholderName)
    {
        AccountId = accountId;
        UserId = userId;
        Last4 = pan.Last4;
        PanHash = pan.Hash;
        PanCiphertext = pan.Ciphertext;
        PanKeyId = pan.KeyId;
        ExpiryMonth = expiryMonth;
        ExpiryYear = expiryYear;
        CardholderName = cardholderName;
        Status = CardStatus.Active;
        Kind = CardKind.Virtual;
    }

    public Guid AccountId { get; private set; }

    public Guid UserId { get; private set; }

    public string Last4 { get; private set; } = string.Empty;

    public byte[] PanHash { get; private set; } = [];

    public byte[] PanCiphertext { get; private set; } = [];

    public string PanKeyId { get; private set; } = string.Empty;

    public int ExpiryMonth { get; private set; }

    public int ExpiryYear { get; private set; }

    public string CardholderName { get; private set; } = string.Empty;

    public CardStatus Status { get; private set; }

    public CardKind Kind { get; private set; }

    public DateTime? TerminatedAtUtc { get; private set; }

    /// <summary>
    /// <c>nonTerminatedCardsOnAccount</c> is the number of active and frozen cards already on the
    /// account; the caller counts them while holding the account row lock, so concurrent issues
    /// cannot both see room for one more.
    /// </summary>
    public static Card Issue(
        Account account,
        User holder,
        ProtectedPan pan,
        int nonTerminatedCardsOnAccount,
        DateTime issuedAtUtc)
    {
        if (holder.Id != account.UserId)
            throw new DomainValidationException("A card can only be issued to the owner of the account.");

        if (account.Status != AccountStatus.Active)
            throw new AccountNotActiveException(account.Id, account.Status);

        if (nonTerminatedCardsOnAccount >= MaxNonTerminatedCardsPerAccount)
            throw new CardLimitReachedException(account.Id, MaxNonTerminatedCardsPerAccount);

        var cardholderName = CardholderNameNormalizer.Normalize(holder.FullName);
        var expiry = new DateOnly(issuedAtUtc.Year, issuedAtUtc.Month, 1).AddMonths(ValidityMonths);

        return new Card(account.Id, account.UserId, pan, expiry.Month, expiry.Year, cardholderName);
    }

    /// <summary>A card is valid through the last day of its expiry month (UTC).</summary>
    public bool IsExpired(DateTime now) =>
        now >= new DateTime(ExpiryYear, ExpiryMonth, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);

    public bool IsUsable(DateTime now) => Status == CardStatus.Active && !IsExpired(now);

    /// <summary>A frozen card can still be revealed: freezing stops payments, not the holder seeing the card.</summary>
    public bool CanBeRevealed(DateTime now) => Status != CardStatus.Terminated && !IsExpired(now);

    public void Freeze()
    {
        if (Status != CardStatus.Active)
            throw new InvalidCardStateTransitionException(Status, CardStatus.Frozen);

        Status = CardStatus.Frozen;
        MarkUpdated();
    }

    public void Unfreeze()
    {
        if (Status != CardStatus.Frozen)
            throw new InvalidCardStateTransitionException(Status, CardStatus.Active);

        Status = CardStatus.Active;
        MarkUpdated();
    }

    public void Terminate(DateTime now)
    {
        if (Status == CardStatus.Terminated)
            throw new InvalidCardStateTransitionException(Status, CardStatus.Terminated);

        Status = CardStatus.Terminated;
        TerminatedAtUtc = now;
        MarkUpdated();
    }
}
