# SCRUM-93 · CU-D10.3 Emitir estados financieros

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D10.3 Emitir estados financieros · módulo D10 Reportes e indicadores |
| Actor | Contador (secundarios: Representante legal) |
| Sprint · puntos · prioridad | 12 · 5 · High |
| Permiso | `d10.emitir_estados_financieros` · Contador=E, Representante legal=P · Estación de contabilidad |

## Objetivo

Como contador, quiero emitir estados financieros.

**Resultado esperado:** Estado financiero FIRMADO e inmutable.

**Precondición:** Período CERRADO (CU-D8.4).

**Flujo principal (de la ficha):**

1. El contador elige el estado (situación financiera, resultados, cambios en el patrimonio, flujo de efectivo o notas) y el período cerrado.
2. El sistema toma los saldos del cierre.
3. El sistema crea la emisión con un renglón por cuenta y la valida.
4. El sistema muestra el estado para firmar.
5. El contador y el representante legal firman a mano la impresión del estado; el contador registra quiénes firmaron.
6. El sistema registra a los firmantes; desde ahí la emisión no cambia.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D10 Reportes e indicadores`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D10.3 Emitir estados financieros` · comunes: SD-C4 · fragmentos: break, loop
- Máquina de estados: ES-09 (ES-09 Reporte emitido)
- Actividad: AC-04 (AC-04 Generar y subir un reporte)
- Clases: ArchivoSalida, ReporteEmitido (páginas: Aplicación · Reportes e indicadores | Reportes e indicadores)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IConsultasContables.saldosAlCorte, IExportadorReporte.generarArchivo, IExportadorReporte.imprimir, ReporteEmitido.agregarRenglon, ReporteEmitido.firmar, ReporteEmitido.reemplazar, ReporteEmitido.validar, ServicioEmitirEstadosFinancieros.emitirEstado, ServicioEmitirEstadosFinancieros.firmar, ServicioEmitirEstadosFinancieros.reemplazar
- Tablas físicas: `rep_reporte_emitido`, `rep_reporte_emitido_linea`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D10/ReportesEIndicadores.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-58)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D10/ServicioEmitirEstadosFinancieros.cs` · **crea**
- `src/SICAFIN.Dominio/ReportesEIndicadores/ArchivoSalida.cs` · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Dominio/ReportesEIndicadores/ReporteEmitido.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/ConsultasContables.cs` (implementación de IConsultasContables, si aún no existe) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Infraestructura.Reportes/ExportadorReporte.cs` (implementación de IExportadorReporte, si aún no existe) · **extiende** (la crea SCRUM-147)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ReportesEIndicadores/ReporteEmitidoRepositorio.cs` (SQL con Dapper de `rep_reporte_emitido` e incluye detalle `rep_reporte_emitido_linea` como parte del agregado) · **crea**
- `src/SICAFIN.Servicio/Modulos/D10/ReportesEIndicadoresGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Servicio/Modulos/D10/ModuloReportesEIndicadores.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-58)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/ArchivoSalidaPruebas.cs` · **extiende** (la crea SCRUM-58)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/ReporteEmitidoPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaReportes.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Escritorio/Pantallas/PantallaReportesViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D10/ServicioEmitirEstadosFinancierosPruebas.cs` · **crea**

## Interfaz afectada

`PantallaReportes`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Norma de cajas Art. 312 y SEPS-2025-0148 Art. 20.a (DEC-54): el representante legal presenta los estados firmados por el contador y por él; el órgano de gobierno los aprueba con informe previo del órgano de control, y esa aprobación se registra al cerrar el ejercicio (CU-D8.5)
- Las firmas son manuales sobre la impresión; el sistema registra quiénes firmaron y la firma digital queda fuera de la V1
- Una emisión no se modifica; se reemplaza

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-93/CA-n")]`.

- **CA-1.** Dado: Período CERRADO (CU-D8.4). Cuando se completa el flujo principal, entonces: Emite el juego completo de **5 Estados Financieros NIIF/SEPS** (Estado de Situación Financiera, Estado de Resultados Integral sin asientos `CIERRE`, Estado de Cambios en el Patrimonio, Estado de Flujos de Efectivo vía `v_con_flujo_efectivo` y Notas explicativas; excluidos `BALANCE_SOCIAL` y `APORTES`), firmado por representante legal y contador (`firmado_contador` FK a `aud_usuario` con `trg_rep_reporte_emitido__firmantes_distintos`) e inmutable.
- **CA-2.** Flujo 5a: Hay que corregir un estado firmado: el sistema crea la versión siguiente, que reemplaza a la anterior, y termina.
- **CA-3.** El estado firmado es el que presenta el representante legal; el sistema no lo da por aprobado. La aprobación del órgano de gobierno, con el informe previo del órgano de control, se registra con la resolución de la asamblea al cerrar el ejercicio (CU-D8.5); sin esa resolución el estado sigue FIRMADO y no aprobado (DEC-54).
- **CA-4.** Cada renglón de la emisión (una cuenta con su valor) queda en `rep_reporte_emitido_linea` y no cambia después de la firma.
- **CA-5.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-6.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-7.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_rep_reporte_emitido__cuadre`: ninguna estructura se valida si algun cuadre contra la contabilidad no cuadra
- `trg_rep_reporte_emitido__dependencia`: la estructura requerida del mismo corte debe estar aceptada antes de enviar esta
- `trg_rep_reporte_emitido__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_rep_reporte_emitido__firma_congelada`: una emision firmada no cambia de firmantes
- `trg_rep_reporte_emitido__marca_reemplazada`: efecto automático (sin rechazo)
- `trg_rep_reporte_emitido__version`: un reemplazo es del mismo reporte y corte, con la version siguiente
- `trg_rep_reporte_emitido_linea__generado`: solo se agregan renglones a una emision recien generada
- Además, reglas genéricas: 6 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioEmitirEstadosFinancieros` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ReportesEIndicadoresGrpc.cs`, que solo traduce el mensaje y llama a `ServicioEmitirEstadosFinancieros`, y su registro en `ModuloReportesEIndicadores.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaReportesViewModel` implementa `IPantalla` de U-01 con el permiso `d10.emitir_estados_financieros`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-57, SCRUM-114, SCRUM-58, SCRUM-147
