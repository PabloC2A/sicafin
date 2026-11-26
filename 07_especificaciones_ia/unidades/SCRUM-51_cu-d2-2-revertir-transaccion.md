# SCRUM-51 · CU-D2.2 Revertir transacción

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D2.2 Revertir transacción · módulo D2 Supervisión de caja |
| Actor | Supervisor |
| Sprint · puntos · prioridad | 6 · 5 · High |
| Permiso | `d2.revertir_transaccion` · Supervisor=E · Estación de caja |

## Objetivo

Como supervisor, quiero revertir transacción.

**Resultado esperado:** La original queda REVERTIDA; el reverso, sus movimientos y su asiento se registran juntos.

**Precondición:** La transacción existe y no fue revertida.

**Flujo principal (de la ficha):**

1. El supervisor busca la transacción e indica el motivo.
2. El sistema verifica que la transacción esté vigente y que su asiento esté aprobado.
3. El sistema crea el reverso de igual tipo y valor.
4. El sistema compensa los efectos de la transacción original según su tipo: los movimientos de ahorro, la imputación del pago de un crédito o el cobro de un cargo.
5. El sistema invierte el asiento en el período abierto.
6. El sistema confirma el reverso con su asiento.
7. El sistema emite el comprobante del reverso.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D2 Supervisión de caja`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D2.2 Revertir transacción` · comunes: SD-C5 · fragmentos: break
- Máquina de estados: ES-05 (ES-05 Crédito), ES-07 (ES-07 Asiento contable), ES-17 (ES-17 Transacción), ES-20 (ES-20 Cargo al socio), ES-21 (ES-21 Cuota de crédito)
- Clases: AsientoContable, CargoSocio, Credito, CuentaAhorro, Transaccion (páginas: Aplicación · Supervisión de caja | Caja y tesorería | Contabilidad y nómina | Crédito y cobranza | Personas, socios y órganos | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.revertir, CargoSocio.revertirCobro, Credito.revertirPago, CuentaAhorro.revertirMovimiento, ServicioRevertirTransaccion.revertir, Transaccion.contabilizar, Transaccion.revertir
- Tablas físicas: `aho_cuenta_ahorro`, `aho_movimiento_ahorro`, `con_asiento_contable`, `cre_credito`, `per_cargo_socio`, `tes_transaccion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D2/SupervisionDeCaja.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-50)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D2/ServicioRevertirTransaccion.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/CargoSocio.cs` · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **crea**
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/CargoSocioRepositorio.cs` (SQL con Dapper de `per_cargo_socio`) · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro`) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D2/SupervisionDeCajaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-50)
- `src/SICAFIN.Servicio/Modulos/D2/ModuloSupervisionDeCaja.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-50)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/CargoSocioPruebas.cs` · **extiende** (la crea SCRUM-43)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **extiende** (la crea SCRUM-46)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaSupervision.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-50)
- `src/SICAFIN.Escritorio/Pantallas/PantallaSupervisionViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-50)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D2/ServicioRevertirTransaccionPruebas.cs` · **crea**

## Interfaz afectada

`PantallaSupervision`, en Estación de caja. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Nada se anula ni se borra
- El reverso va en el período abierto
- Si el reverso devuelve o recibe efectivo, se registra en una caja con turno abierto; el reverso sin efectivo no exige turno
- Se revierten los depósitos, los retiros, las transferencias, los cobros de cuota y los cobros de cargo; el desembolso se corrige con su anulación (CU-D2.4)
- El reverso de un pago devuelve las cuotas al estado anterior; si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-51/CA-n")]`.

- **CA-1.** Dado: La transacción existe y no fue revertida. Cuando se completa el flujo principal, entonces: La original queda REVERTIDA; el reverso, sus movimientos y su asiento se registran juntos.
- **CA-2.** Flujo 2a: La transacción ya fue revertida o su asiento no está aprobado: el sistema rechaza y termina.
- **CA-3.** Flujo 2b: La transacción es un desembolso u otra operación que no admite reverso: el sistema indica que se corrige con su anulación y termina.
- **CA-4.** Flujo 6a: El reverso no invierte todas las líneas del asiento original: no se graba nada y termina.
- **CA-5.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-6.** Cuando la operación recibe o entrega efectivo, sin turno ABIERTO del cajero no se registra; sin efectivo no se exige turno (registro R-01; la base no lo comprueba).
- **CA-7.** Desde el monto de doble firma del tipo de transacción, la operación espera la aprobación del supervisor y no se graba sin ella (registro R-03).
- **CA-8.** Aprobar asiento espejo, insertar reverso, registrar compensaciones y solo entonces marcar la original REVERTIDA. Confirmar todo en una unidad. Si se exige doble firma, la aprobación ya debe estar resuelta y su consumo se registra con el reverso.
- **CA-9.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-10.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_aho_movimiento_ahorro__cuenta_cancelada`: una cuenta cancelada no recibe movimientos
- `trg_aho_movimiento_ahorro__reverso`: el reverso compensa un movimiento original de la misma cuenta, componente y valor, con naturaleza contraria y dentro del reverso de su transaccion
- `trg_aho_movimiento_ahorro__saldo_resultante`: el saldo resultante es el saldo anterior del componente mas o menos el valor; un retiro no puede dejarlo negativo
- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_con_asiento_contable__reverso_de_aprobado`: solo se revierte un asiento aprobado
- `trg_con_asiento_contable__reverso_espejo`: el reverso debe tener las mismas cuentas y valores del original en sentido contrario
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__reverso`: el reverso debe ser de una transaccion vigente, del mismo tipo y valor, y su asiento debe invertir el original
- `trg_tes_transaccion__revertida`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- Además, reglas genéricas: 18 de «Bitácora encadenada», 4 de «Inmutable», 4 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-01:** Turno abierto del cajero solo en las operaciones que reciben o entregan efectivo. *En el código:* Obligatorio en el servicio, solo para las operaciones o las ramas con efectivo. La base no lo comprueba: la prueba de aceptación va en la especificación.
- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRevertirTransaccion` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SupervisionDeCajaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRevertirTransaccion`, y su registro en `ModuloSupervisionDeCaja.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaSupervisionViewModel` implementa `IPantalla` de U-01 con el permiso `d2.revertir_transaccion`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-50, SCRUM-46, SCRUM-43
