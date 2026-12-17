# ADR 0005: publicar el APK por la API, fijando el certificado de firma

Fecha: 2026-12-17 · Estado: aceptada

## Contexto

La app se instala fuera de Google Play: hay que servir el APK y avisar de las versiones nuevas. Publicar tiene que ser un comando, desde cualquier red, y por tanto con un token guardado en el ordenador que publica. Quien robe ese token no debe poder repartir un APK suyo.

## Decisión

- `POST /api/app/releases` recibe el APK y `GET /api/app/download/taskboard.apk` lo sirve. Se guarda en un volumen (`/app/releases`), fuera de git, de la imagen y de la base de datos.
- Publica solo la cuenta del dueño, con su sesión o con un token `app:publish`, que dura **30 días como máximo**.
- Se exige: paquete `com.capeva26.taskboard`, no depurable, `versionCode` mayor y **certificado de firma fijado** (`App__SigningCertSha256`, la huella SHA-256). Sin la huella configurada no se publica nada.
- La API lee los certificados del bloque de firma (v2, v3 y v3.1) y exige que **todos los firmantes de todos los bloques** tengan esa huella. **No verifica la firma.**

## Por qué basta con comparar el certificado

El certificado es público: cualquiera puede copiarlo del APK publicado y pegarlo en otro. Pero Android, al instalar, comprueba que el APK está firmado con la clave privada de ese certificado. Sin la clave hay dos caminos y los dos fallan:

- con **mi certificado** y sin mi clave: la API lo acepta, **Android no lo instala**;
- con **otro certificado** (firmado correctamente): Android lo instalaría de cero, **la API lo rechaza**.

Verificar la firma en el servidor repetiría lo que ya hace Android, con bastante más código.

Para que esto se sostenga, la API debe mirar lo mismo que mirará el móvil:

- Android usa el esquema más nuevo que entiende. Si solo se comprobara un bloque, valdría poner mi certificado en él (sin firma válida) y firmar de verdad en otro.
- El final del ZIP se localiza como lo hace Android, para que un registro falso en el comentario no lleve al servidor a otro bloque.
- `minSdkVersion` es 24: todos los móviles admitidos verifican v2 y no recurren a la firma antigua si ese bloque falla.

## Consecuencias

- Con el token robado se puede, como mucho, publicar un APK que no se instala: la descarga queda rota hasta publicar una versión mayor o borrar `release.json`.
- Cambiar de clave de firma exige cambiar la variable (y reinstalar la app en el móvil).
- Si Android añade un esquema de firma con otro identificador de bloque, hay que añadirlo aquí.
- Quien controle el servidor o las variables de Coolify puede saltarse todo esto.
