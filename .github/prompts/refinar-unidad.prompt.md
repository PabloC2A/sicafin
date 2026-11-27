---
name: refinar-unidad
description: Refina una unidad V1 antes de implementarla (Fase 1), contrastando Jira SCRUM, ficha en ../Planificacion/07_especificaciones_ia/unidades/ y controles DEC-36.
argument-hint: "[UNIDAD, ej. SCRUM-37]"
agent: agent
---

# Refinar unidad (Fase 1)

Unidad objetivo: `${input:unidad:Código de unidad (ej. SCRUM-37)}`

Ejecuta el refinamiento en **solo lectura** conforme a `AGENTS.md` y `.agents/skills/sicafin-producto-normativo/SKILL.md`:

1. **Alcance y backlog (`producto`):**
   - Verifica en Jira (`proyecto SCRUM`, `DEC-04`) y `../Planificacion/07_especificaciones_ia/01_PLAN.md` que la unidad pertenece a **V1** y posee estado **`APPROVED`** (rechaza V2 `DRAFT`).
   - Lee `../Planificacion/07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md` y `../Planificacion/07_especificaciones_ia/unidades/<UNIDAD>.md`.
   - Confirma dependencias integradas y clasifica archivos compartidos `crea` vs `extiende` (`DEC-81`).
2. **Trazabilidad regulatoria (`normativo`):**
   - Valida prelación `DEC-44` contra `../Planificacion/00_gobernanza/VERIFICACION_NORMATIVA.md` y `../Planificacion/Leyes/`.
   - Verifica los cuatro controles `DEC-36` (RO + artículo, verificación cruzada, parametrización en `reg_parametro_normativo` sin literales en C#, revisión periódica) y filosofía `DEC-43`.
3. **Resultado:** entrega resumen trazable para el PO con estado `APPROVED`, dependencias, matriz `crea`/`extiende`, parámetros normativos y ambigüedades antes de implementar.
