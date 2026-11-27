---
applyTo: "tests/**/*.cs"
---

# Estándares de Pruebas xUnit v3 — SICAFIN

Complementa `AGENTS.md`, sigue `.agents/skills/sicafin-qa-pruebas/SKILL.md` y ejecuta la compuerta `.agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1` para todo archivo bajo `tests/`.

## Trazabilidad, aislamiento y criterios (`Productor ≠ Revisor`)
- Redactar pruebas de aceptación desde los criterios `CA-n` de `../Planificacion/07_especificaciones_ia/unidades/<UNIDAD>.md`, nunca relajando aserciones para encubrir defectos en `src/`.
- Etiquetar todo método con `[Trait("Historia", "<UNIDAD>")]` y `[Trait("Criterio", "<UNIDAD>/CA-n")]` (y `[Trait("Categoria", "Carga")]` solo en pruebas pesadas excluidas de la suite diaria).
- **Aislamiento de BD:** heredar de `BaseDePrueba` para operar sobre una copia temporal de `database/sqlite/caja-inicial.db` con `00_pragmas.sql`, `sha256()` y `ctx_sesion()`. Prohibido mutar la base entregada.
- **Verificación exacta de rechazos:** comprobar el código exacto de `Error.Funcional` y verificar que los disparadores reales de SQLite bloquean operaciones inválidas.
- **Fronteras de escritura:** `qa` escribe en `Humo/`, `Nucleo/`, `D1/`–`D16/`, `Infraestructura/`, `Carga/`, `Documentacion/` y `Comun/` (salvo `BaseDePrueba.cs`); `Dominio/` corresponde a `backend` y `Arquitectura/` a `arquitecto`.
- **Compuerta local:** validar con `pwsh -File .agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1` y detener tras `MAX_RETRIES = 2` ante fallos repetidos.
