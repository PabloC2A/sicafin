# SCRUM-102 · CU-D6.3 Reestructurar o refinanciar

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D6.3 Reestructurar o refinanciar · módulo D6 Cartera y cobranza |
| Actor | Oficial de crédito (secundarios: Comité de crédito) |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 5 · Medium |
| Permiso | `d6.reestructurar_o_refinanciar` · Oficial de crédito=E, Participantes externos (sin sesión)=Comité de crédito · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero reestructurar o refinanciar.

**Resultado esperado:** Operación nueva vigente; las anteriores canceladas con forma L.

**Precondición:** Créditos con dificultad de pago y resolución del comité.

**Flujo principal (de la ficha):**

1. El oficial elige las operaciones que se unen y registra la resolución del comité.
2. El sistema verifica que todas las operaciones sean del mismo socio.
3. El sistema crea la operación nueva con sus operaciones de origen y cancela las anteriores con forma L.
4. El sistema muestra la tabla nueva.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D6 Cartera y cobranza`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D6.3 Reestructurar o refinanciar` · fragmentos: break
- Máquina de estados: ES-05 (ES-05 Crédito)
- Clases: Credito (páginas: Aplicación · Cartera y cobranza | Crédito y cobranza)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ServicioReestructurarORefinanciar.reestructurar
- Tablas físicas: `cre_credito`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D6/CarteraYCobranza.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-94)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D6/ServicioReestructurarORefinanciar.cs` · **crea**
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito`) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Servicio/Modulos/D6/CarteraYCobranzaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-94)
- `src/SICAFIN.Servicio/Modulos/D6/ModuloCarteraYCobranza.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-94)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCartera.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-94)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCarteraViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-94)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D6/ServicioReestructurarORefinanciarPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCartera`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Manual de cartera: origen y forma de cancelación
- Una sola vez por operación, sin novar ni capitalizar intereses vencidos ni de mora (Libro I Arts. 47 a 55, por integración; COMYF Art. 130); la aprueba el órgano que designe el manual de crédito

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-102/CA-n")]`.

- **CA-1.** Dado: Créditos con dificultad de pago y resolución del comité. Cuando se completa el flujo principal, entonces: Operación nueva vigente; las anteriores canceladas con forma L.
- **CA-2.** Flujo 2a: Hay operaciones de otro socio: el sistema rechaza y termina.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada».

## Restricciones técnicas y normativas

- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioReestructurarORefinanciar` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `CarteraYCobranzaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioReestructurarORefinanciar`, y su registro en `ModuloCarteraYCobranza.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCarteraViewModel` implementa `IPantalla` de U-01 con el permiso `d6.reestructurar_o_refinanciar`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-67, SCRUM-94, SCRUM-51
