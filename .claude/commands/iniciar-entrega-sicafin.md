---
description: Inicia el flujo SICAFIN para la historia SCRUM indicada sin asumir permisos remotos.
argument-hint: "<CLAVE SCRUM (ej. SCRUM-37)>"
---

# Iniciar entrega SICAFIN `$ARGUMENTS`

Historia: `$ARGUMENTS`. Lee `AGENTS.md`, `.agents/references/entrega-scrum.md`, `docs/agentes/FLUJO-ENTREGA-SCRUM.md` y `docs/agentes/PREPARACION.md`. Identifica alcance autorizado, rama base, worktree y ficha mediante `SICAFIN_PLAN_ROOT` (`<PLAN>/`). Lee los diagramas citados y resuelve Engram y CodeGraph para esa raíz absoluta. Si el pedido es de análisis, permanece en solo lectura.

Selecciona únicamente los roles afectados. Reutiliza los agentes existentes de producto, normativa, arquitectura, backend, datos, escritorio, QA y operación; incorpora `devsecops` o `git-github` según la entrega. Para desarrollo exige criterios `CA-n` comprobables. Para traspaso usa `docs/agentes/TRASPASO-JIRA.md`. No interrumpas al humano por cambios ordinarios dentro del alcance; sí ante contradicción o brecha de diseño (`ajuste-diseno`), riesgo no aceptado, publicación remota no autorizada o revisión cruzada requerida (`@PabloC2A` ↔ `@RDenis19`).
