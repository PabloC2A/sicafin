# SCRUM-113 · CU-D10.5 Guardar instantánea gerencial

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D10.5 Guardar instantánea gerencial · módulo D10 Reportes e indicadores |
| Actor | Contador (secundarios: Órgano directivo) |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 2 · Low |
| Permiso | `d10.guardar_instantanea_gerencial` · Contador=E, Participantes externos (sin sesión)=Órgano directivo · Estación de contabilidad |

## Objetivo

Como contador, quiero guardar instantánea gerencial.

**Resultado esperado:** Instantánea gerencial guardada con la sesión que la conoció.

**Precondición:** Sesión del órgano registrada (CU-D4.3).

**Flujo principal (de la ficha):**

1. El contador elige los indicadores o el reporte gerencial que presentará y la sesión del órgano.
2. El sistema calcula los indicadores del corte.
3. El sistema crea la emisión gerencial con un renglón por indicador y la asocia a la sesión que la conoce.
4. El sistema confirma la instantánea.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D10 Reportes e indicadores`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D10.5 Guardar instantánea gerencial` · fragmentos: loop
- Clases: Indicador, ReporteEmitido (páginas: Aplicación · Reportes e indicadores | Reportes e indicadores)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Indicador.calcular, ReporteEmitido.agregarRenglon, ReporteEmitido.presentar, ServicioGuardarInstantaneaGerencial.guardarInstantanea
- Tablas físicas: `rep_indicador`, `rep_reporte_emitido`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D10/ReportesEIndicadores.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-58)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D10/ServicioGuardarInstantaneaGerencial.cs` · **crea**
- `src/SICAFIN.Dominio/ReportesEIndicadores/Indicador.cs` · **extiende** (la crea SCRUM-105)
- `src/SICAFIN.Dominio/ReportesEIndicadores/ReporteEmitido.cs` · **extiende** (la crea SCRUM-93)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ReportesEIndicadores/IndicadorRepositorio.cs` (SQL con Dapper de `rep_indicador`) · **extiende** (la crea SCRUM-105)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ReportesEIndicadores/ReporteEmitidoRepositorio.cs` (SQL con Dapper de `rep_reporte_emitido`) · **extiende** (la crea SCRUM-93)
- `src/SICAFIN.Servicio/Modulos/D10/ReportesEIndicadoresGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Servicio/Modulos/D10/ModuloReportesEIndicadores.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-58)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/IndicadorPruebas.cs` · **extiende** (la crea SCRUM-105)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/ReporteEmitidoPruebas.cs` · **extiende** (la crea SCRUM-93)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaReportes.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Escritorio/Pantallas/PantallaReportesViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D10/ServicioGuardarInstantaneaGerencialPruebas.cs` · **crea**

## Interfaz afectada

`PantallaReportes`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Lo gerencial se guarda solo cuando respalda una decisión

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-113/CA-n")]`.

- **CA-1.** Dado: Sesión del órgano registrada (CU-D4.3). Cuando se completa el flujo principal, entonces: Instantánea gerencial guardada con la sesión que la conoció.
- **CA-2.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-3.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-4.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_rep_reporte_emitido__cuadre`: ninguna estructura se valida si algun cuadre contra la contabilidad no cuadra
- `trg_rep_reporte_emitido__dependencia`: la estructura requerida del mismo corte debe estar aceptada antes de enviar esta
- `trg_rep_reporte_emitido__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_rep_reporte_emitido__firma_congelada`: una emision firmada no cambia de firmantes
- `trg_rep_reporte_emitido__marca_reemplazada`: efecto automático (sin rechazo)
- `trg_rep_reporte_emitido__version`: un reemplazo es del mismo reporte y corte, con la version siguiente
- Además, reglas genéricas: 6 de «Bitácora encadenada», 1 de «Inmutable», 2 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-08:** Indicadores de liquidez sin límite regulatorio para cajas. *En el código:* Obligatorio: el indicador se calcula y se muestra; no bloquea.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioGuardarInstantaneaGerencial` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ReportesEIndicadoresGrpc.cs`, que solo traduce el mensaje y llama a `ServicioGuardarInstantaneaGerencial`, y su registro en `ModuloReportesEIndicadores.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaReportesViewModel` implementa `IPantalla` de U-01 con el permiso `d10.guardar_instantanea_gerencial`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-43, SCRUM-58, SCRUM-105, SCRUM-93
