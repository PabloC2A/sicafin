---
description: Refina una unidad V1 antes de implementarla (Fase 1): contrasta Jira SCRUM, ficha en ../Planificacion/07_especificaciones_ia/unidades/ y controles DEC-36.
argument-hint: "<UNIDAD (ej. SCRUM-37)>"
---

# Refinar unidad `$ARGUMENTS` (Fase 1)

Ejecuta el refinamiento previo de la unidad `$ARGUMENTS` en **solo lectura** siguiendo `AGENTS.md` y `.agents/skills/sicafin-producto-normativo/SKILL.md`.

1. **Alcance y backlog (`producto`, modelo `haiku`):**
   - Verifica en Jira (`proyecto SCRUM`, `DEC-04`) y en `../Planificacion/07_especificaciones_ia/01_PLAN.md` que `$ARGUMENTS` pertenece a la **V1** y tiene estado **`APPROVED`** (si es `DRAFT` de V2, detén y rechaza).
   - Lee `../Planificacion/07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md` y `../Planificacion/07_especificaciones_ia/unidades/$ARGUMENTS.md`.
   - Comprueba dependencias previas integradas y clasifica archivos compartidos `crea` vs `extiende` (`DEC-81`).
2. **Trazabilidad regulatoria (`normativo`, modelo `sonnet`):**
   - Valida prelación `DEC-44` contra `../Planificacion/00_gobernanza/VERIFICACION_NORMATIVA.md` y `../Planificacion/Leyes/`.
   - Comprueba los cuatro controles `DEC-36` (fuente RO + artículo, verificación cruzada, parametrización en `reg_parametro_normativo` sin literales en C#, revisión periódica) y filosofía `DEC-43`.
3. **Salida:** entrega resumen listo para el PO con estado `APPROVED`, dependencias, matriz `crea`/`extiende`, parámetros normativos y ambigüedades bloqueantes antes de pasar a `/implementar-unidad`.
