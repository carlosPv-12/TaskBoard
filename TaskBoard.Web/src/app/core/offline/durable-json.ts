import { HttpErrorResponse } from '@angular/common/http';
import { Observable, catchError, of, tap, throwError } from 'rxjs';
import { persistentStorage } from '../auth/session-store';

/** Lee un JSON del almacén durable (Preferences en la app); null si no hay o está roto. */
export function readJson<T>(key: string): T | null {
  try {
    const raw = persistentStorage.getItem(key);
    return raw ? (JSON.parse(raw) as T) : null;
  } catch {
    return null;
  }
}

export function writeJson(key: string, value: unknown): void {
  try {
    persistentStorage.setItem(key, JSON.stringify(value));
  } catch {
    // Sin espacio: la app sigue funcionando, solo se pierde esta copia
  }
}

export function removeKey(key: string): void {
  persistentStorage.removeItem(key);
}

/** Status 0 = la petición ni siquiera salió: sin cobertura, o el servidor no responde. */
export function isOfflineError(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 0;
}

/** Guarda la última respuesta buena y, sin conexión, devuelve esa copia en vez de fallar. */
export function cachedGet<T>(key: string, source$: Observable<T>): Observable<T> {
  return source$.pipe(
    tap(value => writeJson(key, value)),
    catchError(error => {
      const copy = isOfflineError(error) ? readJson<T>(key) : null;
      return copy === null ? throwError(() => error) : of(copy);
    })
  );
}

/** Las copias de datos del servidor empiezan así; al cerrar sesión se borran todas. */
export const CACHE_PREFIX = 'taskboard_cache_';
