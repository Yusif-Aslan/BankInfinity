import { inject } from '@angular/core';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { AppBootstrapService } from '../services/app-bootstrap.service';
import { AuthStore } from '../state/auth.store';

// Exported (rather than inlined into authGuard) so adminGuard can compose it with a concrete
// Promise<boolean | UrlTree> type — calling a CanActivateFn-typed guard directly from another
// guard doesn't type-check cleanly because CanActivateFn's return type also allows Observable.
export async function requireAuthenticated(): Promise<boolean | UrlTree> {
  const bootstrapService = inject(AppBootstrapService);
  const authStore = inject(AuthStore);
  const router = inject(Router);

  // Wait for the initial wake -> CSRF -> silent-refresh sequence to settle so this reflects
  // the real auth state instead of the pre-bootstrap default of "not authenticated."
  await bootstrapService.whenInitiallySettled();

  if (authStore.isAuthenticated()) {
    return true;
  }

  return router.createUrlTree(['/login']);
}

export const authGuard: CanActivateFn = () => requireAuthenticated();
