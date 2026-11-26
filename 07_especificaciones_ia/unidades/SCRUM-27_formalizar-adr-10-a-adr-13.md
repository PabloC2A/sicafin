# SCRUM-27 · Formalizar ADR-10 a ADR-13

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 14 · 2 · High |

## Objetivo

Formalizar los cuatro ADR pendientes del modelo físico.

* **ADR-10 Saldos:** los movimientos son la fuente; el saldo guardado solo cambia con un movimiento y una vista lo concilia contra la suma (SCRUM-82).
* **ADR-11 Procesos programados:** cada proceso registra su ejecución con estado, reintentos y punto de reanudación; usuario de sistema propio; idempotente por fecha; un registro que falla se omite y se informa (SCRUM-86).
* **ADR-12 Continuidad:** respaldo diario cifrado fuera del equipo y antes de cada cierre; restauración probada en un equipo nuevo, con RPO y RTO definidos (SCRUM-87).
* **ADR-13 Autoridad de reglas:** la base valida invariantes (partida doble, inmutabilidad, períodos cerrados); el dominio valida las reglas normativas parametrizadas; la pantalla solo ayuda a capturar.

> Cada criterio se prueba con `AdrPruebas.cs` (QA): el ADR existe en `docs/adr/`, tiene estado, contexto, decisión y consecuencias, y cita su origen. Así la compuerta encuentra una prueba por criterio.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `docs/adr/ADR-010.md` · **crea**
- `docs/adr/ADR-011.md` · **crea**
- `docs/adr/ADR-012.md` · **crea**
- `docs/adr/ADR-013.md` · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/Documentacion/AdrPruebas.cs` · **extiende** (la crea SCRUM-26)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-27/CA-n")]`.

- **CA-1.** Cuatro ADR agregados al LEEME del modelo físico.

## Depende de o invoca

U-00, SCRUM-26
