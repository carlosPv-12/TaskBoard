# Fase 2 · registro de progreso (hito 2.1)

## Reglas acordadas
- Migraciones que solo añaden (o rellenan datos sin borrar): se aplican sin esperar y el SQL queda en `fase-2-resultado.md`. Si borran o cambian datos o columnas, se pregunta antes.
- Se pregunta también ante decisiones de producto que la especificación no resuelva. Lo técnico se decide y se apunta aquí.

## 2026-12-17 13:41 · Bloque A: tokens y servidor MCP base
**Hecho**
- Tokens personales (`tb_pat_`), registro de uso, Ajustes → Conexiones y `/mcp` con 7 herramientas de gimnasio, cuerpo y hábitos.
- Migración `ApiTokens` aplicada en local (SQL aprobado).
- `dotnet test` 82/82, `test:mobile` 81 comprobaciones sin desplazamiento, prueba con MCP Inspector.

**Decisiones**
- Los tokens solo valen en `/mcp`, no en la API REST. Cambiar o restablecer la contraseña los revoca.
- Máximo 10 tokens activos; límite de 60 lecturas y 20 escrituras por minuto y token, y 150 peticiones por minuto e IP en `/mcp`.
- `ModelContextProtocol.AspNetCore` 2.4.1. La imagen de la API (Ubuntu 24.04) ya trae `tzdata`.
- `test:mobile` cierra los entrenos de prueba de hace más de 12 h: su aviso tapaba los diálogos.
- Aviso al móvil: hook `Notification` en `~/.claude/settings.json` (fuera del repositorio), probado.

**Pregunta pendiente:** ninguna.
