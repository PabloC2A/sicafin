# SCRUM-91 · CU-D11.3 Generar ROS y registrar su envío manual

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D11.3 Generar ROS y registrar su envío manual · módulo D11 Prevención de lavado |
| Actor | Oficial de cumplimiento |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 3 · Highest |
| Permiso | `d11.generar_ros_y_registrar_su_envio_manual` · Oficial de cumplimiento=E · Estación de gerencia y crédito |

## Objetivo

Como oficial de cumplimiento, quiero generar el ROS y registrar que lo subí a mano al portal de la UAFE.

**Resultado esperado:** ROS generado y su subida manual registrada; solo el oficial lo ve.

**Precondición:** Alerta CERRADA con la decisión de reportar (CU-D11.2).

**Flujo principal (de la ficha):**

1. El oficial genera el reporte de operación sospechosa de la alerta cerrada con la decisión de reportar.
2. El sistema crea el ROS con el plazo vigente, contado desde que el comité de cumplimiento conoció la operación.
3. El sistema muestra el ROS listo y permite descargar el archivo.
4. El oficial sube el ROS al portal de la UAFE, fuera del sistema, y registra la fecha de subida y el número de recepción.
5. El sistema registra la subida del ROS.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D11 Prevención de lavado`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D11.3 Generar ROS y registrar su envío manual`
- Actividad: AC-05 (AC-05 Atender una alerta de lavado)
- Clases: AlertaLavado, ReporteRos (páginas: Aplicación · Prevención de lavado | Prevención de lavado de activos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AlertaLavado.reportar, ReporteRos.registrarEnvio, ServicioGenerarROSYRegistrarSuEnvioManual.registrarEnvioRos, ServicioGenerarROSYRegistrarSuEnvioManual.reportarRos
- Tablas físicas: `pla_alerta_lavado`, `pla_reporte_ros`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D11/PrevencionDeLavado.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-44)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D11/ServicioGenerarROSYRegistrarSuEnvioManual.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/AlertaLavado.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/ReporteRos.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/AlertaLavadoRepositorio.cs` (SQL con Dapper de `pla_alerta_lavado`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/ReporteRosRepositorio.cs` (SQL con Dapper de `pla_reporte_ros`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D11/PrevencionDeLavadoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Servicio/Modulos/D11/ModuloPrevencionDeLavado.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-44)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/AlertaLavadoPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/ReporteRosPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimiento.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimientoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-44)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D11/ServicioGenerarROSYRegistrarSuEnvioManualPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCumplimiento`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Ley de Lavado: la operación inusual o injustificada se reporta dentro del plazo vigente (parámetro PLAZO_ROS), contado desde que el comité de cumplimiento la conoce
- El sistema no se conecta a la UAFE: el oficial sube el archivo al portal

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-91/CA-n")]`.

- **CA-1.** Dado: Alerta CERRADA con la decisión de reportar (CU-D11.2). Cuando se completa el flujo principal, entonces: ROS generado y subida manual registrada; solo el oficial lo ve.
- **CA-2.** El plazo es el parámetro normativo PLAZO_ROS, contado desde que el comité de cumplimiento conoce la operación.
- **CA-3.** El sistema no envía ningún dato a la UAFE.
- **CA-4.** El oficial puede registrar un ROS manual sobre un patrón que no disparó alerta automática (HU022 del máster).
- **CA-5.** La aprobación previa del Comité de Cumplimiento antes de enviar el ROS opera como regla parametrizable según el grupo normativo de la caja dentro del alcance de la V2 (`DEC-17`).
- **CA-6.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-7.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-8.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_pla_alerta_lavado__oficial_vigente`: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado
- Además, reglas genéricas: 6 de «Bitácora encadenada», 1 de «Inmutable», 1 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **N-09:** El sistema no retiene fondos ante una operación inusual. *En el código:* Obligatorio: ninguna unidad retiene fondos por decisión propia ni crea bloqueos de tipo RETENCION_PLA; la única excepción es SCRUM-144, que lo registra al aplicar una orden de inmovilización de la UAFE (Ley de Lavado Art. 17.3). Rechazar una operación por un tope (N-10) no es retener: no se registra nada y el socio conserva su dinero.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioGenerarROSYRegistrarSuEnvioManual` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `PrevencionDeLavadoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioGenerarROSYRegistrarSuEnvioManual`, y su registro en `ModuloPrevencionDeLavado.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCumplimientoViewModel` implementa `IPantalla` de U-01 con el permiso `d11.generar_ros_y_registrar_su_envio_manual`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-90, SCRUM-106, SCRUM-44, SCRUM-46
