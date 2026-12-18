import { Injectable, signal } from '@angular/core';

/**
 * ¿Hay conexión con la API? Se deduce de las propias peticiones (una que falla con status 0 = sin
 * cobertura; una que responde = hay) y del aviso del sistema. `navigator.onLine` solo no basta: con
 * wifi sin internet dice que sí.
 */
@Injectable({ providedIn: 'root' })
export class ConnectivityService {
  private readonly _offline = signal(typeof navigator !== 'undefined' && navigator.onLine === false);
  readonly offline = this._offline.asReadonly();

  constructor() {
    window.addEventListener('offline', () => this._offline.set(true));
    // El aviso «online» no garantiza que haya servidor: solo se baja la bandera; la confirma la siguiente petición
    window.addEventListener('online', () => this._offline.set(false));
  }

  markOnline(): void {
    this._offline.set(false);
  }

  markOffline(): void {
    this._offline.set(true);
  }
}
