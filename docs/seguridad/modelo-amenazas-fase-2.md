# Modelo de amenazas · fase 2, hito 2.1 (conector MCP)

Alcance: el endpoint `/mcp`, los tokens personales y las herramientas que leen y escriben tareas, horario, tiempo, hábitos, gimnasio y cuerpo. Método STRIDE.

## Qué se protege
Los datos personales (incluidos peso y medidas), la integridad del historial (horas, hábitos, entrenos) y el acceso a la cuenta.

## Fronteras de confianza
1. Internet → Traefik → API (`/mcp`).
2. Claude (con un token) → herramientas. Claude actúa por la persona, pero lee texto que puede venir de fuera.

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

## Qué hacer si se sospecha de un token
Ajustes → Conexiones → Revocar (o cambiar la contraseña, que revoca todos), revisar el uso de los últimos 7 días y, si se han alterado datos, restaurar la copia de la base de datos.
