---
description: Orquesta las Fases 2-5 de una unidad APPROVED: arquitecto -> qa / backend / frontend -> compuerta -> revisor-critico.
argument-hint: "<UNIDAD (ej. SCRUM-37)>"
---

# Implementar unidad `$ARGUMENTS` (Fases 2–5)

Orquesta la implementación completa de `$ARGUMENTS` conforme a `AGENTS.md` y `.agents/skills/sicafin-implementacion/SKILL.md`.

1. **Precondición (Fase 1):** confirma que `$ARGUMENTS` es V1 `APPROVED` en `../Planificacion/07_especificaciones_ia/01_PLAN.md` y lee `../Planificacion/07_especificaciones_ia/unidades/$ARGUMENTS.md`.
2. **Contratos y arquitectura (Fase 2 — `arquitecto`, `opus`):**
   - Define o extiende `.proto` en `src/SICAFIN.Contratos/`, estructura modular (`IModuloServicio`) y fronteras en `tests/SICAFIN.Pruebas/Arquitectura/` respetando `crea`/`extiende` (`DEC-81`).
3. **Construcción y pruebas en paralelo (Fase 3):**
   - `qa` (`sonnet`): redacta pruebas por criterio `[Trait("Historia", "$ARGUMENTS")]` y `[Trait("Criterio", "$ARGUMENTS/CA-n")]` sobre copia temporal `BaseDePrueba`.
   - `backend` (`sonnet`): implementa dominio (`long`, `Guid.CreateVersion7()`, `ADR-034`), aplicación (`Resultado<T>`), repositorios Dapper (`ADR-035`, `Pooling=False`, `AsyncLocal`, `BEGIN IMMEDIATE`) y módulo gRPC.
   - `frontend` (`sonnet`): implementa pantalla Avalonia/FluentAvalonia y ViewModel MVVM contra `SICAFIN.Contratos` (`DEC-78`).
4. **Compuerta y auditoría ciega (Fases 4–5):**
   - Ejecuta `pwsh -File .agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1` (límite `MAX_RETRIES = 2`).
   - Invoca a `revisor-critico` (`opus`, solo lectura) bajo `Productor ≠ Revisor` para emitir dictamen `APROBADO` o `CAMBIOS_REQUERIDOS`, previo a revisión cruzada **Pablo Criollo ↔ Denis Ruiz** y aprobación del PO.
