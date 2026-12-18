export const environment = {
  /** Versión de esta compilación de la web (la de la app la da el APK). Súbela con cada release. */
  version: '1.6',
  production: true,
  // Relativa: nginx reenvía /api a la API (mismo origen en local y en producción).
  // La futura app móvil (Capacitor) usará un environment.mobile.ts con la URL absoluta.
  apiUrl: '/api'
};