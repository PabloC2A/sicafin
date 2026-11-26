# SCRUM-37 · CU-D8.8 Mantener plan de cuentas y matriz contable

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D8.8 Mantener plan de cuentas y matriz contable · módulo D8 Contabilidad y cierre |
| Actor | Contador |
| Sprint · puntos · prioridad | 3 · 3 · High |
| Permiso | `d8.mantener_plan_de_cuentas_y_matriz_contable` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero mantener plan de cuentas y matriz contable.

**Resultado esperado:** Catálogo, matriz o concepto actualizado con su vigencia.

**Precondición:** —

**Flujo principal (de la ficha):**

1. El contador elige qué mantiene: una cuenta del catálogo único, una regla de la matriz contable o un concepto de nómina.
2. El sistema registra el elemento.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D8 Contabilidad y cierre`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D8.8 Mantener plan de cuentas y matriz contable` · fragmentos: alt, break
- Escenarios de arquitectura: SC-7
- Clases: ConceptoNomina, CuentaContable, MatrizContable (páginas: Aplicación · Contabilidad y cierre | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IImportadorApertura.cargar, IImportadorApertura.validarLote, ServicioMantenerPlanDeCuentasYMatrizContable.cargarPlanCuentas, ServicioMantenerPlanDeCuentasYMatrizContable.mantener
- Tablas físicas: `con_concepto_nomina`, `con_matriz_contable`, `con_plan_cuenta`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general).

**Software Architect**

- `src/SICAFIN.Contratos/D8/ContabilidadYCierre.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D8/ServicioMantenerPlanDeCuentasYMatrizContable.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/ConceptoNomina.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/CuentaContable.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **crea**
- `src/SICAFIN.Infraestructura.Operacion/ImportadorApertura.cs` (implementación de IImportadorApertura, si aún no existe) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/ConceptoNominaRepositorio.cs` (SQL con Dapper de `con_concepto_nomina`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/CuentaContableRepositorio.cs` (SQL con Dapper de `con_plan_cuenta`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D8/ContabilidadYCierreGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D8/ModuloContabilidadYCierre.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/ConceptoNominaPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/CuentaContablePruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/MatrizContablePruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidad.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidadViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D8/ServicioMantenerPlanDeCuentasYMatrizContablePruebas.cs` · **crea**

## Interfaz afectada

`PantallaContabilidad`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Catálogo Único de Cuentas de la SEPS: solo las cuentas de movimiento reciben asientos
- Cuentas que una caja no habilita (lista cerrada del Art. 316): 2302 a 2304 para recaudación, giros y cobranzas a terceros (DEC-53); 2690, 2990, 299090 y 2903 de fondos de terceros o en administración (DEC-51); y las del grupo 6 de contingentes, salvo 6404, que el contador activa si la usa (DEC-57). El sistema rechaza crearlas o activarlas como cuentas de movimiento
- El código puede ser el del catálogo (1101) o con puntos por nivel (1.1.01.); cada cuenta cuelga de una cuenta de grupo del nivel anterior y su código empieza con el de su padre
- El nombre se corrige en sitio y queda en la bitácora; el código, el nivel, el padre y la naturaleza no cambian

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-37/CA-n")]`.

- **CA-1.** Cuando se completa el flujo principal, entonces: Catálogo, matriz o concepto actualizado con su vigencia.
- **CA-2.** Flujo 1a: El contador carga el plan de cuentas completo desde la plantilla: el sistema valida todas las filas y lo carga en una sola operación; si una fila tiene error no carga nada, muestra los errores y termina.
- **CA-3.** Flujo 2a: La cuenta no es hoja del catálogo y se pide como de movimiento: el sistema rechaza y termina.
- **CA-4.** Crear o activar como cuenta de movimiento una cuenta que la caja no habilita (2302 a 2304, 2690, 2990, 299090, 2903 o del grupo 6 salvo 6404) se rechaza con el motivo y la decisión que la excluye (DEC-51, DEC-53 y DEC-57).
- **CA-5.** El catálogo de referencia es el Catálogo Único de Cuentas, por integración; el contador y el órgano directivo aprueban con acta y fecha las cuentas activas, solo las compatibles con las operaciones del Art. 316, y una cuenta del catálogo nunca autoriza una operación (DEC-45).
- **CA-6.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-7.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-8.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_plan_cuenta__jerarquia`: el padre debe ser una cuenta de grupo del nivel anterior y el codigo debe empezar con el codigo del padre
- `trg_con_plan_cuenta__padre_sin_movimiento`: una cuenta con subcuentas no acepta movimiento *(inalcanzable por diseño: trg_con_plan_cuenta__jerarquia exige que el padre exista y sea de grupo antes de insertar la subcuenta, así que este caso no puede darse; queda como defensa; no se exige provocarlo)*
- Además, reglas genéricas: 9 de «Bitácora encadenada», 2 de «Cierre de vigencia», 3 de «Sin borrado», 2 de «Versión inmutable», 1 de «Vigencias sin solape».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioMantenerPlanDeCuentasYMatrizContable` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ContabilidadYCierreGrpc.cs`, que solo traduce el mensaje y llama a `ServicioMantenerPlanDeCuentasYMatrizContable`, y su registro en `ModuloContabilidadYCierre.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaContabilidadViewModel` implementa `IPantalla` de U-01 con el permiso `d8.mantener_plan_de_cuentas_y_matriz_contable`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-82, U-02 *(SCRUM-82 y U-02 deben quedar cerradas y aceptadas por el Product Owner antes de iniciar SCRUM-37)*
