# SCRUM-101 · CU-D7.4 Castigar crédito

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D7.4 Castigar crédito · módulo D7 Riesgo y provisiones |
| Actor | Contador (secundarios: Órgano directivo) |
| Sprint · puntos · prioridad | 12 · 3 · Medium |
| Permiso | `d7.castigar_credito` · Contador=E, Participantes externos (sin sesión)=Órgano directivo · Estación de contabilidad |

## Objetivo

Como contador, quiero castigar crédito.

**Resultado esperado:** Crédito CASTIGADO en cuentas de orden.

**Precondición:** Crédito en E con provisión del 100 %.

**Flujo principal (de la ficha):**

1. El contador elige el crédito provisionado al 100 % y registra la resolución del directivo.
2. El sistema verifica que el crédito esté en categoría E con provisión total.
3. El sistema registra el castigo que resolvió el directivo y la transacción del castigo.
4. El sistema contabiliza el castigo en la misma unidad de trabajo.
5. El sistema confirma el castigo.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D7 Riesgo y provisiones`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D7.4 Castigar crédito` · comunes: SD-C1 · fragmentos: break
- Máquina de estados: ES-05 (ES-05 Crédito)
- Clases: AsientoContable, Credito, GeneradorAsientos, MatrizContable, Transaccion (páginas: Aplicación · Riesgo y provisiones | Caja y tesorería | Contabilidad y nómina | Crédito y cobranza)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.acreditar, AsientoContable.aprobar, AsientoContable.cuadra, AsientoContable.debitar, Credito.castigar, GeneradorAsientos.contabilizar, MatrizContable.aplica, ServicioCastigarCredito.castigar, Transaccion.contabilizar
- Tablas físicas: `con_asiento_contable`, `con_asiento_detalle`, `con_matriz_contable`, `cre_castigo_credito`, `cre_credito`, `tes_transaccion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D7/RiesgoYProvisiones.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-97)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D7/ServicioCastigarCredito.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable` e incluye `con_asiento_detalle`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito` e incluye registro `cre_castigo_credito` como parte del agregado) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D7/RiesgoYProvisionesGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-97)
- `src/SICAFIN.Servicio/Modulos/D7/ModuloRiesgoYProvisiones.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-97)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/MatrizContablePruebas.cs` · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaRiesgo.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-97)
- `src/SICAFIN.Escritorio/Pantallas/PantallaRiesgoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-97)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D7/ServicioCastigarCreditoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaRiesgo`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- COMYF Art. 207 y CUC-2023 SEPS (`PEN-28`): castigo obligatorio al superar **1.080 días** (tres años comerciales) o por incobrabilidad con provisión previa del 100 %, ajustando intereses por cobrar de cartera vencida (`1603*`) y registrando el control fuera de balance en cuentas de orden / en suspenso (`7109*` / grupo `71*`).
- Lo autoriza el órgano designado en el manual de crédito; el sistema prepara el expediente

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-101/CA-n")]`.

- **CA-1.** Dado: Crédito en categoría `E` con provisión previa del 100 % y antigüedad `>= 1.080 días` (`MAS_DE_1080_DIAS`). Cuando se completa el flujo principal, entonces: Registro en `cre_castigo_credito`, Crédito `CASTIGADO`, regularización de intereses `1603*` y registro contable en cuentas de orden (`7109*`).
- **CA-2.** Flujo 2a: No está en E o la provisión no cubre el saldo: el sistema rechaza y termina.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Desde el monto de doble firma del tipo de transacción, la operación espera la aprobación del supervisor y no se graba sin ella (registro R-03).
- **CA-5.** La transacción y su asiento aprobado se graban en la misma unidad de trabajo; si algo falla, no queda ninguno de los dos (`v_tes_no_contabilizadas` vacía).
- **CA-6.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-7.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- Además, reglas genéricas: 12 de «Bitácora encadenada», 2 de «Inmutable», 3 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCastigarCredito` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `RiesgoYProvisionesGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCastigarCredito`, y su registro en `ModuloRiesgoYProvisiones.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaRiesgoViewModel` implementa `IPantalla` de U-01 con el permiso `d7.castigar_credito`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-97, SCRUM-46, SCRUM-51, SCRUM-83, SCRUM-37, SCRUM-50
