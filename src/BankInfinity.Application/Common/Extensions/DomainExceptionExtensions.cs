// src/BankInfinity.Application/Common/Extensions/DomainExceptionExtensions.cs
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Exceptions;

namespace BankInfinity.Application.Common.Extensions;

public static class DomainExceptionExtensions
{
    /// <summary>
    /// Single translation point from Domain invariant violations to transport-agnostic
    /// errors. Uses list/type patterns so adding a domain exception is a one-line change.
    /// </summary>
    public static Error ToError(this DomainException exception) => exception switch
    {
        InsufficientFundsException e =>
            Error.Conflict(ErrorCodes.Transfer.InsufficientFunds, e.Message),

        AccountNotActiveException e =>
            Error.Conflict(ErrorCodes.Account.NotActive, e.Message),

        CurrencyMismatchException e =>
            Error.Validation(ErrorCodes.Account.CurrencyMismatch, e.Message),

        NonPositiveAmountException e =>
            Error.Validation(ErrorCodes.Transfer.NonPositiveAmount, e.Message),

        InvalidTransferException e =>
            Error.Validation(ErrorCodes.Transfer.Rejected, e.Message),

        InvalidUserStateTransitionException e =>
            Error.Conflict(ErrorCodes.User.InvalidState, e.Message),

        InvalidAccountStateTransitionException e =>
            Error.Conflict(ErrorCodes.Account.NotActive, e.Message),

        InvalidEmailAddressException e =>
            Error.Validation(ErrorCodes.Common.Validation, e.Message),

        InvalidIbanException e =>
            Error.Validation(ErrorCodes.Account.NotFound, e.Message),

        CardLimitReachedException e =>
            Error.Conflict(ErrorCodes.Card.LimitReached, e.Message),

        InvalidCardStateTransitionException e =>
            Error.Conflict(ErrorCodes.Card.InvalidState, e.Message),

        CardNotUsableException e =>
            Error.Conflict(ErrorCodes.Card.NotUsable, e.Message),

        InterestNotApplicableException e =>
            Error.Validation(ErrorCodes.Common.Validation, e.Message),

        DomainValidationException e =>
            Error.Validation(ErrorCodes.Common.Validation, e.Message),

        _ => Error.Failure(ErrorCodes.Common.Validation, exception.Message)
    };
}