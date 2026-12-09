# Reglas de SICAFIN (Antigravity)

Regla operativa compacta. La constitución completa, invariantes y comandos viven en [AGENTS.md](../../AGENTS.md) (lectura obligatoria; no duplicar su contenido).

## Superficie protegida y formato

- **Secretos bloqueados (lectura/escritura):** `.env`, `.env.*`, `*.key`, `*.pfx`, `*.pem`, `*.p12`.
- **Rutas protegidas (escritura restringida):** `database/**`, `docs/LICENCIAS_TERCEROS.md`, `packages.lock.json`, `Directory.Packages.props` y carpetas de `<PLAN>/` (`00_gobernanza/**`..`10_producto/**`, `Leyes/**`). Toda excepción en `database/**` exige PR con etiqueta autorizada, pruebas previas/posteriores, `proteccion-datos` y aprobación exclusiva de `@PabloC2A`. Contrato SQLite vigente: `183/27/972/369/636/1273` (`user_version = 4`).
- **Hooks (`.agents/hooks.json`):** `guard_seguridad.py` (`PreToolUse`) y `check_encoding.py` (`PostToolUse`). Archivos `.md`, `.json` y `.py` en UTF-8 sin BOM y LF (`\n`).

## Skills, MCP y anti-bucle

- Cargar la skill de `.agents/skills/` según el rol SDLC indicado en [AGENTS.md](../../AGENTS.md) y seguir el [contrato operativo de entrega SCRUM](../references/entrega-scrum.md).
- Consultar [herramientas-mcp.md](../references/herramientas-mcp.md) para configuración portable y precedencia MCP.
- **`MAX_RETRIES = 2`:** ante dos fallos consecutivos sobre la misma causa, detener edición repetitiva, documentar comando, error exacto y causa raíz, y escalar a `revisor-critico`, `arquitecto` o al responsable humano.
