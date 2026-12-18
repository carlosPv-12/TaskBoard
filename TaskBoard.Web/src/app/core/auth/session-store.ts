import { Capacitor } from '@capacitor/core';
import { Preferences } from '@capacitor/preferences';

/** Claves de la sesión (las mismas en localStorage, sessionStorage y Preferences). */
export const SESSION_KEYS = ['taskboard_token', 'taskboard_refresh_token', 'taskboard_email'];
/** Por qué se cerró la última sesión sin que la persona lo pidiera (para saber qué pasó). */
export const LOGOUT_REASON_KEY = 'taskboard_logout_reason';

/**
 * Almacén «Mantener la sesión iniciada» en la app de Android.
 *
 * El `localStorage` del WebView no es duradero: Chromium aplaza unos segundos la escritura a disco y,
 * si Android mata el proceso en ese margen, se pierde (comprobado en un emulador: tras `force-stop`
 * inmediato faltaban claves que `Preferences` sí conservaba). Con un refresh token que rota en cada
 * renovación, perder una escritura deja guardado un token ya gastado. `Preferences` va a
 * SharedPreferences, que Android termina de escribir aunque el proceso muera.
 *
 * Se lee de memoria (sincrónico, como `Storage`) y cada cambio se copia a Preferences en orden.
 */
class PreferencesStorage implements Storage {
  private readonly data = new Map<string, string>();
  private queue: Promise<unknown> = Promise.resolve();

  get length(): number {
    return this.data.size;
  }

  load(values: Record<string, string>): void {
    Object.entries(values).forEach(([key, value]) => this.data.set(key, value));
  }

  getItem(key: string): string | null {
    return this.data.get(key) ?? null;
  }

  setItem(key: string, value: string): void {
    this.data.set(key, value);
    this.enqueue(() => Preferences.set({ key, value }));
  }

  removeItem(key: string): void {
    this.data.delete(key);
    this.enqueue(() => Preferences.remove({ key }));
  }

  key(index: number): string | null {
    return [...this.data.keys()][index] ?? null;
  }

  clear(): void {
    [...this.data.keys()].forEach(key => this.removeItem(key));
  }

  private enqueue(work: () => Promise<unknown>): void {
    this.queue = this.queue.then(work).catch(() => undefined);
  }
}

const native = Capacitor.isNativePlatform();
const preferences = new PreferencesStorage();

/** Donde vive lo que no puede perderse (sesión, entreno sin enviar): Preferences en la app, localStorage en el navegador. */
export const persistentStorage: Storage = native ? preferences : localStorage;

/**
 * Se espera al arrancar, antes de crear AuthService. En la app carga la sesión de Preferences; si no
 * hay y quedaba una en el localStorage de la versión anterior, la pasa (sin cerrar la sesión a nadie).
 */
export async function initSessionStore(): Promise<void> {
  if (!native) return;

  // Todo lo de Preferences: la sesión y también los datos sin conexión (entreno pendiente, cachés)
  const loaded: Record<string, string> = {};
  for (const key of (await Preferences.keys()).keys) {
    const { value } = await Preferences.get({ key });
    if (value !== null) loaded[key] = value;
  }

  if (!loaded['taskboard_refresh_token']) {
    for (const key of SESSION_KEYS) {
      const old = localStorage.getItem(key);
      if (old) loaded[key] = old;
    }
    preferences.load(loaded);
    for (const key of SESSION_KEYS) {
      if (loaded[key]) preferences.setItem(key, loaded[key]);
    }
  } else {
    preferences.load(loaded);
  }
  SESSION_KEYS.forEach(key => localStorage.removeItem(key));
}
