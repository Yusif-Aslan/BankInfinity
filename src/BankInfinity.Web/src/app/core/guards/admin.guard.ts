import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthStore } from '../state/auth.store';
import { requireAuthenticated } from './auth.guard';

export const adminGuard: CanActivateFn = async () => {
  // Captured before the first await — inject() only works synchronously within the
  // guard executor's injection context, not after control returns from an awaited promise.
  const authStore = inject(AuthStore);
  const router = inject(Router);

  const authResult = await requireAuthenticated();
  if (authResult !== true) {
    return authResult;
  }

  if (authStore.isAdmin()) {
    return true;
  }

  return router.createUrlTree(['/dashboard']);
};
