import {
  ApplicationConfig,
  provideAppInitializer,
  LOCALE_ID,
  provideBrowserGlobalErrorListeners,
  provideZoneChangeDetection
} from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeEs from '@angular/common/locales/es';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';

import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';
import { initSessionStore } from './core/auth/session-store';
import { connectivityInterceptor } from './core/offline/connectivity.interceptor';
import { notificationsInterceptor } from './core/notifications/notifications.interceptor';

registerLocaleData(localeEs);

export const appConfig: ApplicationConfig = {
  providers: [
    // En la app, la sesión se lee de Preferences antes de que nada pregunte si hay sesión
    provideAppInitializer(() => initSessionStore()),
    provideBrowserGlobalErrorListeners(),
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withInterceptors([connectivityInterceptor, authInterceptor, notificationsInterceptor])),
    { provide: LOCALE_ID, useValue: 'es' }
  ]
};