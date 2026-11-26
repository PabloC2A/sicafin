# SCRUM-144 · CU-D3.8 Aplicar orden judicial a una cuenta

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D3.8 Aplicar orden judicial a una cuenta · módulo D3 Socios |
| Actor | Representante legal (secundarios: Socio) |
| Sprint · puntos · prioridad | 11 · 5 · High |
| Permiso | `d3.aplicar_orden_judicial_a_una_cuenta` · Representante legal=E, Participantes externos (sin sesión)=Socio · Estación de gerencia y crédito |

## Objetivo

Como representante legal, quiero aplicar orden judicial a una cuenta.

**Resultado esperado:** Retención registrada (BloqueoAhorro JUDICIAL o RETENCION_PLA VIGENTE) o cuenta BLOQUEADA hasta el levantamiento.

**Precondición:** Orden del juez o de la UAFE recibida por escrito; cuenta ACTIVA o INACTIVA.

**Flujo principal (de la ficha):**

1. El representante legal registra la orden recibida: número, autoridad que la emite, fecha y hora de recepción, cuenta y qué ordena (retener un monto, inmovilizar la cuenta o levantar la medida).
2. El sistema aplica la medida sobre la cuenta.
3. El sistema guarda la medida con el número, la autoridad y la hora de recepción de la orden, y la confirma.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D3 Socios`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D3.8 Aplicar orden judicial a una cuenta` · fragmentos: alt, break, ref (SD-C1)
- Máquina de estados: ES-02 (ES-02 Cuenta de ahorro), ES-03 (ES-03 Bloqueo de ahorro)
- Clases: CuentaAhorro, BloqueoAhorro (páginas: Aplicación · Socios | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: CuentaAhorro.bloquear, CuentaAhorro.inmovilizar, CuentaAhorro.levantarInmovilizacion, CuentaAhorro.liberar, ServicioAplicarOrdenJudicialAUnaCuenta.aplicarOrden, ServicioAplicarOrdenJudicialAUnaCuenta.levantarOrden, ServicioAplicarOrdenJudicialAUnaCuenta.ratificarOrden, ServicioAplicarOrdenJudicialAUnaCuenta.trasladarFondos
- Tablas físicas: `aho_bloqueo_ahorro`, `aho_cuenta_ahorro`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D3/Socios.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-40)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D3/ServicioAplicarOrdenJudicialAUnaCuenta.cs` · **crea**
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro`) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Servicio/Modulos/D3/SociosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Servicio/Modulos/D3/ModuloSocios.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **extiende** (la crea SCRUM-46)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaSocios.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Escritorio/Pantallas/PantallaSociosViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-40)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D3/ServicioAplicarOrdenJudicialAUnaCuentaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaSocios`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Cumplimiento de órdenes judiciales sobre cuentas de ahorro
- La cuenta inmovilizada admite depósitos y no admite retiros
- La orden, su ratificación y su levantamiento quedan en la bitácora
- Ley de Lavado Art. 17.3: la UAFE puede ordenar inmovilizar fondos solo por el monto de las transacciones sospechosas; la caja la ejecuta en `PLAZO_EJECUCION_INMOVILIZACION_UAFE` (72 horas) y la medida dura `PLAZO_VIGENCIA_INMOVILIZACION_UAFE` (8 días plazo), dentro de los cuales el juez la ratifica, modifica o revoca
- Ley de Lavado Arts. 17.3 inc. 4 y 48.1: ratificada la medida e iniciada la instrucción fiscal, los fondos van a la cuenta única del BCE en `PLAZO_TRANSFERENCIA_FONDOS_RETENIDOS` (5 días término)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-144/CA-n")]`.

- **CA-1.** Dado: Orden del juez o de la UAFE recibida por escrito; cuenta ACTIVA o INACTIVA. Cuando se completa el flujo principal, entonces: Retención registrada (BloqueoAhorro JUDICIAL o RETENCION_PLA VIGENTE) o cuenta BLOQUEADA hasta el levantamiento.
- **CA-2.** Flujo 1a: El juez ordena levantar la medida: el sistema libera la retención o levanta la inmovilización con el número de la nueva orden y termina.
- **CA-3.** Flujo 2a: La retención ordenada supera el saldo disponible: el sistema registra la retención hasta el disponible y lo informa al representante legal.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-6.** Flujo 1b: Orden de la UAFE (Ley de Lavado Art. 17.3): el representante legal registra la orden con su número, la fecha y la hora de recepción y el monto; el sistema crea el bloqueo RETENCION_PLA solo por ese monto, con `orden_autoridad` UAFE, y muestra el vencimiento de `PLAZO_EJECUCION_INMOVILIZACION_UAFE` (72 horas) desde `orden_recibida_en`.
- **CA-7.** Flujo 1b: Pasado `PLAZO_VIGENCIA_INMOVILIZACION_UAFE` (8 días plazo) desde `orden_recibida_en` sin `ratificacion_numero`, el sistema avisa al representante legal que la medida venció; levantarla sigue siendo una acción humana con su respaldo (`levantamiento_numero`).
- **CA-8.** Flujo 1c: El juez ratifica o modifica la retención de la UAFE: el representante legal registra el número de esa orden en `ratificacion_numero` y, si la modifica, el nuevo monto; el sistema deja de avisar el vencimiento. La base rechaza un número de ratificación en un bloqueo que no es RETENCION_PLA.
- **CA-9.** Flujo 1d: Traslado a la cuenta única del BCE ordenado por un juez (Arts. 17.3 y 48.1): el sistema registra el egreso contabilizado (SD-C1) con el número de la orden, libera la retención con ese número en `levantamiento_numero` y avisa el vencimiento de `PLAZO_TRANSFERENCIA_FONDOS_RETENIDOS` (5 días término, calendario de la caja).
- **CA-10.** La base rechaza un bloqueo JUDICIAL o RETENCION_PLA sin número, autoridad u hora de recepción de la orden, y su liberación sin `levantamiento_numero`; también rechaza datos de orden en bloqueos de encaje o de garante.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `aho_bloqueo_ahorro` (reglas de fila): la orden (número, autoridad y recepción) es obligatoria en JUDICIAL y RETENCION_PLA y no se admite en los demás tipos; la ratificación solo existe en RETENCION_PLA; liberar un bloqueo JUDICIAL o RETENCION_PLA exige `levantamiento_numero`.
- Además, reglas genéricas: 6 de «Bitácora encadenada».

## Restricciones técnicas y normativas

- **N-09:** El sistema no retiene fondos ante una operación inusual. *En el código:* Obligatorio: ninguna unidad retiene fondos por decisión propia ni crea bloqueos de tipo RETENCION_PLA; la única excepción es SCRUM-144, que lo registra al aplicar una orden de inmovilización de la UAFE (Ley de Lavado Art. 17.3). Rechazar una operación por un tope (N-10) no es retener: no se registra nada y el socio conserva su dinero.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAplicarOrdenJudicialAUnaCuenta` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SociosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAplicarOrdenJudicialAUnaCuenta`, y su registro en `ModuloSocios.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaSociosViewModel` implementa `IPantalla` de U-01 con el permiso `d3.aplicar_orden_judicial_a_una_cuenta`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-40, SCRUM-46, SCRUM-83
