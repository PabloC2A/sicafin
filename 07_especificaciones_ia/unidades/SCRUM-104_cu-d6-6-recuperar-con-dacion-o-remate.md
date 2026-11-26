# SCRUM-104 · CU-D6.6 Recuperar con dación o remate

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D6.6 Recuperar con dación o remate · módulo D6 Cartera y cobranza |
| Actor | Oficial de crédito (secundarios: Órgano directivo) |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 2 · Low |
| Permiso | `d6.recuperar_con_dacion_o_remate` · Oficial de crédito=E, Participantes externos (sin sesión)=Órgano directivo · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero recuperar con dación o remate.

**Resultado esperado:** Deuda cancelada por la dación o el remate.

**Precondición:** Crédito en mora con resolución del directivo o sentencia.

**Flujo principal (de la ficha):**

1. El oficial registra la forma de recuperación: dación en pago aceptada por el directivo o remate judicial de la garantía.
2. El sistema registra la recuperación.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D6 Cartera y cobranza`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D6.6 Recuperar con dación o remate` · fragmentos: alt, break
- Máquina de estados: ES-05 (ES-05 Crédito)
- Clases: Credito, DacionPago, GarantiaReal (páginas: Aplicación · Cartera y cobranza | Crédito y cobranza)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Credito.recibirDacion, DacionPago.enajenar, GarantiaReal.rematar, ServicioRecuperarConDacionORemate.enajenar, ServicioRecuperarConDacionORemate.recuperar
- Tablas físicas: `cre_credito`, `cre_dacion_pago`, `cre_garantia_real`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D6/CarteraYCobranza.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-94)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D6/ServicioRecuperarConDacionORemate.cs` · **crea**
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Dominio/CreditoYCobranza/DacionPago.cs` · **crea**
- `src/SICAFIN.Dominio/CreditoYCobranza/GarantiaReal.cs` · **extiende** (la crea SCRUM-71)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito`) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/DacionPagoRepositorio.cs` (SQL con Dapper de `cre_dacion_pago`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/GarantiaRealRepositorio.cs` (SQL con Dapper de `cre_garantia_real`) · **extiende** (la crea SCRUM-71)
- `src/SICAFIN.Servicio/Modulos/D6/CarteraYCobranzaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-94)
- `src/SICAFIN.Servicio/Modulos/D6/ModuloCarteraYCobranza.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-94)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/DacionPagoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/GarantiaRealPruebas.cs` · **extiende** (la crea SCRUM-71)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCartera.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-94)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCarteraViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-94)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D6/ServicioRecuperarConDacionORematePruebas.cs` · **crea**

## Interfaz afectada

`PantallaCartera`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Bien adjudicado: venta dentro de un año

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-104/CA-n")]`.

- **CA-1.** Dado: Crédito en mora con resolución del directivo o sentencia. Cuando se completa el flujo principal, entonces: Deuda cancelada por la dación o el remate.
- **CA-2.** Flujo 1a: Se vende el bien recibido en dación: el oficial registra la enajenación, que debe ocurrir dentro del año, y termina.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 9 de «Bitácora encadenada», 1 de «Inmutable», 1 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRecuperarConDacionORemate` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `CarteraYCobranzaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRecuperarConDacionORemate`, y su registro en `ModuloCarteraYCobranza.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCarteraViewModel` implementa `IPantalla` de U-01 con el permiso `d6.recuperar_con_dacion_o_remate`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-94, SCRUM-51, SCRUM-71
