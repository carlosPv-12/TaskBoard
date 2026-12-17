import { Capacitor } from '@capacitor/core';
import { Preferences } from '@capacitor/preferences';

const KEY = 'taskboard_device';
let cached: Promise<string> | null = null;

/**
 * Identificador aleatorio de esta instalación: el servidor liga a él la sesión (ADR 0004).
 * En la app se guarda en Preferences; en el navegador, en localStorage. No identifica a la persona.
 */
export function deviceId(): Promise<string> {
  return (cached ??= load().catch(error => {
    cached = null; // que un fallo puntual no se quede para siempre
    throw error;
  }));
}

async function load(): Promise<string> {
  const native = Capacitor.isNativePlatform();
  const stored = native ? (await Preferences.get({ key: KEY })).value : localStorage.getItem(KEY);
  if (stored) return stored;

  const created = crypto.randomUUID();
  if (native) await Preferences.set({ key: KEY, value: created });
  else localStorage.setItem(KEY, created);
  return created;
}
