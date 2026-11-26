# SCRUM-123 · CU-D9.4 Registrar activo fijo

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D9.4 Registrar activo fijo · módulo D9 Tesorería institucional |
| Actor | Contador |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 3 · Medium |
| Permiso | `d9.registrar_activo_fijo` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero registrar activo fijo.

**Resultado esperado:** Activo registrado; se deprecia cada mes (CU-D15.4).

**Precondición:** Compra aprobada.

**Flujo principal (de la ficha):**

1. El contador registra el activo: descripción, costo, vida útil y método de depreciación.
2. El sistema verifica que los activos fijos no pasen del límite `PCT_ACT_FIJO` leído de `reg_parametro_normativo` vigente sobre los activos.
3. El sistema registra el activo.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D9 Tesorería institucional`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D9.4 Registrar activo fijo` · comunes: SD-C3 · fragmentos: break
- Clases: ActivoFijo, AlertaLavado, ValidadorLimites (páginas: Aplicación · Tesorería institucional | Caja y tesorería | Prevención de lavado de activos | Regulación y límites)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IParametrosVigentes.diasAcumuladoUmbral, IParametrosVigentes.pctMaxAhorroSocio, IParametrosVigentes.pctMaxCreditoSocio, IParametrosVigentes.topeActivos, IParametrosVigentes.topeResuInclusivo, IParametrosVigentes.umbralResu, ServicioRegistrarActivoFijo.registrarActivoFijo, ValidadorLimites.verificarActivoFijo, ValidadorLimites.verificarCredito, ValidadorLimites.verificarDeposito, ValidadorLimites.verificarTopeActivos, ValidadorLimites.verificarTopeResu
- Tablas físicas: `con_plan_cuenta`, `con_saldo_contable`, `pla_alerta_lavado`, `tes_activo_fijo`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D9/TesoreriaInstitucional.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-98)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D9/ServicioRegistrarActivoFijo.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/ActivoFijo.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/AlertaLavado.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/RegulacionYLimites/ValidadorLimites.cs` · **extiende** (la crea SCRUM-85)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/ActivoFijoRepositorio.cs` (SQL con Dapper de `tes_activo_fijo`, incluidas cuentas NIC 16 `cuenta_activo_id`, `cuenta_gasto_dep_id`, `cuenta_dep_acum_id`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/AlertaLavadoRepositorio.cs` (SQL con Dapper de `pla_alerta_lavado`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Servicio/Modulos/D9/TesoreriaInstitucionalGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-98)
- `src/SICAFIN.Servicio/Modulos/D9/ModuloTesoreriaInstitucional.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-98)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/ActivoFijoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/AlertaLavadoPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/ValidadorLimitesPruebas.cs` · **extiende** (la crea SCRUM-85)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaTesoreria.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-98)
- `src/SICAFIN.Escritorio/Pantallas/PantallaTesoreriaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-98)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D9/ServicioRegistrarActivoFijoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaTesoreria`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Límite de activos fijos sobre el activo total del último balance aprobado (JPRF Art. 316 num. 5), leído desde `PCT_ACT_FIJO` vigente en `reg_parametro_normativo` (`v_reg_parametro_vigente`), sin porcentaje fijo en el código

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-123/CA-n")]`.

- **CA-1.** Dado: Compra aprobada. Cuando se completa el flujo principal, entonces: Activo registrado con sus cuentas NIC 16 válidas (`cuenta_activo_id`, `cuenta_gasto_dep_id`, `cuenta_dep_acum_id` en `con_plan_cuenta`) y consulta del activo total por `ConsultaSql` (`con_saldo_contable`); se deprecia cada mes (CU-D15.4).
- **CA-2.** Flujo 2a: Supera el límite `PCT_ACT_FIJO` vigente leído de `reg_parametro_normativo` (`v_reg_parametro_vigente`, vía `SCRUM-85`): el sistema rechaza y termina.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-6.** Cambiar `PCT_ACT_FIJO` en `reg_parametro_normativo` vigente modifica el límite aceptado al registrar un activo fijo sin tocar el código fuente.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_pla_alerta_lavado__oficial_vigente`: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado
- Además, reglas genéricas: 6 de «Bitácora encadenada».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **N-09:** El sistema no retiene fondos ante una operación inusual. *En el código:* Obligatorio: ninguna unidad retiene fondos por decisión propia ni crea bloqueos de tipo RETENCION_PLA; la única excepción es SCRUM-144, que lo registra al aplicar una orden de inmovilización de la UAFE (Ley de Lavado Art. 17.3). Rechazar una operación por un tope (N-10) no es retener: no se registra nada y el socio conserva su dinero.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRegistrarActivoFijo` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `TesoreriaInstitucionalGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRegistrarActivoFijo`, y su registro en `ModuloTesoreriaInstitucional.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaTesoreriaViewModel` implementa `IPantalla` de U-01 con el permiso `d9.registrar_activo_fijo`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-106, SCRUM-98, SCRUM-46, SCRUM-85
