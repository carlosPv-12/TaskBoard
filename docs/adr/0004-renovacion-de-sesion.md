# ADR 0004: renovación de la sesión ligada a la instalación

- **Estado:** aceptada
- **Fecha:** 2026-12-17

## Contexto
El refresh token cambia en cada renovación y reutilizar uno viejo se trata como robo: se cierran todas las sesiones. En producción la sesión se perdía. Reproducido: una segunda pestaña renovaba con el token que guardaba en memoria, y una respuesta de renovación perdida (app cerrada, red cortada) dejaba al cliente con el token viejo. No eran renovaciones en paralelo: eso ya estaba resuelto.

## Decisión
**En la app:** se renueva siempre con el token guardado, las pestañas se enteran de los cambios (`storage`) y solo una renueva a la vez (`navigator.locks`).

**En el servidor:** cada instalación genera un `deviceId` aleatorio (localStorage; Preferences en el APK), lo envía en `X-Device-Id` y el refresh token queda ligado a él. Un token ya rotado se perdona, anulando su sustituto y entregando otro, **solo si** llega con el mismo `deviceId` que el sustituto, el sustituto nunca se ha usado y han pasado menos de 7 días desde la rotación. En cualquier otro caso se cierra todo, como antes. Desde otro dispositivo, sin margen de 30 s.

Además:
- Un token vigente presentado desde otra instalación se rechaza sin gastarlo.
- Las sesiones cerradas a propósito (salir, «Cerrar sesión», cambio de contraseña) se marcan como **cerradas**: presentar uno de sus tokens da 401 sin más. Sin esto, un dispositivo cerrado, al volver, cerraba todos los demás (también tras cambiar la contraseña).
- Cada recuperación, reutilización o intento desde otro dispositivo queda en un registro visible en Ajustes → Conexiones.

## Lo que se cede
Quien robe un refresh token **y su `deviceId`** y lo use antes de que la app use el nuevo, tiene sesión hasta que la app presente el suyo; entonces se cierra todo. El `deviceId` no es un secreto protegido: vive junto al token, así que frena un token filtrado suelto (un registro, una copia parcial), no a quien controle el dispositivo.

## Alternativas descartadas
- **Alargar el margen de 30 s:** perdona a cualquiera, desde cualquier sitio.
- **No rotar los refresh tokens:** un token robado valdría 30 días sin que se notara.
- **Cookie `HttpOnly`:** mejor frente a XSS, pero obliga a rehacer el inicio de sesión del APK, que llama a otro origen.

## Límites
- Las sesiones anteriores a este cambio no tienen `deviceId` hasta su siguiente renovación.
- Sin «mantener la sesión iniciada», duplicar una pestaña copia la sesión sin que las dos se hablen.
- El access token sigue valiendo hasta 15 minutos después de cerrar una sesión.
