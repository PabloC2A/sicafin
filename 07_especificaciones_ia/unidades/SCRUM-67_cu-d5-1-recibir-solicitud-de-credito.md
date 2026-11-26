# SCRUM-67 · CU-D5.1 Recibir solicitud de crédito

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D5.1 Recibir solicitud de crédito · módulo D5 Originación de crédito |
| Actor | Oficial de crédito (secundarios: Socio) |
| Sprint · puntos · prioridad | 8 · 3 · High |
| Permiso | `d5.recibir_solicitud_de_credito` · Oficial de crédito=E, Participantes externos (sin sesión)=Socio · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero recibir solicitud de crédito.

**Resultado esperado:** Solicitud INGRESADA con su expediente.

**Precondición:** Socio ACTIVO.

**Flujo principal (de la ficha):**

1. El oficial registra el pedido del socio: producto, monto, plazo y destino.
2. El sistema verifica que el producto admita al socio, el monto y el plazo.
3. El sistema verifica el límite `PCT_CRED_SOCIO` leído de `reg_parametro_normativo` vigente sobre los activos por deudor: el saldo vigente de sus créditos más el monto solicitado, contra el activo del último balance.
4. El sistema crea la solicitud con su expediente.
5. El sistema muestra los documentos que el socio debe entregar.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D5 Originación de crédito`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D5.1 Recibir solicitud de crédito` · comunes: SD-C3 · fragmentos: break
- Máquina de estados: ES-04 (ES-04 Solicitud de crédito)
- Actividad: AC-02 (AC-02 Conceder un crédito)
- Clases: AlertaLavado, ExpedienteCredito, ProductoCredito, SolicitudCredito, ValidadorLimites (páginas: Aplicación · Originación de crédito | Originación de crédito | Prevención de lavado de activos | Regulación y límites)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IParametrosVigentes.diasAcumuladoUmbral, IParametrosVigentes.pctMaxAhorroSocio, IParametrosVigentes.pctMaxCreditoSocio, IParametrosVigentes.topeActivos, IParametrosVigentes.topeResuInclusivo, IParametrosVigentes.umbralResu, ProductoCredito.admite, ServicioRecibirSolicitudDeCredito.presentarSolicitud, ValidadorLimites.verificarActivoFijo, ValidadorLimites.verificarCredito, ValidadorLimites.verificarDeposito, ValidadorLimites.verificarTopeActivos, ValidadorLimites.verificarTopeResu
- Tablas físicas: `cre_expediente_credito`, `cre_producto_credito`, `cre_solicitud_credito`, `pla_alerta_lavado`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D5/OriginacionDeCredito.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-68)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D5/ServicioRecibirSolicitudDeCredito.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/AlertaLavado.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/OriginacionDeCredito/ExpedienteCredito.cs` · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Dominio/OriginacionDeCredito/ProductoCredito.cs` · **extiende** (la crea SCRUM-64)
- `src/SICAFIN.Dominio/OriginacionDeCredito/SolicitudCredito.cs` · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Dominio/RegulacionYLimites/ValidadorLimites.cs` · **extiende** (la crea SCRUM-85)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/AlertaLavadoRepositorio.cs` (SQL con Dapper de `pla_alerta_lavado`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/ExpedienteCreditoRepositorio.cs` (SQL con Dapper de `cre_expediente_credito`) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/ProductoCreditoRepositorio.cs` (SQL con Dapper de `cre_producto_credito`) · **extiende** (la crea SCRUM-64)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/SolicitudCreditoRepositorio.cs` (SQL con Dapper de `cre_solicitud_credito`) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Servicio/Modulos/D5/OriginacionDeCreditoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Servicio/Modulos/D5/ModuloOriginacionDeCredito.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-68)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/AlertaLavadoPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/ExpedienteCreditoPruebas.cs` · **extiende** (la crea SCRUM-68)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/ProductoCreditoPruebas.cs` · **extiende** (la crea SCRUM-64)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/SolicitudCreditoPruebas.cs` · **extiende** (la crea SCRUM-68)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/ValidadorLimitesPruebas.cs` · **extiende** (la crea SCRUM-85)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCredito.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCreditoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-68)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D5/ServicioRecibirSolicitudDeCreditoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCredito`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- JPRF Art. 316 num. 2: concentración de crédito por deudor sobre el saldo vigente de sus créditos más el nuevo monto, leída de `PCT_CRED_SOCIO` vigente en `reg_parametro_normativo` (`v_reg_parametro_vigente`), sin valor fijo en código
- Condiciones del producto aprobado

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-67/CA-n")]`.

- **CA-1.** Dado: Socio ACTIVO. Cuando se completa el flujo principal, entonces: Solicitud INGRESADA con su expediente.
- **CA-2.** Flujo 2a: El producto no admite el pedido: el sistema explica el motivo y termina.
- **CA-3.** Flujo 3a: El saldo vigente más el monto solicitado supera `PCT_CRED_SOCIO` vigente leído de `reg_parametro_normativo` (`v_reg_parametro_vigente`, vía `SCRUM-85`): el sistema no crea la solicitud y termina.
- **CA-4.** La antigüedad mínima del socio y el número máximo de créditos simultáneos son parámetros del producto (el máster, en HU011, propone 3 meses y 2 créditos); la solicitud que los incumple se rechaza con el motivo.
- **CA-5.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-6.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-7.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-8.** Cambiar `PCT_CRED_SOCIO` en `reg_parametro_normativo` vigente modifica el monto máximo de crédito aceptado por deudor sin tocar el código fuente.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_pla_alerta_lavado__oficial_vigente`: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado
- Además, reglas genéricas: 12 de «Bitácora encadenada», 1 de «Inmutable», 2 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **N-09:** El sistema no retiene fondos ante una operación inusual. *En el código:* Obligatorio: ninguna unidad retiene fondos por decisión propia ni crea bloqueos de tipo RETENCION_PLA; la única excepción es SCRUM-144, que lo registra al aplicar una orden de inmovilización de la UAFE (Ley de Lavado Art. 17.3). Rechazar una operación por un tope (N-10) no es retener: no se registra nada y el socio conserva su dinero.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRecibirSolicitudDeCredito` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `OriginacionDeCreditoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRecibirSolicitudDeCredito`, y su registro en `ModuloOriginacionDeCredito.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCreditoViewModel` implementa `IPantalla` de U-01 con el permiso `d5.recibir_solicitud_de_credito`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-106, SCRUM-68, SCRUM-46, SCRUM-64, SCRUM-85
