import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService, SessionGoneError } from './auth.service';
import { deviceId } from './device-id';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);

  const isApiRequest = req.url.startsWith(environment.apiUrl);
  // Los endpoints de /Auth van sin token (login, refresh…), salvo change-password, que exige sesión
  const isAuthEndpoint =
    req.url.startsWith(`${environment.apiUrl}/Auth`) && !req.url.endsWith('/change-password');

  // La sesión va ligada a esta instalación: login, renovación y gestión de sesiones la identifican
  const needsDevice =
    req.url.startsWith(`${environment.apiUrl}/Auth`) || req.url.startsWith(`${environment.apiUrl}/sessions`);
  const send = (request: typeof req) =>
    needsDevice
      ? from(deviceId()).pipe(switchMap(id => next(request.clone({ setHeaders: { 'X-Device-Id': id } }))))
      : next(request);

  // Las peticiones son inmutables: se clona con la cabecera añadida
  const withToken = (token: string | null) =>
    token && isApiRequest && !isAuthEndpoint
      ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
      : req;

  const sent = auth.token();

  return send(withToken(sent)).pipe(
    catchError((error: HttpErrorResponse) => {
      // Solo un 401 en una petición de datos significa "access token caducado".
      if (error.status !== 401 || !isApiRequest || isAuthEndpoint) {
        return throwError(() => error);
      }

      // Mientras esperaba respuesta ya se renovó: basta con repetirla
      const current = auth.token();
      if (current && current !== sent) {
        return send(withToken(current));
      }

      // Renovar el token y repetir la petición original, sin que el usuario se entere.
      return auth.refresh().pipe(
        catchError((refreshError: unknown) => {
          // Solo se cierra la sesión si el servidor la rechaza (401) o no hay sesión que renovar.
          // Sin red o con el servidor caído (status 0 / 5xx) se conserva: el usuario sigue dentro.
          const sessionInvalid =
            refreshError instanceof SessionGoneError ||
            (refreshError instanceof HttpErrorResponse && refreshError.status === 401);
          if (sessionInvalid) {
            auth.logout(false, refreshError instanceof SessionGoneError ? 'sin-sesion' : 'rechazada');
          }
          return throwError(() => error);
        }),
        switchMap(newToken => send(withToken(newToken)))
      );
    })
  );
};
