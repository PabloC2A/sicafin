---
name: iniciar-entrega-sicafin
description: Inicia el flujo SICAFIN para la historia indicada sin asumir permisos remotos.
agent: agent
---

Historia: `${input:historia:Clave SCRUM}`. Lee docs/PILOTO_AGENTES.md y docs/agentes/PREPARACION.md. Identifica alcance autorizado, base, worktree y ficha mediante SICAFIN_PLAN_ROOT. Lee los diagramas citados y resuelve Engram y CodeGraph para esa raíz. Si el pedido es de análisis, permanece en lectura.

Selecciona solo los roles afectados. Reutiliza los agentes existentes de producto, arquitectura, backend, datos, escritorio, QA y operación; incorpora devsecops o git-github según la entrega. Para desarrollo exige criterios comprobables. Para traspaso usa docs/agentes/TRASPASO-JIRA.md. No interrumpas al humano por cambios ordinarios dentro del alcance; sí por una contradicción de negocio, riesgo no aceptado, publicación no autorizada o revisión cruzada requerida.
