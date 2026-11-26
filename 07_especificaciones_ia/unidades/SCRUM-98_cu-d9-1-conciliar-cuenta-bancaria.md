# SCRUM-98 · CU-D9.1 Conciliar cuenta bancaria

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D9.1 Conciliar cuenta bancaria · módulo D9 Tesorería institucional |
| Actor | Contador |
| Sprint · puntos · prioridad | 9 · 3 · High |
| Permiso | `d9.conciliar_cuenta_bancaria` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero conciliar cuenta bancaria.

**Resultado esperado:** Mes conciliado con sus partidas.

**Precondición:** Cuenta institucional registrada.

**Flujo principal (de la ficha):**

1. El contador registra los movimientos del estado de cuenta bancario.
2. El sistema registra cada movimiento con sus datos de transferencia.
3. El contador concilia el mes con el saldo del estado de cuenta.
4. El sistema concilia y muestra las partidas conciliatorias.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D9 Tesorería institucional`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D9.1 Conciliar cuenta bancaria` · fragmentos: loop, opt
- Clases: CuentaInstitucional, EntidadSfn (páginas: Aplicación · Tesorería institucional | Caja y tesorería)
- Operaciones que debe tener el código, con la firma del diagrama de clases: CuentaInstitucional.conciliar, CuentaInstitucional.registrarMovimiento, EntidadSfn.actualizar, ServicioConciliarCuentaBancaria.conciliar, ServicioConciliarCuentaBancaria.registrarMovimientos
- Tablas físicas: `tes_conciliacion_bancaria`, `tes_cuenta_institucional`, `tes_entidad_sfn`, `tes_movimiento_bancario`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general).

**Software Architect**

- `src/SICAFIN.Contratos/D9/TesoreriaInstitucional.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D9/ServicioConciliarCuentaBancaria.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/CuentaInstitucional.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/EntidadSfn.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/CuentaInstitucionalRepositorio.cs` (SQL con Dapper de `tes_cuenta_institucional`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/EntidadSfnRepositorio.cs` (SQL con Dapper de `tes_entidad_sfn`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D9/TesoreriaInstitucionalGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D9/ModuloTesoreriaInstitucional.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/CuentaInstitucionalPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/EntidadSfnPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaTesoreria.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaTesoreriaViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D9/ServicioConciliarCuentaBancariaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaTesoreria`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Conciliación mensual

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-98/CA-n")]`.

- **CA-1.** Dado: Cuenta institucional registrada. Cuando se completa el flujo principal, entonces: Mes conciliado con sus partidas.
- **CA-2.** Flujo 1a: El banco o la cuenta aún no están registrados: el sistema los registra.
- **CA-3.** Flujo 1b: El banco cambió su tipo o su código: el sistema lo actualiza.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 12 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioConciliarCuentaBancaria` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `TesoreriaInstitucionalGrpc.cs`, que solo traduce el mensaje y llama a `ServicioConciliarCuentaBancaria`, y su registro en `ModuloTesoreriaInstitucional.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaTesoreriaViewModel` implementa `IPantalla` de U-01 con el permiso `d9.conciliar_cuenta_bancaria`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01
