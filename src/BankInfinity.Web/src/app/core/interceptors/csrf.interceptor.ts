import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { from, switchMap } from 'rxjs';
import { CSRF_HEADER_NAME, CsrfService } from '../services/csrf.service';

const SAFE_METHODS = new Set(['GET', 'HEAD', 'OPTIONS']);

export const csrfInterceptor: HttpInterceptorFn = (req, next) => {
  if (SAFE_METHODS.has(req.method)) {
    return next(req);
  }

  const csrfService = inject(CsrfService);
  return from(csrfService.ensureToken()).pipe(
    switchMap((token) => next(req.clone({ setHeaders: { [CSRF_HEADER_NAME]: token } }))),
  );
};
