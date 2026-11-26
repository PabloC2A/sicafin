# SCRUM-55 · CU-D8.3 Cuadrar auxiliares con la contabilidad

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D8.3 Cuadrar auxiliares con la contabilidad · módulo D8 Contabilidad y cierre |
| Actor | Contador |
| Sprint · puntos · prioridad | 7 · 3 · High |
| Permiso | `d8.cuadrar_auxiliares_con_la_contabilidad` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero cuadrar auxiliares con la contabilidad.

**Resultado esperado:** Auxiliares cuadrados con el mayor, o diferencias identificadas.

**Precondición:** Corte de fin de mes.

**Flujo principal (de la ficha):**

1. El contador elige el corte.
2. El sistema verifica que toda transacción tenga su asiento aprobado.
3. El sistema compara los saldos de ahorro y de cartera con el mayor del mismo corte.
4. El sistema muestra las diferencias por cuenta.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D8 Contabilidad y cierre`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D8.3 Cuadrar auxiliares con la contabilidad` · fragmentos: break
- Actividad: AC-03 (AC-03 Cerrar el mes)
- Escenarios de arquitectura: SC-6
- Clases: GeneradorAsientos (páginas: Aplicación · Contabilidad y cierre | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: GeneradorAsientos.verificarIntegridad, IConsultasContables.saldosAlCorte, ServicioCuadrarAuxiliaresConLaContabilidad.cuadrarAuxiliares
- Tablas físicas: `aho_cuenta_ahorro`, `aho_movimiento_ahorro`, `aho_saldo_componente`, `con_asiento_contable`, `con_asiento_detalle`, `con_plan_cuenta`, `con_saldo_contable`, `cre_credito`, `cre_pago_credito`, `tes_activo_fijo`, `tes_depreciacion`, `tes_financiamiento`, `tes_inversion`, `tes_transaccion`, `tes_turno_caja` (lectura y conciliación de solo lectura vía `IConsultasContables` / `ConsultaSql` y vistas `v_tes_no_contabilizadas`, `v_aho_conciliacion_saldos`, `v_con_saldo_cuenta_corte`)

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D8/ContabilidadYCierre.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-37)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D8/ServicioCuadrarAuxiliaresConLaContabilidad.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/ConsultasContables.cs` (implementación de IConsultasContables, si aún no existe) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Servicio/Modulos/D8/ContabilidadYCierreGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Servicio/Modulos/D8/ModuloContabilidadYCierre.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidad.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidadViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D8/ServicioCuadrarAuxiliaresConLaContabilidadPruebas.cs` · **crea**

## Interfaz afectada

`PantallaContabilidad`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Control de detección de la contabilización atómica

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-55/CA-n")]`.

- **CA-1.** Dado: Corte de fin de mes. Cuando se completa el flujo principal, entonces: Todos los auxiliares (ahorros en `v_aho_conciliacion_saldos`, cartera/créditos, caja/turnos, inversiones, activos fijos/depreciación y financiamientos) quedan conciliados contra sus cuentas del mayor contable (`con_saldo_contable` y `v_con_saldo_cuenta_corte`), reportando cualquier diferencia por auxiliar y cuenta.
- **CA-2.** Flujo 2a: Hay transacciones sin asiento: el sistema las lista y termina; con contabilización atómica la lista debe estar vacía.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Idempotencia de consulta de solo lectura: repetir la verificación al mismo corte devuelve deterministamente el mismo resultado sin alterar el estado ni escribir en `aud_comando_procesado` (no usa `YaProcesado`).
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada», 1 de «Inmutable», 1 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCuadrarAuxiliaresConLaContabilidad` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ContabilidadYCierreGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCuadrarAuxiliaresConLaContabilidad`, y su registro en `ModuloContabilidadYCierre.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaContabilidadViewModel` implementa `IPantalla` de U-01 con el permiso `d8.cuadrar_auxiliares_con_la_contabilidad`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-37, SCRUM-83, SCRUM-58, SCRUM-46
