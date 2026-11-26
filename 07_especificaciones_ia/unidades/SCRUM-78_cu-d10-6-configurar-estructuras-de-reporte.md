# SCRUM-78 · CU-D10.6 Configurar estructuras de reporte

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D10.6 Configurar estructuras de reporte · módulo D10 Reportes e indicadores |
| Actor | Contador (secundarios: SEPS) |
| Sprint · puntos · prioridad | 12 · 3 · Medium |
| Permiso | `d10.configurar_estructuras_de_reporte` · Contador=E, Participantes externos (sin sesión)=SEPS · Estación de contabilidad |

## Objetivo

Como contador, quiero configurar estructuras de reporte.

**Resultado esperado:** Estructura vigente con sus campos y reglas de cuadre.

**Precondición:** Manual técnico publicado por el ente.

**Flujo principal (de la ficha):**

1. El contador registra la estructura según el manual técnico vigente del ente: código, versión, formato, campos y estructura requerida.
2. El sistema registra la estructura con sus campos.
3. El sistema registra cada regla de cuadre contra las cuentas contables.
4. El sistema confirma la configuración.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D10 Reportes e indicadores`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D10.6 Configurar estructuras de reporte` · fragmentos: loop
- Clases: EstructuraReporte, ReglaCuadre (páginas: Aplicación · Reportes e indicadores | Reportes e indicadores)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ServicioConfigurarEstructurasDeReporte.configurarEstructura
- Tablas físicas: `rep_estructura_reporte`, `rep_regla_cuadre`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D10/ReportesEIndicadores.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-58)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D10/ServicioConfigurarEstructurasDeReporte.cs` · **crea**
- `src/SICAFIN.Dominio/ReportesEIndicadores/EstructuraReporte.cs` · **crea**
- `src/SICAFIN.Dominio/ReportesEIndicadores/ReglaCuadre.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ReportesEIndicadores/EstructuraReporteRepositorio.cs` (SQL con Dapper de `rep_estructura_reporte`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ReportesEIndicadores/ReglaCuadreRepositorio.cs` (SQL con Dapper de `rep_regla_cuadre`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D10/ReportesEIndicadoresGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Servicio/Modulos/D10/ModuloReportesEIndicadores.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-58)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/EstructuraReportePruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/ReglaCuadrePruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaReportes.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Escritorio/Pantallas/PantallaReportesViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D10/ServicioConfigurarEstructurasDeReportePruebas.cs` · **crea**

## Interfaz afectada

`PantallaReportes`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Manuales técnicos de la SEPS y la UAFE

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-78/CA-n")]`.

- **CA-1.** Dado: Manual técnico publicado por el ente. Cuando se completa el flujo principal, entonces: Estructura vigente con sus campos y reglas de cuadre.
- **CA-2.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 6 de «Bitácora encadenada», 1 de «Cierre de vigencia», 2 de «Sin borrado», 1 de «Versión inmutable», 1 de «Vigencias sin solape».

## Restricciones técnicas y normativas

- **N-05:** Estructuras de reporte del segmento 5 aplicadas por integración. *En el código:* Obligatorio: estructuras como datos versionados con aplicabilidad INTEGRACION; un cambio de la SEPS es una versión nueva.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioConfigurarEstructurasDeReporte` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ReportesEIndicadoresGrpc.cs`, que solo traduce el mensaje y llama a `ServicioConfigurarEstructurasDeReporte`, y su registro en `ModuloReportesEIndicadores.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaReportesViewModel` implementa `IPantalla` de U-01 con el permiso `d10.configurar_estructuras_de_reporte`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-58
