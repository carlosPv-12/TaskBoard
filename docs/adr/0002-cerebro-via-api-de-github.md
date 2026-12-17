# ADR 0002: el cerebro se lee y escribe por la API de GitHub

- **Estado:** aceptada (hito 2.2)
- **Fecha:** 2026-12-17

## Contexto
El «cerebro» son las notas de Obsidian, en un repositorio privado de GitHub que se sincroniza con el ordenador de Carlos. La app y Claude tienen que poder leerlas y apuntar cosas sin que ese ordenador esté encendido.

## Decisión
1. **La API usa la API REST de GitHub**, con un token de grano fino limitado a ese repositorio (*Contents: Read and write*).
2. **Las notas se guardan en caché en la base de datos.** Cada 5 minutos se pide el árbol y solo se descargan los archivos cuyo `sha` ha cambiado. Las búsquedas y las pantallas leen la caché, así que funcionan aunque GitHub falle.
3. **Las capturas son archivos nuevos** en `00-Bandeja/Capturas/`. La app nunca modifica ni borra una nota.
4. **Solo una cuenta ve el cerebro** (`Brain:OwnerEmail`): la app admite registros.
5. Se excluyen `.obsidian`, `.claude`, `.trash`, `_privado`, `40-Vida` y los archivos de más de 500 kB.

## Por qué no clonar el repositorio en el contenedor
- Haría falta `git`, un volumen persistente y una clave de despliegue.
- Un clon tiene estado: conflictos, historial creciente y bloqueos que habría que reparar a mano.
- Para leer unas cientos de notas y crear archivos sueltos, la API basta.

## Por qué las capturas no editan notas
- Crear un archivo nuevo no puede chocar con lo que Obsidian esté editando: no hay conflictos de Git.
- Nada de lo que venga de la app o de Claude puede sobrescribir o borrar lo escrito por la persona.
- El ordenado posterior (mover la captura a su sitio) lo hace Carlos o su ritual de cierre, donde se puede revisar.

## Consecuencias
- Una captura tarda en llegar a Obsidian lo que tarde su sincronización automática.
- Los cambios hechos en Obsidian se ven en la app como mucho 5 minutos después de subirse (o al pulsar «Sincronizar»).
- El contenido de las notas queda también en la base de datos y en sus copias de seguridad.
- El token de GitHub caduca (90 días): al caducar, se sigue viendo la última caché, «Cerebro» avisa de que el último intento falló y las capturas se quedan en la cola del dispositivo.
