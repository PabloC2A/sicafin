# SCRUM-79 · CU-D11.4 Generar RESU y registrar su envío manual

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D11.4 Generar RESU y registrar su envío manual · módulo D11 Prevención de lavado |
| Actor | Oficial de cumplimiento |
| Sprint · puntos · prioridad | 13 · 5 · High |
| Permiso | `d11.generar_resu_y_registrar_su_envio_manual` · Oficial de cumplimiento=E · Estación de gerencia y crédito |

## Objetivo

Como oficial de cumplimiento, quiero generar el RESU y registrar que lo subí a mano al portal de la UAFE.

**Resultado esperado:** RESU generado y subida manual registrada dentro del plazo vigente definido por `DIA_LIMITE_RESU` en `reg_parametro_normativo` (`v_reg_parametro_vigente`, unidad `DIA_DEL_MES`, Ley de Lavado Art. 58), o constancia `NO RESU` de que no hubo operaciones dentro del término vigente definido por `DIA_LIMITE_NO_REPORTE` (`DIAS_TERMINO`, Art. 59).

**Precondición:** Mes cerrado.

**Flujo principal (de la ficha):**

1. El oficial genera el RESU del mes anterior.
2. El sistema acumula las operaciones y transacciones de cada socio, en efectivo o no, en la ventana `DIAS_ACUMULADO_UMBRAL` hasta el cierre del mes y las compara con `UMBRAL_RESU`, leídos de `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`).
3. El sistema genera la emisión con un renglón por operación, la cuadra y la valida.
4. El sistema muestra el RESU listo y permite descargar el archivo.
5. El oficial sube el archivo al portal de la UAFE, fuera del sistema, y registra la fecha de subida y el número de acuse.
6. El sistema registra la subida y el acuse.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D11 Prevención de lavado`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D11.4 Generar RESU y registrar su envío manual` · fragmentos: break, loop, opt
- Máquina de estados: ES-09 (ES-09 Reporte emitido)
- Clases: GeneradorResu, MotorPla, ReporteEmitido (páginas: Aplicación · Prevención de lavado | Prevención de lavado de activos | Reportes e indicadores)
- Operaciones que debe tener el código, con la firma del diagrama de clases: GeneradorResu.cuadrar, GeneradorResu.generar, IParametrosVigentes.umbralResu, MotorPla.acumularResu, ReporteEmitido.reemplazar, ReporteEmitido.registrarAcuse, ReporteEmitido.registrarEnvio, ReporteEmitido.validar, ServicioGenerarRESUYRegistrarSuEnvioManual.generarResu, ServicioGenerarRESUYRegistrarSuEnvioManual.registrarEnvioResu
- Tablas físicas: `rep_reporte_emitido`, `rep_reporte_emitido_linea`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D11/PrevencionDeLavado.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-44)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D11/ServicioGenerarRESUYRegistrarSuEnvioManual.cs` · **crea**
- `src/SICAFIN.Dominio/ReportesEIndicadores/GeneradorResu.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/MotorPla.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/ReportesEIndicadores/ReporteEmitido.cs` · **extiende** (la crea SCRUM-93)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ReportesEIndicadores/ReporteEmitidoRepositorio.cs` (SQL con Dapper de `rep_reporte_emitido`) · **extiende** (la crea SCRUM-93)
- `src/SICAFIN.Servicio/Modulos/D11/PrevencionDeLavadoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Servicio/Modulos/D11/ModuloPrevencionDeLavado.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-44)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/GeneradorResuPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/MotorPlaPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/ReporteEmitidoPruebas.cs` · **extiende** (la crea SCRUM-93)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimiento.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimientoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-44)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D11/ServicioGenerarRESUYRegistrarSuEnvioManualPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCumplimiento`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Ley de Lavado Art. 58 y Reglamento Art. 19 b: `RESU` dentro del plazo vigente `DIA_LIMITE_RESU` (unidad `DIA_DEL_MES`) por operaciones individuales o múltiples (efectivo o no) de una misma persona en la ventana `DIAS_ACUMULADO_UMBRAL` desde `UMBRAL_RESU`, leídos de `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`), sin plazos ni umbrales fijos en el código
- Ley de Lavado Art. 59: constancia `NO RESU` de no existencia de operaciones dentro del término vigente `DIA_LIMITE_NO_REPORTE` (unidad `DIAS_TERMINO`), leído de `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`), sin plazo fijo en el código
- Como el sistema rechaza las operaciones que llevarían el saldo o los movimientos de un socio al umbral (JPRF Art. 316 num. 6), lo normal es la constancia `NO RESU`
- Si el portal devuelve ERROR, hay 3 días para corregir y volver a subir (Reglamento Art. 22)
- El sistema no se conecta a la UAFE: el oficial sube el archivo al portal

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-79/CA-n")]`.

- **CA-1.** Dado: Mes cerrado. Cuando se completa el flujo principal, entonces: RESU generado y subida manual registrada dentro del plazo vigente definido por `DIA_LIMITE_RESU` en `reg_parametro_normativo` (`v_reg_parametro_vigente`, unidad `DIA_DEL_MES`, Ley de Lavado Art. 58), o constancia `NO RESU` de no existencia de operaciones dentro del término vigente definido por `DIA_LIMITE_NO_REPORTE` (`DIAS_TERMINO`, Art. 59).
- **CA-2.** Umbral: operaciones y transacciones individuales o en conjunto, de una misma persona dentro de la ventana vigente `DIAS_ACUMULADO_UMBRAL`, iguales o superiores a `UMBRAL_RESU` vigente en `reg_parametro_normativo` (`v_reg_parametro_vigente`; Ley de Lavado Art. 4 lit. c; Reglamento Art. 19 b). Incluye transferencias electrónicas; no se limita al efectivo.
- **CA-3.** Flujo 2a: Ningún socio llega a `UMBRAL_RESU`: el sistema registra la constancia `NO RESU` de que no hubo operaciones dentro del término vigente `DIA_LIMITE_NO_REPORTE` (unidad `DIAS_TERMINO`, Ley de Lavado Art. 59) y termina. Como el sistema rechaza las operaciones que llevarían el saldo o los movimientos de un socio al umbral (JPRF Art. 316 num. 6), este es el resultado normal.
- **CA-4.** Flujo 5a: El portal rechaza el archivo: el oficial registra el rechazo con sus errores y genera una emisión que reemplaza a la anterior. Si el portal muestra ERROR, hay `PLAZO_CORRECCION_VALIDACION_UAFE` (3 días término) para corregir y volver a subir; si no se corrige, el reporte se tiene por no presentado (Ley de Lavado Art. 81 n) y o); Reglamento Art. 22). El sistema muestra ese vencimiento.
- **CA-5.** Si el último día cae en sábado, domingo o feriado, pasa al siguiente día hábil; la subida en línea vale hasta las 23h59 del último día (Reglamento Art. 19).
- **CA-6.** El sistema no envía ningún dato a la UAFE.
- **CA-7.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-8.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-9.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-10.** Cambiar `DIA_LIMITE_RESU`, `DIA_LIMITE_NO_REPORTE`, `UMBRAL_RESU` o `DIAS_ACUMULADO_UMBRAL` en `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`, cerrando `vigente_hasta` e insertando una nueva versión vigente) cambia inmediatamente las fechas límite y el umbral de generación sin tocar el código fuente.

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
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioGenerarRESUYRegistrarSuEnvioManual` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `PrevencionDeLavadoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioGenerarRESUYRegistrarSuEnvioManual`, y su registro en `ModuloPrevencionDeLavado.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCumplimientoViewModel` implementa `IPantalla` de U-01 con el permiso `d11.generar_resu_y_registrar_su_envio_manual`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-44, SCRUM-84, SCRUM-93, SCRUM-46
