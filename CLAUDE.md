# CLAUDE.md · Adaptador Claude Code para SICAFIN

@AGENTS.md

Adaptador operativo de **Claude Code** sobre `SICAFIN`. Toda regla de negocio, normativa (`DEC-43`, `DEC-44`), precisión (`long`) y seguridad (`ADR-031`, `ADR-032`) reside en `AGENTS.md`.

## Subagentes y modelos (`.claude/agents/`)
- **`haiku`:** `producto` (solo lectura; `sicafin-producto-normativo`).
- **`sonnet`:** `normativo` (`sicafin-producto-normativo` + `<PLAN>/Leyes/`), `backend` (`sicafin-dotnet-hardening` + `sicafin-implementacion`), `sqlite-datos` (`sicafin-sqlite-regulatorio`), `frontend` (`sicafin-frontend-avalonia` + `sicafin-implementacion`), `qa` (`sicafin-qa-pruebas`), `devops-release` (`sicafin-devops-operacion`), `devsecops` (solo lectura; fronteras STRIDE `F1`–`F4`), `git-github` (trazabilidad PR/issues/Jira).
- **`opus`:** `arquitecto` (`sicafin-implementacion` + `uml-engineering`) y `revisor-critico` (`sicafin-auditoria-adversarial`, sin `Edit`/`Write`/`Bash`).

## Comandos SDLC (`.claude/commands/`)
- `/iniciar-entrega-sicafin <SCRUM-n>`: entrada al flujo común (`docs/agentes/FLUJO-ENTREGA-SCRUM.md`).
- `/refinar-unidad <UNIDAD>`: Fase 1 (Jira `SCRUM` ↔ `<PLAN>/07_especificaciones_ia/unidades/` + `DEC-36`).
- `/implementar-unidad <UNIDAD>`: Fases 2–5 (`arquitecto` → `qa`/`backend`/`frontend` → `revisor-critico`).
- `/verificar-compuerta [UNIDAD]`: Fase 5 (`.agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1`).
- `/auditar-pr <PR|RAMA>`: Fase 6 (auditoría ciega `revisor-critico` con 6 fuentes).
- `/preparar-release-pr <RAMA>`: Fase 7 (rama, `CODEOWNERS`, etiquetas `excepcion-*` y CI).

## `<PLAN>/` (`SICAFIN_PLAN_ROOT`), hooks y anti-bucle
- Consulta `<PLAN>/` (`00_gobernanza/`, `01_diagramas/`, `02_planificacion/`, `07_especificaciones_ia/`, `Leyes/`) en **solo lectura** resolviendo la ruta local absoluta en `$env:SICAFIN_PLAN_ROOT`.
- `.claude/settings.json` bloquea rutas protegidas, secretos, `packages.lock.json` y `Directory.Packages.props`, y enlaza `.agents/hooks/guard_seguridad.py` (`PreToolUse`) y `.agents/hooks/check_encoding.py` (`PostToolUse`).
- Valida con `pwsh -File .agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1`. Ante 2 fallos seguidos (`MAX_RETRIES = 2`), escala a `arquitecto`, `revisor-critico` o **Pablo Criollo ↔ Denis Ruiz**.
