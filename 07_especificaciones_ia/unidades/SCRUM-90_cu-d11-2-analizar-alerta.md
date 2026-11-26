# SCRUM-90 · CU-D11.2 Analizar alerta

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D11.2 Analizar alerta · módulo D11 Prevención de lavado |
| Actor | Oficial de cumplimiento |
| Sprint · puntos · prioridad | 12 · 3 · Highest |
| Permiso | `d11.analizar_alerta` · Oficial de cumplimiento=E · Estación de gerencia y crédito |

## Objetivo

Como oficial de cumplimiento (o representante legal en suplencia temporal vigente), quiero analizar y resolver alertas de operaciones inusuales, para documentar el criterio de cumplimiento y sustentar los reportes a la UAFE dentro de los términos legales.

**Resultado esperado:** Alerta CERRADA con la decisión documentada del oficial de cumplimiento.

**Precondición:** Alerta PENDIENTE o REVISADA.

**Flujo principal (de la ficha):**

1. El oficial abre la alerta desde su bandeja y registra su observación.
2. El sistema registra la revisión con el usuario y la fecha.
3. El oficial registra su decisión: descartar, dar seguimiento o reportar.
4. El sistema registra la decisión del oficial y cierra la alerta.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D11 Prevención de lavado`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D11.2 Analizar alerta` · fragmentos: break
- Máquina de estados: ES-11 (ES-11 Alerta de lavado)
- Actividad: AC-05 (AC-05 Atender una alerta de lavado)
- Clases: AlertaLavado (páginas: Aplicación · Prevención de lavado | Prevención de lavado de activos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AlertaLavado.cerrar, AlertaLavado.revisar, ServicioAnalizarAlerta.cerrarAlerta, ServicioAnalizarAlerta.revisarAlerta
- Tablas físicas: `pla_alerta_lavado`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D11/PrevencionDeLavado.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-44)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D11/ServicioAnalizarAlerta.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/AlertaLavado.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/AlertaLavadoRepositorio.cs` (SQL con Dapper de `pla_alerta_lavado`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Servicio/Modulos/D11/PrevencionDeLavadoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Servicio/Modulos/D11/ModuloPrevencionDeLavado.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-44)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/AlertaLavadoPruebas.cs` · **extiende** (la crea SCRUM-84)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimiento.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimientoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-44)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D11/ServicioAnalizarAlertaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCumplimiento`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- SEPS-2025-0174: análisis de operaciones inusuales; en grupos 1 y 2, durante la ausencia temporal del oficial titular hasta por un término máximo de 30 días hábiles, el representante legal asume estas funciones sin aprobación previa (Arts. 24 num. 4 y 25 inc. 3; `DEC-87` aceptada por norma)
- El sistema detecta y documenta, y el oficial de cumplimiento (o su suplente temporal habilitado) analiza y decide
- El sistema no retiene fondos

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-90/CA-n")]`.

- **CA-1.** Dado: Alerta PENDIENTE o REVISADA. Cuando se completa el flujo principal, entonces: Alerta CERRADA con la decisión documentada del oficial de cumplimiento.
- **CA-2.** Flujo 3a: El oficial necesita más información: la alerta queda revisada y termina.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-6 (Ejercicio durante suplencia temporal vigente — `ServicioAnalizarAlertaPruebas` / integración con `SCRUM-32` y `SCRUM-79`):** Durante una suplencia temporal vigente registrada en `aud_suplencia_rol`, el representante legal habilitado puede abrir, analizar y cerrar alertas de lavado (y generar el borrador RESU en `SCRUM-79`), sin ser bloqueado por la titularidad vigente en `pla_oficial_cumplimiento`.
- **CA-7 (Pérdida automática al vencer el término — `ServicioAnalizarAlertaPruebas` / integración con `SCRUM-32`):** Al vencer el término máximo de 30 días hábiles de la suplencia (o al cerrarse anticipadamente con cierre atómico de `aud_usuario_rol.hasta`), el representante legal pierde automáticamente la facultad de analizar alertas y generar el RESU sin requerir intervención manual.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_pla_alerta_lavado__oficial_vigente`: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado
- Además, reglas genéricas: 3 de «Bitácora encadenada».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **N-09:** El sistema no retiene fondos ante una operación inusual. *En el código:* Obligatorio: ninguna unidad retiene fondos por decisión propia ni crea bloqueos de tipo RETENCION_PLA; la única excepción es SCRUM-144, que lo registra al aplicar una orden de inmovilización de la UAFE (Ley de Lavado Art. 17.3). Rechazar una operación por un tope (N-10) no es retener: no se registra nada y el socio conserva su dinero.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAnalizarAlerta` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `PrevencionDeLavadoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAnalizarAlerta`, y su registro en `ModuloPrevencionDeLavado.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCumplimientoViewModel` implementa `IPantalla` de U-01 con el permiso `d11.analizar_alerta`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-106, SCRUM-44, SCRUM-46
