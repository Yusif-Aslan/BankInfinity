// src/BankInfinity.Application/Common/Models/ErrorCodes.cs
namespace BankInfinity.Application.Common.Models;

/// <summary>
/// Stable, machine-readable error codes. The Angular client switches on these
/// (never on message text), so they are treated as part of the public API contract.
/// </summary>
public static class ErrorCodes
{
    public static class Common
    {
        public const string Validation = "common.validation_failed";
        public const string Unexpected = "common.unexpected_error";
        public const string Unauthorized = "common.unauthorized";
        public const string Forbidden = "common.forbidden";
        public const string CsrfValidationFailed = "common.csrf_validation_failed";
        public const string RateLimited = "common.rate_limited";
        public const string NotFound = "common.not_found";
    }

    public static class Idempotency
    {
        public const string KeyMissing = "idempotency.key_missing";
        public const string PayloadMismatch = "idempotency.payload_mismatch";
        public const string RequestInFlight = "idempotency.request_in_flight";
        public const string ReplayCorrupted = "idempotency.replay_corrupted";
    }

    public static class Account
    {
        public const string NotFound = "account.not_found";
        public const string NotActive = "account.not_active";
        public const string NotOwned = "account.not_owned";
        public const string ConcurrencyConflict = "account.concurrency_conflict";
        public const string CurrencyMismatch = "account.currency_mismatch";
        public const string AlreadyExists = "account.already_exists";
    }

    public static class Transfer
    {
        public const string InsufficientFunds = "transfer.insufficient_funds";
        public const string SameAccount = "transfer.same_account";
        public const string NonPositiveAmount = "transfer.non_positive_amount";
        public const string Rejected = "transfer.rejected";
    }

    public static class User
    {
        public const string NotFound = "user.not_found";
        public const string EmailAlreadyUsed = "user.email_already_used";
        public const string InvalidCredentials = "user.invalid_credentials";
        public const string InvalidState = "user.invalid_state";
        public const string InvalidVerificationToken = "user.invalid_verification_token";
        public const string InvalidResetToken = "user.invalid_reset_token";
    }

    public static class Card
    {
        public const string NotFound = "card.not_found";
        public const string NotOwned = "card.not_owned";
        public const string LimitReached = "card.limit_reached";
        public const string InvalidState = "card.invalid_state";
        public const string IssueConflict = "card.issue_conflict";
        public const string NotUsable = "card.not_usable";
    }

    public static class Ai
    {
        public const string AssistantUnavailable = "ai.assistant_unavailable";
    }
}