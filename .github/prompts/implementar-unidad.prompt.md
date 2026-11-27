---
name: implementar-unidad
description: Orquesta las Fases 2-5 de una unidad APPROVED desde el contrato gRPC hasta la compuerta y auditoría ciega EGM.
argument-hint: "[UNIDAD, ej. SCRUM-37]"
agent: agent
---

# Implementar unidad (Fases 2–5)

Unidad objetivo: `${input:unidad:Código de unidad APPROVED (ej. SCRUM-37)}`

Orquesta la implementación respetando `AGENTS.md` y `.agents/skills/sicafin-implementacion/SKILL.md`:

1. **Precondición:** confirma estado `APPROVED` en `../Planificacion/07_especificaciones_ia/01_PLAN.md` y lee `../Planificacion/07_especificaciones_ia/unidades/<UNIDAD>.md`.
2. **Contratos y estructura (`arquitecto`):** diseña o extiende `.proto` en `src/SICAFIN.Contratos/`, modularidad `IModuloServicio` y pruebas de arquitectura respetando `crea`/`extiende` (`DEC-81`).
3. **Construcción en paralelo:**
   - `qa`: redacta pruebas `[Trait("Historia", "<UNIDAD>")]` y `[Trait("Criterio", "<UNIDAD>/CA-n")]` desde los criterios `CA-n` usando `BaseDePrueba`.
   - `backend`: implementa dominio (`long`, `Guid.CreateVersion7()`, `ADR-034`), aplicación (`Resultado<T>`), Dapper (`ADR-035`, `Pooling=False`, `AsyncLocal`, `BEGIN IMMEDIATE`) y módulo gRPC.
   - `frontend`: implementa vistas Avalonia/FluentAvalonia y ViewModels MVVM contra `SICAFIN.Contratos` (`DEC-78`).
4. **Verificación y auditoría (`Productor ≠ Revisor`):**
   - Ejecuta `pwsh -File .agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1` (`MAX_RETRIES = 2`).
   - Somete el diff a `revisor-critico` (solo lectura) previo a revisión cruzada **Pablo Criollo ↔ Denis Ruiz** y aprobación del PO.
