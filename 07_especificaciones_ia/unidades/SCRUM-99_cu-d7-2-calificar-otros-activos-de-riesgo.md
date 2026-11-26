# SCRUM-99 · CU-D7.2 Calificar otros activos de riesgo

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D7.2 Calificar otros activos de riesgo · módulo D7 Riesgo y provisiones |
| Actor | Contador |
| Sprint · puntos · prioridad | 13 · 3 · Medium |
| Permiso | `d7.calificar_otros_activos_de_riesgo` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero calificar otros activos de riesgo.

**Resultado esperado:** Activo calificado y provisionado.

**Precondición:** Fin de trimestre.

**Flujo principal (de la ficha):**

1. El contador registra cada inversión, cuenta por cobrar, bien adjudicado u otro activo con su saldo y días.
2. El sistema aplica al activo el método aprobado para su tipo y calcula su provisión.
3. El sistema muestra la categoría y la provisión.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D7 Riesgo y provisiones`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D7.2 Calificar otros activos de riesgo`
- Actividad: AC-03 (AC-03 Cerrar el mes)
- Clases: MotorCalificacion (páginas: Aplicación · Riesgo y provisiones | Calificación y provisiones)
- Operaciones que debe tener el código, con la firma del diagrama de clases: MotorCalificacion.calificarActivo, ServicioCalificarOtrosActivosDeRiesgo.calificarActivo
- Tablas físicas: `cre_calificacion_activo`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D7/RiesgoYProvisiones.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-97)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D7/ServicioCalificarOtrosActivosDeRiesgo.cs` · **crea**
- `src/SICAFIN.Dominio/CalificacionYProvisiones/MotorCalificacion.cs` · **extiende** (la crea SCRUM-97)
- `src/SICAFIN.Servicio/Modulos/D7/RiesgoYProvisionesGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-97)
- `src/SICAFIN.Servicio/Modulos/D7/ModuloRiesgoYProvisiones.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-97)
- `tests/SICAFIN.Pruebas/Dominio/CalificacionYProvisiones/MotorCalificacionPruebas.cs` · **extiende** (la crea SCRUM-97)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaRiesgo.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-97)
- `src/SICAFIN.Escritorio/Pantallas/PantallaRiesgoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-97)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D7/ServicioCalificarOtrosActivosDeRiesgoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaRiesgo`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Métodos por tipo de activo
- Castigo de saldos sin vencimiento o antiguos

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-99/CA-n")]`.

- **CA-1.** Dado: Fin de trimestre. Cuando se completa el flujo principal, entonces: Activo calificado y provisionado.
- **CA-2.** Flujo 2a: Cuenta por cobrar sin vencimiento o con más de 1.080 días: la matriz la ubica en E con provisión del 100 % y el sistema la muestra al contador como candidata a castigo (CU-D7.4).
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_cre_calificacion_activo__antiguo_e`: sin fecha de vencimiento o con mas de DIAS_ALERTA_CASTIGO dias va en E con provision total y se castiga
- `trg_cre_calificacion_activo__banda_insert`: la categoria no corresponde al tipo de activo y a los dias de mora, o la politica no esta vigente (Arts. 46, 63, 65, 67)
- `trg_cre_calificacion_activo__banda_update`: la categoria no corresponde al tipo de activo y a los dias de mora, o la politica no esta vigente (Arts. 46, 63, 65, 67)
- Además, reglas genéricas: 3 de «Bitácora encadenada», 1 de «Corte congelado», 1 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-02:** Calificación de activos de riesgo y provisiones con la matriz de cooperativas, por integración (conflicto 10). *En el código:* Obligatorio: bandas como datos versionados (cre_matriz_calificacion) que aprueba el órgano directivo con acta; sin esa aprobación no se contabilizan provisiones; nada de bandas en el código.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCalificarOtrosActivosDeRiesgo` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `RiesgoYProvisionesGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCalificarOtrosActivosDeRiesgo`, y su registro en `ModuloRiesgoYProvisiones.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaRiesgoViewModel` implementa `IPantalla` de U-01 con el permiso `d7.calificar_otros_activos_de_riesgo`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-101, SCRUM-97
