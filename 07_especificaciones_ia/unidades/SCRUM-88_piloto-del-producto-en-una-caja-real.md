# SCRUM-88 · Piloto del producto en una caja real

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Ejecución humana / operativa** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 15 · 8 · Highest |

## Objetivo

Operar el alcance de la V1 en una caja de ahorro real y validarlo conforme a `10_producto/PLAN_DE_PILOTO.md`. El paralelo temprano de ahorro y caja del Hito 1 aporta evidencia operativa. La conciliación de apertura y los dos cierres mensuales de aceptación corresponden al piloto integral de esta unidad.

> Unidad operativa de validación en campo en una caja real (`10_producto/PLAN_DE_PILOTO.md`). El Sprint 15 (2 semanas) cubre el arranque —carga de saldos de apertura a la fecha de corte— y el inicio del paralelo asistido; la operación paralela asistida continúa durante ~8 semanas adicionales (duración total orientativa de ~10 semanas) hasta completar dos cierres mensuales con diferencia cero.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general).

**Product Owner**

- `docs/piloto/` · **crea**

## Criterios de aceptación

Criterios operativos de validación en campo; no corresponden a pruebas unitarias xUnit y se verifican conforme a `10_producto/PLAN_DE_PILOTO.md`.

- **CA-1.** Carga de datos de apertura de fuentes oficiales identificadas por la caja a la fecha de corte, conciliada con CU-D8.3 y firmada por el contador y el representante legal. Mientras no haya saldos verificables, la actividad permanece en ensayo.
- **CA-2.** Arranque en el Sprint 15 (2 semanas) y operación paralela asistida durante ~8 semanas adicionales hasta completar dos cierres mensuales con diferencia cero en saldos y cuadre contable exacto (turnos diarios, ahorro, crédito, contabilidad, estructuras SEPS y RESU).
- **CA-3.** Hallazgos registrados como elementos del Product Backlog y acta de aceptación firmada por el representante legal, el contador de la caja y el Product Owner.

## Depende de o invoca

—
