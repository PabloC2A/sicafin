# SCRUM-87 · Probar respaldo y restauración

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 4 · 3 · High |

## Objetivo

Respaldo cifrado fuera del equipo (frecuencia mínima semanal, como parámetro de la caja, y automático antes de cada cierre de mes) y restauración en un equipo nuevo. Adelantado al Sprint 4 (plan de 15 sprints, DEC-82) por ser riesgo crítico de pérdida de datos; se ejecuta como prueba técnica paralela y no bloquea los entregables funcionales.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Backend Developer**

- `src/SICAFIN.Infraestructura.Operacion/RespaldoBase.cs` · **crea**
- `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs` (solo el registro de esta pieza) · **extiende** (la crea U-01)

**QA Engineer**

- `tests/SICAFIN.Pruebas/Infraestructura/RespaldoRestauracionPruebas.cs` · **crea**
- `docs/operacion/prueba-restauracion.md` · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-87/CA-n")]`.

- **CA-1.** Al cerrar el Sprint 4: restauración en otra PC con verificación de integridad de la base (`PRAGMA integrity_check` = ok) y de la versión de esquema.
- **CA-2.** Se repite al cerrar el primer sprint en que estén integrados el depósito, el retiro y el cierre de turno (SCRUM-46, SCRUM-47 y SCRUM-48), con los datos de ventanilla ya registrados (turnos, depósitos y retiros).
- **CA-3.** Se repite al cerrar el primer sprint en que estén integrados el sellado de la bitácora y el cuadre de auxiliares con la contabilidad (SCRUM-61 y SCRUM-55): restauración con verificación de la cadena de bitácora y cuadre contable.
- **CA-4.** Se repite en el piloto (SCRUM-88, Sprint 15) con los datos de la caja.
- **CA-5.** La copia sale cifrada y no lleva la clave: la restauración en el otro equipo abre la copia solo con la clave de cifrado que la fábrica de conexiones recibe de la configuración del servicio de ese equipo (`SCRUM-80`; `ADR-031`, SQLite3 Multiple Ciphers compatible SQLCipher v4), y con otra clave no la abre. La verificación incluye la clave de recuperación en dos custodios conforme a `ADR-031`.
- **CA-6.** Los archivos contables y sus respaldos se conservan 10 años en físico desde la conclusión de la operación y 15 en digital (CUC, marco conceptual, num. 8), y los registros de prevención de lavado, 10 años en físico y 15 en digital (SEPS-2025-0174 Art. 53); no se elimina nada con investigación, reclamo o litigio abierto (DEC-69, RNF-25).
- **CA-7.** La prueba usa el procedimiento de CU-D16.1 (respaldar y restaurar la base) en cuanto esté construido; antes se ejecuta por script.

Los criterios CA-2, CA-3 y CA-4 son repeticiones de verificación: no llevan una prueba xUnit separada; al cerrar el sprint que corresponde, se vuelve a correr la prueba de CA-1 (`dotnet test tests/SICAFIN.Pruebas --filter "Criterio=SCRUM-87/CA-1"`) sobre una copia con esos datos y el resultado se anota en `docs/operacion/prueba-restauracion.md`.

## Depende de o invoca

U-01, SCRUM-80
