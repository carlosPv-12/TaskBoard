import { HttpErrorResponse, HttpEvent, HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ConnectivityService } from './connectivity.service';

/** Apunta si la API responde o no, para el aviso de «sin conexión». */
export const connectivityInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiUrl)) return next(req);
  const connectivity = inject(ConnectivityService);

  return next(req).pipe(
    tap({
      next: (event: HttpEvent<unknown>) => {
        if (event instanceof HttpResponse) connectivity.markOnline();
      },
      error: (error: unknown) => {
        if (error instanceof HttpErrorResponse) {
          // Cualquier respuesta del servidor (incluso un 401 o un 500) prueba que hay conexión
          if (error.status === 0) connectivity.markOffline();
          else connectivity.markOnline();
        }
      }
    })
  );
};
