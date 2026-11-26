# SCRUM-50 · CU-D2.1 Aprobar operación con doble firma

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D2.1 Aprobar operación con doble firma · módulo D2 Supervisión de caja |
| Actor | Supervisor |
| Sprint · puntos · prioridad | 4 · 3 · High |
| Permiso | `d2.aprobar_operacion_con_doble_firma` · Supervisor=E · Estación de caja |

## Objetivo

Como supervisor, quiero aprobar operación con doble firma.

**Resultado esperado:** Solicitud resuelta por un usuario distinto del solicitante. La operación propietaria comprueba y consume la aprobación al ejecutar.

**Precondición:** Un cajero pidió aprobación para una operación sobre el monto de doble firma.

**Flujo principal (de la ficha):**

1. El supervisor abre la solicitud pendiente.
2. El sistema muestra la operación, el monto y quién la pide.
3. El supervisor aprueba con su usuario.
4. El sistema verifica que el supervisor no sea quien la pidió y registra la aprobación.
5. El sistema confirma la resolución. El cajero inicia la ejecución en otro comando. Si confirma, la transacción nace con el aprobador y el vínculo único a la solicitud.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D2 Supervisión de caja`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D2.1 Aprobar operación con doble firma` · fragmentos: alt
- Máquina de estados: ES-16 (ES-16 Solicitud de aprobación), ES-17 (ES-17 Transacción)
- Actividad: AC-01 (AC-01 Abrir y cerrar caja)
- Clases: SolicitudAprobacion, Transaccion (páginas: Aplicación · Supervisión de caja | Caja y tesorería | Seguridad, auditoría y datos personales)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ServicioAprobarOperacionConDobleFirma.aprobar, ServicioAprobarOperacionConDobleFirma.consultarSolicitud, ServicioAprobarOperacionConDobleFirma.rechazar, SolicitudAprobacion.aprobar, SolicitudAprobacion.rechazar
- Tablas físicas: `aud_solicitud_aprobacion`, `tes_transaccion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D2/SupervisionDeCaja.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D2/ServicioAprobarOperacionConDobleFirma.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/SolicitudAprobacion.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/SolicitudAprobacionRepositorio.cs` (SQL con Dapper de `aud_solicitud_aprobacion`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D2/SupervisionDeCajaGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D2/ModuloSupervisionDeCaja.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/SolicitudAprobacionPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaSupervision.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaSupervisionViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D2/ServicioAprobarOperacionConDobleFirmaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaSupervision`, en Estación de caja. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- El aprobador es distinto del solicitante
- La doble firma y su monto se configuran por tipo de transacción

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-50/CA-n")]`.

- **CA-1.** Un supervisor distinto del solicitante resuelve la solicitud pendiente con su intención registrada. La resolución confirma sin crear ni editar la transacción financiera.
- **CA-2.** Flujo 3a: El supervisor no autoriza: registra el motivo, la solicitud queda rechazada y el cajero informa al socio.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** La solicitud pendiente libera la unidad de trabajo. La ejecución financiera es otro comando y vuelve a validar el contexto.
- **CA-5.** La transacción nace con asiento aprobado y referencia única e inmutable a la solicitud aprobada. La resolución no se edita al consumirla.
- **CA-6.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-7.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_aud_solicitud_aprobacion__resolver`: solo se resuelve una solicitud pendiente, con aprobador y fecha
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- Además, reglas genéricas: 6 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAprobarOperacionConDobleFirma` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SupervisionDeCajaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAprobarOperacionConDobleFirma`, y su registro en `ModuloSupervisionDeCaja.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaSupervisionViewModel` implementa `IPantalla` de U-01 con el permiso `d2.aprobar_operacion_con_doble_firma`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-83
