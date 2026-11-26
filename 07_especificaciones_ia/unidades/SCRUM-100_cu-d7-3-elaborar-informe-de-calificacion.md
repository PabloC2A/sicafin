# SCRUM-100 · CU-D7.3 Elaborar informe de calificación

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D7.3 Elaborar informe de calificación · módulo D7 Riesgo y provisiones |
| Actor | Contador (secundarios: Representante legal, Órgano directivo) |
| Sprint · puntos · prioridad | 14 · 5 · High |
| Permiso | `d7.elaborar_informe_de_calificacion` · Contador=E, Representante legal=P, Participantes externos (sin sesión)=Órgano directivo · Estación de contabilidad |

## Objetivo

Como contador, quiero elaborar informe de calificación.

**Resultado esperado:** Informe PRESENTADO con cada categoría cubierta al 100 %.

**Precondición:** Cartera y otros activos calificados (CU-D7.1, CU-D7.2).

**Flujo principal (de la ficha):**

1. El contador genera el informe del corte.
2. El sistema crea el informe y un renglón por agrupación con su provisión requerida, mínima y constituida.
3. Si algún renglón no cubre el 100 % de su provisión mínima, el sistema genera el asiento de ajuste y lo registra en el informe.
4. El sistema muestra el informe para aprobar.
5. El contador registra las resoluciones del directivo y del control y la firma del representante legal.
6. El sistema registra la aprobación del informe con las resoluciones y la firma.
7. El contador registra la fecha de presentación a la SEPS.
8. El sistema marca el informe como presentado.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D7 Riesgo y provisiones`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D7.3 Elaborar informe de calificación` · fragmentos: break, loop, opt
- Máquina de estados: ES-15 (ES-15 Informe de calificación de activos de riesgo)
- Clases: GeneradorAsientos, InformeCalificacion (páginas: Aplicación · Riesgo y provisiones | Calificación y provisiones | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: GeneradorAsientos.ajustarProvision, InformeCalificacion.agregarRenglon, InformeCalificacion.aprobar, InformeCalificacion.presentar, InformeCalificacion.registrarAjuste, ServicioElaborarInformeDeCalificacion.aprobarInforme, ServicioElaborarInformeDeCalificacion.elaborarInforme, ServicioElaborarInformeDeCalificacion.presentarInforme
- Tablas físicas: `con_asiento_contable`, `cre_informe_calificacion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D7/RiesgoYProvisiones.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-97)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D7/ServicioElaborarInformeDeCalificacion.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CalificacionYProvisiones/InformeCalificacion.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CalificacionYProvisiones/InformeCalificacionRepositorio.cs` (SQL con Dapper de `cre_informe_calificacion`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D7/RiesgoYProvisionesGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-97)
- `src/SICAFIN.Servicio/Modulos/D7/ModuloRiesgoYProvisiones.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-97)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CalificacionYProvisiones/InformeCalificacionPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaRiesgo.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-97)
- `src/SICAFIN.Escritorio/Pantallas/PantallaRiesgoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-97)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D7/ServicioElaborarInformeDeCalificacionPruebas.cs` · **crea**

## Interfaz afectada

`PantallaRiesgo`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- 100 % de la provisión mínima por categoría, sin compensar bandas
- Aprobación del directivo y del control

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-100/CA-n")]`.

- **CA-1.** Dado: Cartera y otros activos calificados (CU-D7.1, CU-D7.2). Cuando se completa el flujo principal, entonces: Informe PRESENTADO con cada categoría cubierta al 100 %.
- **CA-2.** Flujo 6a: Falta el asiento de ajuste o una firma: el sistema no registra la aprobación y termina.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_cre_informe_calificacion__cobertura_100`: cada categoria debe cubrir el 100 % de su provision minima; falta el asiento de provision aprobado por la suma de los ajustes
- `trg_cre_informe_calificacion__congelado`: un informe aprobado no se modifica
- `trg_cre_informe_calificacion__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_cre_informe_calificacion__organos`: cada resolucion debe ser del organo que corresponde (Disposicion General Segunda)
- Además, reglas genéricas: 6 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-02:** Calificación de activos de riesgo y provisiones con la matriz de cooperativas, por integración (conflicto 10). *En el código:* Obligatorio: bandas como datos versionados (cre_matriz_calificacion) que aprueba el órgano directivo con acta; sin esa aprobación no se contabilizan provisiones; nada de bandas en el código.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioElaborarInformeDeCalificacion` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `RiesgoYProvisionesGrpc.cs`, que solo traduce el mensaje y llama a `ServicioElaborarInformeDeCalificacion`, y su registro en `ModuloRiesgoYProvisiones.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaRiesgoViewModel` implementa `IPantalla` de U-01 con el permiso `d7.elaborar_informe_de_calificacion`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-97, SCRUM-99, SCRUM-83, SCRUM-46
