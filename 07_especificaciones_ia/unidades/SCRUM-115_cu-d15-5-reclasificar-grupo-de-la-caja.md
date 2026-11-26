# SCRUM-115 · CU-D15.5 Reclasificar grupo de la caja

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D15.5 Reclasificar grupo de la caja · módulo D15 Procesos programados |
| Actor | Reloj del sistema (secundarios: Contador) |
| Sprint · puntos · prioridad | 11 · 2 · High |
| Permiso | `d15.reclasificar_grupo_de_la_caja` · Contador=P, Representante legal=P, Reloj del sistema=E · Equipo principal · SICAFIN.Servicio (planificador) |

## Objetivo

Como reloj del sistema, quiero reclasificar grupo de la caja.

**Resultado esperado:** Grupo vigente actualizado; cambian los requisitos de los cargos (CU-D4.2).

**Precondición:** Cierre del ejercicio.

**Flujo principal (de la ficha):**

1. El reloj dispara el cierre del ejercicio.
2. El sistema verifica el tope de activos de las cajas.
3. El sistema calcula el grupo que corresponde a los activos según la tabla de la SEPS y lo registra en el historial.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D15 Procesos programados`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D15.5 Reclasificar grupo de la caja` · comunes: SD-C3 · fragmentos: opt
- Clases: AlertaLavado, GrupoCaja, Institucion, ValidadorLimites (páginas: Aplicación · Procesos programados | Prevención de lavado de activos | Regulación y límites)
- Operaciones que debe tener el código, con la firma del diagrama de clases: GrupoCaja.corresponde, IParametrosVigentes.diasAcumuladoUmbral, IParametrosVigentes.pctMaxAhorroSocio, IParametrosVigentes.pctMaxCreditoSocio, IParametrosVigentes.topeActivos, IParametrosVigentes.topeResuInclusivo, IParametrosVigentes.umbralResu, Institucion.reclasificar, ServicioReclasificarGrupoDeLaCaja.reclasificar, ValidadorLimites.verificarActivoFijo, ValidadorLimites.verificarCredito, ValidadorLimites.verificarDeposito, ValidadorLimites.verificarTopeActivos, ValidadorLimites.verificarTopeResu
- Tablas físicas: `pla_alerta_lavado`, `reg_grupo_caja`, `reg_institucion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D15/ProcesosProgramados.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-61)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D15/ServicioReclasificarGrupoDeLaCaja.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/AlertaLavado.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/RegulacionYLimites/GrupoCaja.cs` · **extiende** (la crea SCRUM-107)
- `src/SICAFIN.Dominio/RegulacionYLimites/Institucion.cs` · **extiende** (la crea SCRUM-34)
- `src/SICAFIN.Dominio/RegulacionYLimites/ValidadorLimites.cs` · **extiende** (la crea SCRUM-85)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/AlertaLavadoRepositorio.cs` (SQL con Dapper de `pla_alerta_lavado`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/GrupoCajaRepositorio.cs` (SQL con Dapper de `reg_grupo_caja`) · **extiende** (la crea SCRUM-107)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/InstitucionRepositorio.cs` (SQL con Dapper de `reg_institucion`) · **extiende** (la crea SCRUM-34)
- `src/SICAFIN.Servicio/Modulos/D15/ProcesosProgramadosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Servicio/Modulos/D15/ModuloProcesosProgramados.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-61)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/AlertaLavadoPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/GrupoCajaPruebas.cs` · **extiende** (la crea SCRUM-107)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/InstitucionPruebas.cs` · **extiende** (la crea SCRUM-34)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/ValidadorLimitesPruebas.cs` · **extiende** (la crea SCRUM-85)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesos.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesosViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-61)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D15/ServicioReclasificarGrupoDeLaCajaPruebas.cs` · **crea**

## Interfaz afectada

`PlanificadorProcesos`, en Equipo principal · SICAFIN.Servicio (planificador). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- SEPS-2025-0148: grupos por activos
- JPRF Art. 316: límite de activos evaluado contra el parámetro `TOPE_ACTIVOS` vigente en `reg_parametro_normativo` (`v_reg_parametro_vigente`), sin valor fijo en código

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-115/CA-n")]`.

- **CA-1.** Dado: Cierre del ejercicio. Cuando se completa el flujo principal, entonces: Grupo vigente actualizado; cambian los requisitos de los cargos (CU-D4.2).
- **CA-2.** Flujo 2a: Los activos pasan `TOPE_ACTIVOS` vigente leído de `reg_parametro_normativo` (`v_reg_parametro_vigente`, vía `SCRUM-85`): el sistema genera la alerta para el contador y el representante legal, que deciden cómo adecuar la caja.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-6.** Cambiar `TOPE_ACTIVOS` en `reg_parametro_normativo` vigente modifica el umbral que dispara la alerta del flujo 2a sin tocar el código fuente.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_pla_alerta_lavado__oficial_vigente`: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado
- `trg_reg_institucion__unica`: una instalacion corresponde a una sola caja
- Además, reglas genéricas: 9 de «Bitácora encadenada», 1 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.
- **N-09:** El sistema no retiene fondos ante una operación inusual. *En el código:* Obligatorio: ninguna unidad retiene fondos por decisión propia ni crea bloqueos de tipo RETENCION_PLA; la única excepción es SCRUM-144, que lo registra al aplicar una orden de inmovilización de la UAFE (Ley de Lavado Art. 17.3). Rechazar una operación por un tope (N-10) no es retener: no se registra nada y el socio conserva su dinero.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioReclasificarGrupoDeLaCaja` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ProcesosProgramadosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioReclasificarGrupoDeLaCaja`, y su registro en `ModuloProcesosProgramados.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PlanificadorProcesosViewModel` implementa `IPantalla` de U-01 con el permiso `d15.reclasificar_grupo_de_la_caja`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-106, SCRUM-61, SCRUM-46, SCRUM-107, SCRUM-34, SCRUM-85
