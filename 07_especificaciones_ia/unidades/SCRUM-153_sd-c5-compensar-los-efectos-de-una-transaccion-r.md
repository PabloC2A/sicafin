# SCRUM-153 · SD-C5 Compensar los efectos de una transacción revertida

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 9 · 3 · High |

## Objetivo

El reverso de una transacción (CU-D2.2) deshace lo que hizo la operación original según su tipo: los movimientos de ahorro, la imputación del pago de un crédito o el cobro de un cargo. Nada se borra: cada efecto se compensa con un registro nuevo.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Backend Developer**

- `src/SICAFIN.Aplicacion/Comun/CompensarReverso.cs` · **crea**
- `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs` (solo el registro de esta pieza) · **extiende** (la crea U-01)

**QA Engineer**

- `tests/SICAFIN.Pruebas/Comun/CompensarReversoPruebas.cs` · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-153/CA-n")]`.

- **CA-1.** Al revertir un depósito, un retiro o una transferencia, cada movimiento de ahorro queda compensado con uno de naturaleza contraria y el saldo vuelve al valor anterior.
- **CA-2.** Al revertir un cobro de cuota, la imputación se deshace y cada cuota vuelve al estado que tenía antes del pago; si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **CA-3.** Al revertir un cobro de cargo, el cargo vuelve a PENDIENTE con su saldo anterior.
- **CA-4.** Un desembolso no se revierte por este camino: el sistema indica que se corrige con su anulación.

## Depende de o invoca

U-01, SCRUM-83
