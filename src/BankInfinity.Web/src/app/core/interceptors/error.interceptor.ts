import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { ApiError } from '../http/api-error';
import { ApiProblemDetails } from '../models/api-error.model';
import { BackendWakeupService } from '../services/backend-wakeup.service';
import { CsrfService } from '../services/csrf.service';
import { resolveErrorMessage } from '../services/error-message.registry';
import { ToastService } from '../services/toast.service';
import { AuthStore } from '../state/auth.store';

const COLD_START_STATUS_CODES = new Set([502, 503, 504]);

const STEP_UP_REJECTED_CODE = 'user.invalid_credentials';

const DEFAULT_CODE_BY_STATUS: Record<number, string> = {
  401: 'common.unauthorized',
  403: 'common.forbidden',
};

// Pages reachable while signed out (including links opened from emails) — a 401 here must not
// bounce the user to /login mid-flow.
const PUBLIC_AUTH_ROUTES = [
  '/login',
  '/register',
  '/verify-email',
  '/forgot-password',
  '/reset-password',
  '/terms',
  '/privacy',
];

// Retry-After is sent as whole seconds by the API's rate limiter.
function parseRetryAfterSeconds(error: HttpErrorResponse): number | undefined {
  if (error.status !== 429) {
    return undefined;
  }
  const seconds = Number.parseInt(error.headers.get('Retry-After') ?? '', 10);
  return Number.isFinite(seconds) && seconds > 0 ? seconds : undefined;
}

export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const authStore = inject(AuthStore);
  const csrfService = inject(CsrfService);
  const toastService = inject(ToastService);
  const wakeupService = inject(BackendWakeupService);

  return next(req).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse)) {
        return throwError(() => error);
      }

      // The wake-up prober itself expects cold-start errors while polling — let it handle those.
      if (req.url.startsWith('/health/')) {
        return throwError(() => error);
      }

      if (COLD_START_STATUS_CODES.has(error.status)) {
        void wakeupService.awaitBackendReady();
        return throwError(
          () =>
            new ApiError(
              {
                status: error.status,
                title: 'common.unexpected_error',
                detail: 'The server is waking up — please try again in a moment.',
              },
              true,
            ),
        );
      }

      const problem = (error.error ?? {}) as Partial<ApiProblemDetails>;
      // [Authorize] failures come back with an empty body — name them by status, not "unexpected".
      const code = problem.title ?? DEFAULT_CODE_BY_STATUS[error.status] ?? 'common.unexpected_error';
      const detail = problem.detail ?? 'An unexpected error occurred.';

      if (error.status === 401) {
        // A wrong password on a step-up check (card reveal) is answered with 401 too, but the
        // session itself is still valid — only an actual auth failure ends it.
        if (code !== STEP_UP_REJECTED_CODE) {
          const isRefreshCall = req.url.includes('/auth/refresh');
          const onAuthPage = PUBLIC_AUTH_ROUTES.some((route) => router.url.startsWith(route));
          authStore.clearSession();
          if (!isRefreshCall && !onAuthPage) {
            void router.navigateByUrl('/login');
          }
        }
        return throwError(() => new ApiError({ status: error.status, title: code, detail }));
      }

      if (error.status === 403 && code === 'common.csrf_validation_failed') {
        csrfService.invalidate();
        void csrfService.ensureToken();
        return throwError(() => new ApiError({ status: error.status, title: code, detail }, true));
      }

      if (error.status === 409 && code === 'idempotency.request_in_flight') {
        const message = resolveErrorMessage(code, detail);
        toastService.warning(message.headline, message.body);
        return throwError(
          () => new ApiError({ status: error.status, title: code, detail, errors: problem.errors }),
        );
      }

      const retryAfterSeconds = parseRetryAfterSeconds(error);
      const message = resolveErrorMessage(code, detail, retryAfterSeconds);
      toastService.danger(message.headline, message.body);
      return throwError(
        () =>
          new ApiError(
            { status: error.status, title: code, detail, errors: problem.errors },
            false,
            retryAfterSeconds,
          ),
      );
    }),
  );
};
