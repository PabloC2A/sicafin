---
name: auditar-pr
description: Ejecuta auditoría adversarial ciega en solo lectura (Fase 6) sobre un PR o rama con las 6 fuentes autorizadas.
argument-hint: "[PR, rama o unidad]"
agent: revisor-critico
---

# Auditar PR / cambios (Fase 6)

Objetivo de auditoría: `${input:objetivo:Número de PR, rama o unidad}`

Opera en **solo lectura estricta** aplicando `.agents/skills/sicafin-auditoria-adversarial/SKILL.md` y `AGENTS.md`:

1. Inspecciona el diff, archivos tocados, ficha `APPROVED` en `../Planificacion/07_especificaciones_ia/unidades/`, esquema `database/sqlite/` y salidas reales de `compuerta.ps1`.
2. Contrasta contra las **6 fuentes autorizadas** en orden de prelación anti-obsolescencia: gobernanza (`AGENTS.md`, `../Planificacion/00_gobernanza/`), ficha `APPROVED`, esquema SQLite, contratos `.proto`/dependencias, código/pruebas/evidencia ejecutada y `../Planificacion/Leyes/`.
3. Aplica **debiasing adversarial** (no confíes en resúmenes del productor; verifica `crea`/`extiende`, cero `V2 DRAFT`, dinero `long`, desacoplamiento `DEC-78`, `ADR-031`/`ADR-032`, `Pooling=False`, `AsyncLocal`, `BEGIN IMMEDIATE`, `DEC-06`).
4. Etiqueta cada hallazgo/comprobación con `VERIFIED`, `PARTIALLY VERIFIED`, `FALSE` o `INSUFFICIENT EVIDENCE` y emite dictamen `APROBADO` o `CAMBIOS_REQUERIDOS`.
