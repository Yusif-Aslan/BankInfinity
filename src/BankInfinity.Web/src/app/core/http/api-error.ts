import { ApiProblemDetails } from '../models/api-error.model';

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly details?: Record<string, string[]>;
  /** true when the caller may safely retry the same logical request (e.g. after a CSRF token refresh) */
  readonly retryable: boolean;
  /** from the Retry-After header of a 429 — how long until the rate limit lets the request through */
  readonly retryAfterSeconds?: number;

  constructor(problem: ApiProblemDetails, retryable = false, retryAfterSeconds?: number) {
    super(problem.detail || problem.title);
    this.name = 'ApiError';
    this.status = problem.status;
    this.code = problem.title;
    this.details = problem.errors;
    this.retryable = retryable;
    this.retryAfterSeconds = retryAfterSeconds;
  }
}
