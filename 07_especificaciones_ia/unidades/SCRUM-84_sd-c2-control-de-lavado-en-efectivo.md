# SCRUM-84 · SD-C2 Control de lavado en efectivo

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 5 · 3 · Highest |

## Objetivo

Todos los umbrales de control en efectivo se leen de `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`, `vigente_hasta IS NULL`) por código, sin valores fijos en el código fuente: desde `UMBRAL_LICITUD` mensual en efectivo se exige el formulario de licitud (SEPS-2025-0174 Art. 42.2); en un pago, una liquidación o el cumplimiento de una obligación, el efectivo que, solo o acumulado con la misma persona dentro de `DIAS_ACUMULADO_UMBRAL`, llega a `EFECTIVO_MAXIMO` se rechaza (SEPS-2025-0174 Art. 58); y la operación que llevaría el saldo de la cuenta del socio, o los créditos a su favor en la ventana vigente, a `UMBRAL_RESU` también se rechaza (JPRF Art. 316 num. 6; la valida `SCRUM-85`, `SD-C3`) y genera aquí su alerta. Cada rechazo genera la alerta para el oficial de cumplimiento, que la analiza y decide; el sistema no retiene fondos.

> Toda alerta exige un oficial de cumplimiento vigente (`pla_alerta_lavado.oficial_id`, `trg_pla_alerta_lavado__oficial_vigente`). Por eso SD-C2 depende de SCRUM-106 (CU-D4.1, flujo 3a: designación del oficial), que va antes en el mismo sprint; SCRUM-107 (requisitos del cargo) va en el sprint 4.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Backend Developer**

- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/AlertaLavado.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/FormularioLicitud.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/MotorPla.cs` · **crea**
- `src/SICAFIN.Aplicacion/Comun/ControlLavado.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/AlertaLavadoRepositorio.cs` (SQL con Dapper de `pla_alerta_lavado`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/FormularioLicitudRepositorio.cs` (SQL con Dapper de `pla_formulario_licitud`) · **crea**
- `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs` (solo el registro de esta pieza) · **extiende** (la crea U-01)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/AlertaLavadoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/FormularioLicitudPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/MotorPlaPruebas.cs` · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/Comun/ControlLavadoPruebas.cs` · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-84/CA-n")]`. Esta unidad crea `AlertaLavado`, `FormularioLicitud`, sus repositorios y sus pruebas de dominio para que `MotorPla.cs` y `ControlLavado.cs` compilen y verifiquen `CA-2` y `CA-4` autónomamente en el Sprint 5 antes de `SCRUM-46`.

- **CA-1.** Los umbrales se leen exclusivamente de `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`, `vigente_hasta IS NULL`) mediante `IParametrosVigentes`, sin constantes en el código: `UMBRAL_LICITUD`, `EFECTIVO_MAXIMO`, `UMBRAL_RESU`, `DIAS_ACUMULADO_UMBRAL` y `TOPE_RESU_INCLUSIVO`.
- **CA-2.** Una operación rechazada no crea transacción ni comprobante; el servicio aplica **registro secuencial** (ejecuta primero `ROLLBACK` de la operación rechazada y, después, abre una transacción nueva `BEGIN IMMEDIATE … COMMIT` para guardar `pla_alerta_lavado` en estado `PENDIENTE`) con la señal sembrada (`RECHAZO_EFECTIVO_MAXIMO`, `RECHAZO_TOPE_RESU` o `FRACCIONAMIENTO`), el motivo, la contraparte si existe y el oficial de cumplimiento vigente.
- **CA-3.** Bordes del efectivo máximo (con valor semilla de prueba `EFECTIVO_MAXIMO` = USD 10.000) en un cobro de cuota en efectivo: USD 9.999,99 se registra; USD 10.000,00 se rechaza; USD 6.000 más USD 4.000 del mismo socio dentro de `DIAS_ACUMULADO_UMBRAL` rechaza el segundo y genera además la señal `FRACCIONAMIENTO`; un pago fuera de la ventana ya no suma.
- **CA-4.** Bordes del formulario de licitud (con valor semilla de prueba `UMBRAL_LICITUD` = USD 5.000 mensuales): con USD 4.999,99 en efectivo en el mes no se exige; al llegar a USD 5.000,00 se exige antes de finalizar.
- **CA-5.** Bordes de `UMBRAL_RESU`: los mismos de `SCRUM-85`; la alerta la crea esta unidad.
- **CA-6.** Cambiar `EFECTIVO_MAXIMO`, `UMBRAL_LICITUD` o `DIAS_ACUMULADO_UMBRAL` en `reg_parametro_normativo` vigente cambia inmediatamente el comportamiento de rechazo y de exigencia del formulario de licitud sin tocar el código fuente.

La alerta y el resultado del rechazo se confirman juntos en la segunda unidad. Si falla su escritura, el servicio devuelve error técnico recuperable y el cliente conserva el ComandoId. Un rechazo funcional que anuncia una alerta requiere confirmación previa de esa evidencia.

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **N-09:** El sistema no retiene fondos ante una operación inusual. *En el código:* Obligatorio: ninguna unidad retiene fondos por decisión propia ni crea bloqueos de tipo RETENCION_PLA; la única excepción es SCRUM-144, que lo registra al aplicar una orden de inmovilización de la UAFE (Ley de Lavado Art. 17.3). Rechazar una operación por un tope (N-10) no es retener: no se registra nada y el socio conserva su dinero.

## Depende de o invoca

U-01, SCRUM-83, SCRUM-106
