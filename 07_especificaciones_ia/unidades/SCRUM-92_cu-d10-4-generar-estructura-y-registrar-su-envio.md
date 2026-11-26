# SCRUM-92 · CU-D10.4 Generar estructura y registrar su envío manual

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D10.4 Generar estructura y registrar su envío manual · módulo D10 Reportes e indicadores |
| Actor | Contador |
| Sprint · puntos · prioridad | 14 · 8 · Highest |
| Permiso | `d10.generar_estructura_y_registrar_su_envio_manual` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero generar la estructura de un ente y registrar que la subí a mano a su portal.

**Resultado esperado:** Archivo generado y cuadrado; emisión ACEPTADA o RECHAZADA según el acuse registrado.

**Precondición:** Período CERRADO; estructura configurada (CU-D10.6).

**Flujo principal (de la ficha):**

1. El contador elige la estructura (B11, D01, S01, C01, C02 o la del registro crediticio) y el corte.
2. El sistema toma la fecha límite de la obligación del calendario de vencimientos.
3. El sistema genera el archivo con el generador de la estructura y lo cuadra contra la contabilidad del mismo corte.
4. Si todos los cuadres cumplen, el sistema valida la emisión.
5. El sistema muestra el archivo listo y su fecha límite, y permite descargarlo.
6. El contador sube el archivo al portal del ente, fuera del sistema, y registra la fecha de subida y el acuse.
7. El sistema verifica que la estructura requerida del mismo corte esté aceptada y registra la subida.
8. El sistema registra el acuse; con el B11 aceptado marca el período como validado, y con todas las estructuras aceptadas, como reportado.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D10 Reportes e indicadores`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D10.4 Generar estructura y registrar su envío manual` · fragmentos: break, opt
- Máquina de estados: ES-08 (ES-08 Período contable), ES-09 (ES-09 Reporte emitido)
- Actividad: AC-04 (AC-04 Generar y subir un reporte)
- Escenarios de arquitectura: SC-6
- Clases: PeriodoContable, ReporteEmitido (páginas: Aplicación · Reportes e indicadores | Contabilidad y nómina | Reportes e indicadores)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IGeneradorEstructura.cuadrar, IGeneradorEstructura.generar, PeriodoContable.marcarB11Validado, PeriodoContable.marcarReportesEnviados, ReporteEmitido.reemplazar, ReporteEmitido.registrarAcuse, ReporteEmitido.registrarEnvio, ReporteEmitido.validar, ServicioGenerarEstructuraYRegistrarSuEnvioManual.prepararEstructura, ServicioGenerarEstructuraYRegistrarSuEnvioManual.registrarEnvio
- Tablas físicas: `con_periodo_contable`, `rep_reporte_emitido`, `rep_reporte_emitido_linea`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D10/ReportesEIndicadores.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-58)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D10/ServicioGenerarEstructuraYRegistrarSuEnvioManual.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/PeriodoContable.cs` · **extiende** (la crea SCRUM-57)
- `src/SICAFIN.Dominio/ReportesEIndicadores/ReporteEmitido.cs` · **extiende** (la crea SCRUM-93)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/PeriodoContableRepositorio.cs` (SQL con Dapper de `con_periodo_contable`) · **extiende** (la crea SCRUM-57)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ReportesEIndicadores/ReporteEmitidoRepositorio.cs` (SQL con Dapper de `rep_reporte_emitido`) · **extiende** (la crea SCRUM-93)
- `src/SICAFIN.Servicio/Modulos/D10/ReportesEIndicadoresGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Servicio/Modulos/D10/ModuloReportesEIndicadores.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-58)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/PeriodoContablePruebas.cs` · **extiende** (la crea SCRUM-57)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/ReporteEmitidoPruebas.cs` · **extiende** (la crea SCRUM-93)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaReportes.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Escritorio/Pantallas/PantallaReportesViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D10/ServicioGenerarEstructuraYRegistrarSuEnvioManualPruebas.cs` · **crea**

## Interfaz afectada

`PantallaReportes`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- JPRF Art. 316.2
- Ninguna estructura sale sin cuadrar contra la contabilidad del mismo corte
- C02 requiere C01, y este, el B11
- El sistema no se conecta a la SEPS ni a registros de datos crediticios: el contador sube el archivo al portal

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-92/CA-n")]`.

- **CA-1.** Dado: Período CERRADO; estructura configurada (CU-D10.6). Cuando se completa el flujo principal, entonces: Archivo generado y cuadrado; emisión ACEPTADA o RECHAZADA según el acuse registrado.
- **CA-2.** Flujo 4a: Algún cuadre no cumple: el sistema muestra las diferencias, no valida y termina.
- **CA-3.** Flujo 7a: La estructura requerida no está aceptada: el sistema no registra la subida y termina.
- **CA-4.** Flujo 8a: El portal rechaza el archivo, o la caja rectifica un envío ya aceptado: la emisión rechazada o aceptada se corrige con una emisión nueva que la reemplaza.
- **CA-5.** Antes de generar el balance (B11) el sistema verifica que activos = pasivos + patrimonio; si no, bloquea y muestra las cuentas con diferencia (HU023 del máster).
- **CA-6.** El sistema no envía ningún dato a la SEPS ni a registros de datos crediticios; la estructura de crédito que pida el ente se genera solo como archivo.
- **CA-7.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-8.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-9.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_periodo_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_periodo_contable__sin_borradores`: hay asientos en borrador
- `trg_rep_reporte_emitido__cuadre`: ninguna estructura se valida si algun cuadre contra la contabilidad no cuadra
- `trg_rep_reporte_emitido__dependencia`: la estructura requerida del mismo corte debe estar aceptada antes de enviar esta
- `trg_rep_reporte_emitido__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_rep_reporte_emitido__firma_congelada`: una emision firmada no cambia de firmantes
- `trg_rep_reporte_emitido__marca_reemplazada`: efecto automático (sin rechazo)
- `trg_rep_reporte_emitido__version`: un reemplazo es del mismo reporte y corte, con la version siguiente
- `trg_rep_reporte_emitido_linea__generado`: solo se agregan renglones a una emision recien generada
- Además, reglas genéricas: 9 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioGenerarEstructuraYRegistrarSuEnvioManual` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ReportesEIndicadoresGrpc.cs`, que solo traduce el mensaje y llama a `ServicioGenerarEstructuraYRegistrarSuEnvioManual`, y su registro en `ModuloReportesEIndicadores.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaReportesViewModel` implementa `IPantalla` de U-01 con el permiso `d10.generar_estructura_y_registrar_su_envio_manual`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-78, SCRUM-58, SCRUM-57, SCRUM-93
