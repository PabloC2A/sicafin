# SCRUM-124 · CU-D15.4 Depreciar activos fijos

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D15.4 Depreciar activos fijos · módulo D15 Procesos programados |
| Actor | Reloj del sistema |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 2 · Medium |
| Permiso | `d15.depreciar_activos_fijos` · Reloj del sistema=E · Equipo principal · SICAFIN.Servicio (planificador) |

## Objetivo

Como reloj del sistema, quiero depreciar activos fijos.

**Resultado esperado:** Depreciación mensual registrada.

**Precondición:** Último día del mes.

**Flujo principal (de la ficha):**

1. El reloj dispara el cierre del mes.
2. El sistema registra la depreciación del mes de cada activo.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D15 Procesos programados`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D15.4 Depreciar activos fijos` · fragmentos: loop
- Clases: ActivoFijo, AsientoContable, GeneradorAsientos, MatrizContable (páginas: Aplicación · Procesos programados | Caja y tesorería | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ActivoFijo.depreciar, AsientoContable.aprobar, GeneradorAsientos.contabilizar, ServicioDepreciarActivosFijos.depreciarMes
- Tablas físicas: `aud_ejecucion_proceso`, `con_asiento_contable`, `con_asiento_detalle`, `con_matriz_contable`, `con_plan_cuenta`, `tes_activo_fijo`, `tes_depreciacion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D15/ProcesosProgramados.proto` (solo los mensajes internos de estado o disparo técnico si aplica) · **extiende** (la crea SCRUM-61)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D15/ServicioDepreciarActivosFijos.cs` · **crea**
- `src/SICAFIN.Aplicacion/D15/PlanificadorProcesos.cs` (invocación del lote mensual en servicio de fondo *headless* `BackgroundService` bajo identidad del proceso en `aud_ejecucion_proceso`) · **extiende** (la crea SCRUM-86)
- `src/SICAFIN.Dominio/CajaYTesoreria/ActivoFijo.cs` · **extiende** (la crea SCRUM-123)
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/ActivoFijoRepositorio.cs` (SQL con Dapper de `tes_activo_fijo` e incluye detalle `tes_depreciacion` como parte del agregado) · **extiende** (la crea SCRUM-123)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable` e incluye `con_asiento_detalle`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Procesos/RegistroEjecuciones.cs` · **extiende** (la crea SCRUM-86)
- `src/SICAFIN.Servicio/Modulos/D15/ProcesosProgramadosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Servicio/Modulos/D15/ModuloProcesosProgramados.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-61)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/ActivoFijoPruebas.cs` · **extiende** (la crea SCRUM-123)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D15/ServicioDepreciarActivosFijosPruebas.cs` · **crea**

## Interfaz afectada

Ninguna (`Reloj del sistema` ejecuta el proceso en modo *headless* en segundo plano dentro de `SICAFIN.Servicio` mediante `BackgroundService` y `PlanificadorProcesos`; no crea ni modifica pantallas `.axaml` ni ViewModels en `SICAFIN.Escritorio`).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Depreciación con el método y la vida útil por clase de activo que aprueba el contador como parámetros (DEC-74)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-124/CA-n")]`.

- **CA-1.** Dado: Último día del mes. Cuando se completa el flujo principal de forma automática y *headless* (sin interfaz gráfica), entonces: Depreciación mensual registrada en `tes_depreciacion` junto con su asiento contable `APROBADO` por cuenta NIC 16 (`cuenta_gasto_dep_id` / `cuenta_dep_acum_id`) y su registro de ejecución en `aud_ejecucion_proceso`.
- **CA-2.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 6 de «Bitácora encadenada», 1 de «Inmutable», 1 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioDepreciarActivosFijos` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ProcesosProgramadosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioDepreciarActivosFijos`, y su registro en `ModuloProcesosProgramados.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-61, SCRUM-83, SCRUM-37, SCRUM-86, SCRUM-123
