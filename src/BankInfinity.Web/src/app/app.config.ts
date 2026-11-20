import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
  provideZoneChangeDetection,
} from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';

import { routes } from './app.routes';
import { credentialsInterceptor } from './core/interceptors/credentials.interceptor';
import { csrfInterceptor } from './core/interceptors/csrf.interceptor';
import { errorInterceptor } from './core/interceptors/error.interceptor';
import { AppBootstrapService } from './core/services/app-bootstrap.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withInterceptors([credentialsInterceptor, csrfInterceptor, errorInterceptor])),
    // Constructing AppBootstrapService starts the wake -> CSRF -> refresh sequence in its
    // constructor. We deliberately don't await it here: app initializers block Angular from
    // rendering anything until they resolve, which would keep the root shell blank for the
    // whole cold-start retry window instead of showing it. Injecting it here
    // only guarantees the sequence has started before the router's initial navigation runs,
    // so authGuard can await AppBootstrapService.whenInitiallySettled() and get a real answer.
    provideAppInitializer(() => {
      inject(AppBootstrapService);
    }),
  ],
};
