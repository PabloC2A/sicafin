# SCRUM-71 · CU-D6.5 Registrar garantía

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D6.5 Registrar garantía · módulo D6 Cartera y cobranza |
| Actor | Oficial de crédito (secundarios: Socio) |
| Sprint · puntos · prioridad | 11 · 3 · Medium |
| Permiso | `d6.registrar_garantia` · Oficial de crédito=E, Participantes externos (sin sesión)=Socio · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero registrar garantía.

**Resultado esperado:** Garantía o garante registrados; ahorro del garante bloqueado.

**Precondición:** Crédito concedido (CU-D5.5).

**Flujo principal (de la ficha):**

1. El oficial registra la garantía real con su avalúo o el garante con su porcentaje de bloqueo.
2. El sistema registra la garantía y su cobertura, o el garante.
3. Para un garante, el sistema bloquea en su cuenta el porcentaje pactado.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D6 Cartera y cobranza`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D6.5 Registrar garantía` · fragmentos: alt, break, opt
- Máquina de estados: ES-03 (ES-03 Bloqueo de ahorro)
- Actividad: AC-02 (AC-02 Conceder un crédito)
- Clases: Credito, CuentaAhorro, GarantiaReal (páginas: Aplicación · Cartera y cobranza | Crédito y cobranza | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Credito.agregarGarante, Credito.agregarGarantia, CuentaAhorro.bloquear, GarantiaReal.revaluar, ServicioRegistrarGarantia.registrarGarantia, ServicioRegistrarGarantia.revaluar
- Tablas físicas: `aho_bloqueo_ahorro`, `aho_cuenta_ahorro`, `cre_credito`, `cre_garantia_real`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D6/CarteraYCobranza.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-94)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D6/ServicioRegistrarGarantia.cs` · **crea**
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Dominio/CreditoYCobranza/GarantiaReal.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito`) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro` e incluye `aho_bloqueo_ahorro` como parte del agregado) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/GarantiaRealRepositorio.cs` (SQL con Dapper de `cre_garantia_real`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D6/CarteraYCobranzaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-94)
- `src/SICAFIN.Servicio/Modulos/D6/ModuloCarteraYCobranza.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-94)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **extiende** (la crea SCRUM-46)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/GarantiaRealPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCartera.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-94)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCarteraViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-94)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D6/ServicioRegistrarGarantiaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCartera`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Bloqueo del ahorro del garante

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-71/CA-n")]`.

- **CA-1.** Dado: Crédito concedido (CU-D5.5). Cuando se completa el flujo principal, entonces: Garantía o garante registrados; ahorro del garante bloqueado.
- **CA-2.** Flujo 1a: La garantía real cambia de valor: el oficial registra el nuevo avalúo y termina.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 12 de «Bitácora encadenada».

## Restricciones técnicas y normativas

- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **N-09:** El sistema no retiene fondos ante una operación inusual. *En el código:* Obligatorio: ninguna unidad retiene fondos por decisión propia ni crea bloqueos de tipo RETENCION_PLA; la única excepción es SCRUM-144, que lo registra al aplicar una orden de inmovilización de la UAFE (Ley de Lavado Art. 17.3). Rechazar una operación por un tope (N-10) no es retener: no se registra nada y el socio conserva su dinero.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRegistrarGarantia` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `CarteraYCobranzaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRegistrarGarantia`, y su registro en `ModuloCarteraYCobranza.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCarteraViewModel` implementa `IPantalla` de U-01 con el permiso `d6.registrar_garantia`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-72, SCRUM-94, SCRUM-51, SCRUM-46
