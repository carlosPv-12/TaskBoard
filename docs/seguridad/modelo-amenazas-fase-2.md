# Modelo de amenazas · fase 2 (conector MCP, Inicio y cerebro)

Alcance: el endpoint `/mcp`, los tokens personales, las herramientas, la distribución de Inicio y el cerebro (notas traídas de GitHub, `/api/brain` y «+ Idea»). Método STRIDE.

## Qué se protege
Las notas personales del cerebro, el token de GitHub, los datos personales (incluidos peso y medidas), la integridad del historial (horas, hábitos, entrenos) y el acceso a la cuenta.

## Fronteras de confianza
1. Internet → Traefik → API (`/mcp`).
2. Claude (con un token) → herramientas. Claude actúa por la persona, pero lee texto que puede venir de fuera.
3. GitHub → API → navegador: el contenido de las notas es **texto externo** aunque el repositorio sea propio (puede incluir texto pegado de una web).
4. API → GitHub: la API escribe en el repositorio con un token propio.

## Amenazas

| STRIDE | Amenaza | Lo que hay | Riesgo que queda |
| --- | --- | --- | --- |
| **S** Suplantación | Adivinar o robar un token | 32 bytes aleatorios; solo se guarda su SHA-256; comparación en tiempo constante; caduca (30/90/365 días); revocable; máximo 10 activos; cambiar o restablecer la contraseña los revoca; 150 peticiones/min por IP | Quien copie un token puede usar sus permisos hasta que se revoque. Se guarda en la app de Claude, fuera del control de TaskBoard |
| **S** | Una web usa `/mcp` desde el navegador del usuario | `Origin` distinto de claude.ai/claude.com → 403; la sesión de la app no sirve en `/mcp` | Los clientes que no son navegadores no envían `Origin`: ahí protege solo el token |
| **T** Manipulación | **Una instrucción escondida en una nota, título o enlace hace que Claude llame a una herramienta de escritura** (marcar hecho, rehacer el día, apuntar horas) | Permisos separados por token; las herramientas de completar y marcar exigen confirmación en su descripción; las instrucciones del servidor avisan de que los textos son datos; no hay herramientas para borrar tareas, hábitos, tiempo ni entrenos; queda en el registro de uso | **Alto para la integridad, no eliminable desde el servidor:** la confirmación la respeta Claude, no la impone TaskBoard. Recomendación: en la app de Claude, dejar las herramientas de escritura en «preguntar siempre» |
| **T** | Sobrescribir con `dia_planificar reemplazar=true`, `tareas_guardar` o `habitos_guardar` | Sin `reemplazar` no se pisa un día empezado; el tiempo registrado se conserva siempre; `tareas_guardar` solo cambia lo que recibe y no borra pasos | No hay historial ni «deshacer» de notas, bloques o descripciones |
| **T** | Datos imposibles (tramos solapados, futuros, de 20 h; enlaces `javascript:`) | Validación en el servidor, igual para app y conector; solo enlaces http/https; Angular escapa los textos | Se pueden apuntar horas falsas pero plausibles |
| **R** Repudio | No saber qué hizo Claude | Registro por llamada: token, herramienta, éxito, duración (90 días); los tramos y tareas guardan su origen (app, Claude, a mano) | El registro **no guarda argumentos**: dice qué herramienta se usó, no qué cambió |
| **I** Revelación | Un token lee más de lo necesario | Permisos de lectura por área; un token no abre la API REST | `gym:read` incluye peso y medidas. Lo leído pasa a la conversación de Claude |
| **I** | Errores con detalles internos | Solo mensajes escritos a propósito; el resto va al log y se responde genérico | — |
| **D** Denegación | Inundar `/mcp` | 150/min por IP; por token 60 lecturas y 20 escrituras/min; límites de tamaño (30 bloques, 100 subtareas, textos) | Contadores en memoria: se reinician con la API y no sirven con varias réplicas |
| **E** Elevación | Usar un token para gestionar la cuenta o crear más tokens | `/api/tokens` y el resto del REST exigen sesión normal; cada herramienta declara su permiso y la API no arranca si falta | — |
| **E** | Ver o cambiar datos de otro usuario | Todas las consultas filtran por el usuario del token; los enlaces (área, tarea, rutina, hábito) se comprueban | Cubierto por pruebas en los servicios principales, no en cada herramienta |

## Cerebro (hito 2.2)

| STRIDE | Amenaza | Lo que hay | Riesgo que queda |
| --- | --- | --- | --- |
| **I** | Otra cuenta registrada en la app lee las notas | Solo la cuenta de `Brain:OwnerEmail`; sin esa variable nadie las ve. REST y herramientas lo comprueban | Quien controle esa cuenta (o su correo, para restablecer la contraseña) lee las notas. Conviene una contraseña larga y única |
| **I** | Se filtra el token de GitHub | Solo en variables de entorno del servidor; no se devuelve ni se registra; grano fino sobre un único repositorio; caduca | Con acceso al servidor se puede leer y reescribir ese repositorio (el historial de Git permite recuperarlo) |
| **I** | Las notas salen por la base de datos | Se excluyen `_privado`, `40-Vida`, `.claude`, `.obsidian` y `.trash` | La caché y las copias de seguridad contienen las notas sin cifrar |
| **T/E** | Una nota con HTML o `javascript:` ejecuta código en la app (XSS) y roba la sesión | El markdown se sanea con DOMPurify; se prohíben imágenes, estilos, formularios, marcos y SVG; los enlaces externos se abren aparte; comprobado en el navegador con una nota preparada | Depende de mantener DOMPurify al día. Un enlace externo pulsado lleva a donde diga la nota |
| **I** | Una nota hace que el móvil avise a un servidor ajeno | No se cargan imágenes ni recursos remotos | — |
| **T** | Recorrido de rutas (`..`, `%2e%2e`, barras invertidas) | Las rutas se validan y solo se buscan en la caché; el nombre de las capturas lo genera el servidor (letras, números y guiones) | — |
| **T** | **Instrucción escondida en una nota** que Claude obedece | Las herramientas de lectura devuelven el texto entre `<datos_del_cerebro>` y avisan de que son datos; `brain:read` y `brain:write` separados; la única escritura es crear una captura | Igual que arriba: lo respeta Claude, no lo impone el servidor. Un token con escritura en otras áreas podría usarse |
| **T** | La app sobrescribe o borra notas | Solo crea archivos nuevos en la bandeja | — |
| **D** | Muchas capturas o sincronizaciones agotan el límite de GitHub | Límite de peticiones por token e IP, sincronización manual 1/min, texto de 5.000 letras como máximo | — |
| **I** | Capturas pendientes guardadas en el móvil | Cola por cuenta en el almacenamiento de la app, hasta que se envían | Siguen ahí tras cerrar sesión, legibles para quien acceda al dispositivo desbloqueado con herramientas de desarrollo |
| **R** | No saber quién creó una captura | El archivo lleva su origen (app o conector) y queda el commit; las llamadas con token se registran sin contenido | El mensaje del commit incluye las primeras 50 letras |

## Sesión de la app (ADR 0004)

| STRIDE | Amenaza | Lo que hay | Riesgo que queda |
| --- | --- | --- | --- |
| **S** | Usar un refresh token robado | Rotación; ligado al `deviceId`; reutilizar uno viejo cierra todas las sesiones; lista de dispositivos y cierre uno a uno | Con token **y** `deviceId` (acceso al dispositivo o XSS) se puede usar |
| **S** | Aprovechar la recuperación de respuesta perdida | Solo mismo `deviceId`, sustituto sin usar y menos de 7 días; queda registrado con fecha e IP | El ladrón con ambos datos entra hasta que la app vuelve a renovar |
| **D** | Un dispositivo antiguo o cerrado echa a los demás | Las sesiones cerradas a propósito no disparan la detección | Un token viejo sin cerrar presentado fuera de las condiciones sigue cerrando todo, a propósito |
| **R** | No enterarse de un robo | Registro de recuperaciones, reutilizaciones e intentos desde otro dispositivo (90 días) | No avisa: hay que mirarlo |

## Publicación del APK (ADR 0005)

| | Amenaza | Qué se hace | Riesgo que queda |
| --- | --- | --- | --- |
| **S/E** | Otra cuenta u otro token publican un APK | Solo la cuenta de `App:OwnerEmail` (o `Brain:OwnerEmail`); un token necesita `app:publish`, que no va en las plantillas de Claude y dura 30 días como máximo | Quien controle tu cuenta puede publicar |
| **T** | **Con el token robado se publica un APK malicioso** | Certificado fijado (`App__SigningCertSha256`): todos los firmantes de todos los bloques v2/v3 deben ser el tuyo. La firma no se verifica en el servidor: quien ponga tu certificado sin tu clave produce un APK que Android no instala | Puede dejar la descarga rota (un APK que no se instala) hasta borrar `release.json`. La clave de firma sí permite todo: guárdala fuera del servidor |
| **T** | Engañar al servidor con un bloque distinto del que verá el móvil | Se miran todos los bloques y el final del ZIP se localiza como en Android | Un esquema de firma futuro habría que añadirlo |
| **T** | Publicar por error un APK equivocado | Se exige paquete, certificado, que no sea de depuración y `versionCode` mayor | — |
| **D** | Un `versionCode` enorme bloquea las siguientes | Solo tu cuenta publica | Se deshace borrando `release.json` por SSH |
| **D** | Archivos gigantes o manipulados | Máximo 100 MB, 10 por minuto e IP, manifiesto limitado a 1 MB y bloque de firma a 10 MB, se guardan las 3 últimas | — |
| **I** | El token queda en el ordenador que publica | Variable de entorno, solo por https, permiso único y 30 días | Sin cifrar en el perfil de Windows |

## Qué hacer si se sospecha de un token
Ajustes → Conexiones → Revocar (o cambiar la contraseña, que revoca todos), revisar el uso de los últimos 7 días y, si se han alterado datos, restaurar la copia de la base de datos.

Si se sospecha del token de GitHub: revocarlo en GitHub, crear otro y cambiar `Brain__GitHubToken` en Coolify.
