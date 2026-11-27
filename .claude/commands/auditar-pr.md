---
description: Ejecuta auditoría adversarial independiente en solo lectura sobre un PR o rama (Fase 6) usando las 6 fuentes autorizadas.
argument-hint: "<PR | RAMA | UNIDAD>"
---

# Auditar PR / cambios `$ARGUMENTS` (Fase 6)

Delega en el subagente **`revisor-critico`** (`opus`, solo lectura estricta sin `Edit`, `Write` ni `Bash`) siguiendo `.agents/skills/sicafin-auditoria-adversarial/SKILL.md`.

1. **Insumos de revisión:** `git diff` / archivos tocados de `$ARGUMENTS`, ficha `../Planificacion/07_especificaciones_ia/unidades/`, salidas reales de `compuerta.ps1` y esquema `database/sqlite/`.
2. **Contraste obligatorio contra las 6 fuentes autorizadas:**
   - Constitución y decisiones (`AGENTS.md`, `../Planificacion/00_gobernanza/`).
   - Ficha `APPROVED` (`07_especificaciones_ia/unidades/`, excluyendo V2 `DRAFT`).
   - Modelo físico SQLite (`181` tablas `STRICT`, `954` disparadores).
   - Contratos `.proto`, `Directory.*.props`, `docs/LICENCIAS_TERCEROS.md`.
   - Código, pruebas `[Trait("Criterio", ...)]` y evidencia observada de compuerta.
   - Normativa primaria (`../Planificacion/Leyes/`, `DEC-44`, `DEC-36`).
3. **Debiasing y calibración:** verifica cada hallazgo y afirmación con etiquetas explícitas (`VERIFIED`, `PARTIALLY VERIFIED`, `FALSE`, `INSUFFICIENT EVIDENCE`). Emite dictamen `APROBADO` o `CAMBIOS_REQUERIDOS` con severidad, archivo, línea y regla violada.
