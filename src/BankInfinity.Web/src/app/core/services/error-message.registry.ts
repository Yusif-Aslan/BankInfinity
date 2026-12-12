export interface ErrorMessageEntry {
  headline: string;
  body: string;
}

// Keyed by ApiProblemDetails.title (the backend's machine-readable error code).
export const ERROR_MESSAGE_REGISTRY: Record<string, ErrorMessageEntry> = {
  'common.validation_failed': {
    headline: 'Check the form',
    body: 'Some fields need your attention before this can go through.',
  },
  'common.unexpected_error': {
    headline: 'Something went wrong',
    body: 'An unexpected error occurred. Please try again.',
  },
  'common.unauthorized': {
    headline: 'Sign-in required',
    body: 'You need to sign in to do that.',
  },
  'common.forbidden': {
    headline: 'Not allowed',
    body: "You don't have permission to do that.",
  },
  'common.csrf_validation_failed': {
    headline: 'Session refreshed',
    body: 'Your session token was refreshed — please try again.',
  },
  'common.rate_limited': {
    headline: 'Too many attempts',
    body: "You've made too many requests in a short time.",
  },
  'common.not_found': {
    headline: 'Not found',
    body: "The requested resource doesn't exist.",
  },
  'idempotency.key_missing': {
    headline: 'Request incomplete',
    body: 'This action is missing required tracking information. Please retry.',
  },
  'idempotency.payload_mismatch': {
    headline: 'Request changed',
    body: 'The details of this action changed before it could complete. Please retry.',
  },
  'idempotency.request_in_flight': {
    headline: 'Already processing',
    body: 'This action is already being processed — please wait a moment.',
  },
  'idempotency.replay_corrupted': {
    headline: 'Could not confirm result',
    body: "We couldn't confirm whether this action completed. Please check your history before retrying.",
  },
  'account.not_found': {
    headline: 'Account not found',
    body: "We couldn't find that account.",
  },
  'account.not_active': {
    headline: 'Account unavailable',
    body: 'That account is frozen or closed.',
  },
  'account.not_owned': {
    headline: 'Account unavailable',
    body: "That account doesn't belong to you.",
  },
  'account.concurrency_conflict': {
    headline: 'Try again',
    body: 'That account was just updated elsewhere. Please try again.',
  },
  'account.currency_mismatch': {
    headline: 'Currency mismatch',
    body: 'Both accounts must use the same currency for this action.',
  },
  'account.already_exists': {
    headline: 'Account already exists',
    body: 'You already have an open account of this type and currency.',
  },
  'transfer.insufficient_funds': {
    headline: 'Insufficient funds',
    body: "The sending account doesn't have enough balance for this transfer.",
  },
  'transfer.same_account': {
    headline: 'Invalid transfer',
    body: 'You cannot transfer funds to the same account.',
  },
  'transfer.non_positive_amount': {
    headline: 'Invalid amount',
    body: 'The transfer amount must be greater than zero.',
  },
  'transfer.rejected': {
    headline: 'Transfer rejected',
    body: 'This transfer could not be completed.',
  },
  'card.not_found': {
    headline: 'Card not found',
    body: "We couldn't find that card.",
  },
  'card.not_owned': {
    headline: 'Card unavailable',
    body: "That card doesn't belong to you.",
  },
  'card.limit_reached': {
    headline: 'Card limit reached',
    body: 'This account already has the maximum number of cards. Terminate one to issue a new card.',
  },
  'card.invalid_state': {
    headline: 'Action unavailable',
    body: "This card's status doesn't allow that action.",
  },
  'card.issue_conflict': {
    headline: 'Try again',
    body: "We couldn't issue the card just now. Please try again.",
  },
  'card.not_usable': {
    headline: 'Card unavailable',
    body: 'This card is frozen, terminated or expired and cannot be used.',
  },
  'user.not_found': {
    headline: 'User not found',
    body: "We couldn't find that user.",
  },
  'user.email_already_used': {
    headline: 'Email already registered',
    body: 'An account with that email already exists.',
  },
  'user.invalid_credentials': {
    headline: 'Incorrect email or password',
    body: 'Please check your credentials and try again.',
  },
  'user.invalid_state': {
    headline: 'Action unavailable',
    body: "This account's status doesn't allow that action right now.",
  },
  'user.invalid_verification_token': {
    headline: 'Link expired',
    body: 'This confirmation link is invalid or has expired. Please register again or contact support.',
  },
  'user.invalid_reset_token': {
    headline: 'Link expired',
    body: 'This password reset link is invalid, expired, or was already used. Request a new one.',
  },
  'ai.assistant_unavailable': {
    headline: 'Assistant unavailable',
    body: 'The AI assistant is temporarily unavailable. Please try again shortly.',
  },
};

export function resolveErrorMessage(
  code: string,
  fallbackDetail: string,
  retryAfterSeconds?: number,
): ErrorMessageEntry {
  const entry = ERROR_MESSAGE_REGISTRY[code] ?? { headline: 'Error', body: fallbackDetail };
  if (retryAfterSeconds === undefined) {
    return entry;
  }
  return { headline: entry.headline, body: `${entry.body} Try again in ${formatRetryAfter(retryAfterSeconds)}.` };
}

function formatRetryAfter(seconds: number): string {
  if (seconds < 60) {
    return seconds === 1 ? '1 second' : `${seconds} seconds`;
  }
  const minutes = Math.ceil(seconds / 60);
  return minutes === 1 ? '1 minute' : `${minutes} minutes`;
}
