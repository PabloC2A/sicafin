# SCRUM-143 · CU-D15.8 Marcar cuentas inactivas

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D15.8 Marcar cuentas inactivas · módulo D15 Procesos programados |
| Actor | Reloj del sistema (secundarios: Secretario) |
| Sprint · puntos · prioridad | 10 · 2 · Medium |
| Permiso | `d15.marcar_cuentas_inactivas` · Secretario=P, Reloj del sistema=E · Equipo principal · SICAFIN.Servicio (planificador) |

## Objetivo

Como reloj del sistema, quiero marcar cuentas inactivas.

**Resultado esperado:** Cuentas sin movimientos en el plazo vigente quedan INACTIVAS; el primer movimiento las reactiva (CU-D1.2, CU-D1.3).

**Precondición:** Fin del mes.

**Flujo principal (de la ficha):**

1. El reloj dispara el cierre del mes.
2. El sistema toma el plazo sin movimientos de los parámetros vigentes.
3. El sistema marca como inactiva cada cuenta activa sin movimientos en ese plazo.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D15 Procesos programados`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D15.8 Marcar cuentas inactivas` · fragmentos: loop
- Máquina de estados: ES-02 (ES-02 Cuenta de ahorro)
- Clases: CuentaAhorro (páginas: Aplicación · Procesos programados | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: CuentaAhorro.inactivar, IParametrosVigentes.mesesInactividad, ServicioMarcarCuentasInactivas.marcarInactivas
- Tablas físicas: `aho_cuenta_ahorro`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D15/ProcesosProgramados.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-61)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D15/ServicioMarcarCuentasInactivas.cs` · **crea**
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro`) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Servicio/Modulos/D15/ProcesosProgramadosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Servicio/Modulos/D15/ModuloProcesosProgramados.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-61)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **extiende** (la crea SCRUM-46)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesos.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesosViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-61)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D15/ServicioMarcarCuentasInactivasPruebas.cs` · **crea**

## Interfaz afectada

`PlanificadorProcesos`, en Equipo principal · SICAFIN.Servicio (planificador). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Plazo sin movimientos en los parámetros vigentes (valor de arranque: 12 meses, parametrizable según el estatuto de cada caja)
- SEPS Tabla 58: estado de la cuenta

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-143/CA-n")]`.

- **CA-1.** Dado: Fin del mes. Cuando se completa el flujo principal, entonces: Cuentas sin movimientos en el plazo vigente quedan INACTIVAS; el primer movimiento las reactiva (CU-D1.2, CU-D1.3).
- **CA-2.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioMarcarCuentasInactivas` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ProcesosProgramadosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioMarcarCuentasInactivas`, y su registro en `ModuloProcesosProgramados.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PlanificadorProcesosViewModel` implementa `IPantalla` de U-01 con el permiso `d15.marcar_cuentas_inactivas`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-61, SCRUM-46
