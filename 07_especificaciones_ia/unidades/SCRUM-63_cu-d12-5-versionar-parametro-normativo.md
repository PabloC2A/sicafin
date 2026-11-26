# SCRUM-63 · CU-D12.5 Versionar parámetro normativo

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D12.5 Versionar parámetro normativo · módulo D12 Normas y parámetros |
| Actor | Representante legal |
| Sprint · puntos · prioridad | 7 · 3 · Medium |
| Permiso | `d12.versionar_parametro_normativo` · Representante legal=E · Estación de gerencia y crédito |

## Objetivo

Como representante legal, quiero versionar parámetro normativo.

**Resultado esperado:** Nuevo valor vigente desde su fecha; el anterior conserva su vigencia.

**Precondición:** Norma publicada.

**Flujo principal (de la ficha):**

1. El representante elige el parámetro (valor normativo, tasa máxima, medida de alivio o requisito de cargo) y registra el nuevo valor con su vigencia y su norma.
2. El sistema registra el nuevo valor sin sobrescribir el anterior y valida que no contradiga una norma superior.
3. El sistema muestra la vigencia.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D12 Normas y parámetros`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D12.5 Versionar parámetro normativo` · fragmentos: alt, break
- Clases: Feriado, MedidaAlivio, ParametroNormativo, RequisitoCargo, SegmentoCredito (páginas: Modelo completo | Aplicación · Normas y parámetros | Crédito y cobranza | Originación de crédito | Regulación y límites)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ParametroNormativo.nuevaVersion, SegmentoCredito.fijarTasaMaxima, ServicioVersionarParametroNormativo.versionar
- Tablas físicas: `cre_medida_alivio`, `cre_segmento_credito`, `reg_feriado`, `reg_parametro_normativo`, `reg_requisito_cargo`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D12/NormasYParametros.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-38)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D12/ServicioVersionarParametroNormativo.cs` · **crea**
- `src/SICAFIN.Dominio/CreditoYCobranza/MedidaAlivio.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/Feriado.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/ParametroNormativo.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/RequisitoCargo.cs` · **crea**
- `src/SICAFIN.Dominio/OriginacionDeCredito/SegmentoCredito.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/MedidaAlivioRepositorio.cs` (SQL con Dapper de `cre_medida_alivio`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/FeriadoRepositorio.cs` (SQL con Dapper de `reg_feriado`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/ParametroNormativoRepositorio.cs` (SQL con Dapper de `reg_parametro_normativo`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/RequisitoCargoRepositorio.cs` (SQL con Dapper de `reg_requisito_cargo`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/SegmentoCreditoRepositorio.cs` (SQL con Dapper de `cre_segmento_credito`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D12/NormasYParametrosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Servicio/Modulos/D12/ModuloNormasYParametros.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-38)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/MedidaAlivioPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/FeriadoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/ParametroNormativoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/RequisitoCargoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/SegmentoCreditoPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativa.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-38)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D12/ServicioVersionarParametroNormativoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaNormativa`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Constitución Art. 425: jerarquía normativa
- Un parámetro nunca se sobrescribe
- Un artículo derogado no fundamenta un parámetro (DEC-65)
- Calendario de feriados de la caja: Código del Trabajo Art. 65 y ley reformatoria RO S 906 de 20/12/2016 (DEC-92)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-63/CA-n")]`.

- **CA-1.** Dado: Norma publicada. Cuando se completa el flujo principal, entonces: Nuevo valor vigente desde su fecha; el anterior conserva su vigencia.
- **CA-2.** Flujo 2a: El valor contradice una norma superior: el sistema registra la validación y no lo deja vigente.
- **CA-3.** Flujo 2b: El artículo que fundamenta el valor está derogado: el sistema rechaza la versión y termina.
- **CA-4.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-7.** Calendario de feriados (DEC-92): el representante legal registra, corrige o da de baja un feriado nacional o local con su fecha de descanso efectiva y su vigencia. Dar de baja fija `vigente_hasta`; nada se borra. Cada cambio queda en la bitácora.
- **CA-8.** Un cambio en el calendario rige para los plazos que se calculen después; no altera suplencias ni plazos ya registrados.
- **CA-9.** Desde el 1 de diciembre, si el calendario no tiene feriados del año siguiente, la pantalla muestra un aviso que no bloquea la operación.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_reg_parametro_normativo__articulo_vigente`: el articulo que lo fundamenta esta derogado (DEC-65)
- Además, reglas genéricas: 12 de «Bitácora encadenada», 2 de «Cierre de vigencia», 4 de «Sin borrado», 2 de «Versión inmutable», 2 de «Vigencias sin solape».

## Restricciones técnicas y normativas

- **N-07:** MESES_INACTIVIDAD_CUENTA (valor de arranque 12). *En el código:* Obligatorio: leer el plazo del parámetro vigente; ninguna prueba de aceptación fija el 12.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioVersionarParametroNormativo` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `NormasYParametrosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioVersionarParametroNormativo`, y su registro en `ModuloNormasYParametros.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaNormativaViewModel` implementa `IPantalla` de U-01 con el permiso `d12.versionar_parametro_normativo`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-38
