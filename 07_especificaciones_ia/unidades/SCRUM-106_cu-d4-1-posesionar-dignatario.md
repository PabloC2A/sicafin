# SCRUM-106 · CU-D4.1 Posesionar dignatario

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D4.1 Posesionar dignatario · módulo D4 Gobierno |
| Actor | Secretario (secundarios: Órgano de gobierno) |
| Sprint · puntos · prioridad | 5 · 5 · High |
| Permiso | `d4.posesionar_dignatario` · Secretario=E, Oficial de cumplimiento=P, Participantes externos (sin sesión)=Órgano de gobierno · Estación de gerencia y crédito |

## Objetivo

Como secretario, quiero posesionar dignatarios y registrar la designación del oficial de cumplimiento, para formalizar la estructura de gobierno verificando los requisitos vigentes por cargo y grupo.

**Resultado esperado:** Dignatario en funciones; el registro en la SEPS vence en 5 días.

**Precondición:** El socio fue elegido en sesión (CU-D4.3).

**Flujo principal (de la ficha):**

1. El secretario registra la elección: órgano, socio, cargo y fecha de posesión.
2. El sistema verifica los requisitos del cargo según el grupo de la caja (CU-D4.2).
3. El sistema posesiona al dignatario.
4. Si el cargo exige caución, el sistema registra su valor.
5. El sistema emite el acta de posesión.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D4 Gobierno`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D4.1 Posesionar dignatario` · fragmentos: break, opt
- Clases: ArchivoDigital, Dignatario, GrupoCaja, OficialCumplimiento, Organo, VerificadorRequisitosCargo (páginas: Aplicación · Gobierno | Personas, socios y órganos | Prevención de lavado de activos | Regulación y límites | Tipos compartidos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Dignatario.registrarCaucion, Dignatario.verificarRequisito, GrupoCaja.requisitos, OficialCumplimiento.separar, Organo.cesar, Organo.posesionar, ServicioPosesionarDignatario.cesar, ServicioPosesionarDignatario.posesionar, ServicioVerificarRequisitosDelCargo.consultarRequisitos, ServicioVerificarRequisitosDelCargo.verificarRequisito, VerificadorRequisitosCargo.composicionCumple, VerificadorRequisitosCargo.pendientes
- Tablas físicas: `cmp_archivo_digital`, `gob_dignatario`, `gob_organo`, `gob_verificacion_requisito`, `pla_oficial_cumplimiento`, `reg_grupo_caja`, `reg_requisito_cargo`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D4/Gobierno.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-43)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D4/ServicioPosesionarDignatario.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/ArchivoDigital.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Dignatario.cs` · **extiende** (la crea SCRUM-107)
- `src/SICAFIN.Dominio/RegulacionYLimites/GrupoCaja.cs` · **extiende** (la crea SCRUM-107)
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/OficialCumplimiento.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Organo.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/VerificadorRequisitosCargo.cs` · **extiende** (la crea SCRUM-107)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/ArchivoDigitalRepositorio.cs` (SQL con Dapper de `cmp_archivo_digital`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/DignatarioRepositorio.cs` (SQL con Dapper de `gob_dignatario`) · **extiende** (la crea SCRUM-107)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/GrupoCajaRepositorio.cs` (SQL con Dapper de `reg_grupo_caja`) · **extiende** (la crea SCRUM-107)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/OficialCumplimientoRepositorio.cs` (SQL con Dapper de `pla_oficial_cumplimiento`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/OrganoRepositorio.cs` (SQL con Dapper de `gob_organo`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D4/GobiernoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Servicio/Modulos/D4/ModuloGobierno.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-43)
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/ArchivoDigitalPruebas.cs` · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/DignatarioPruebas.cs` · **extiende** (la crea SCRUM-107)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/GrupoCajaPruebas.cs` · **extiende** (la crea SCRUM-107)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/OficialCumplimientoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/OrganoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/VerificadorRequisitosCargoPruebas.cs` · **extiende** (la crea SCRUM-107)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaGobierno.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Escritorio/Pantallas/PantallaGobiernoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-43)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D4/ServicioPosesionarDignatarioPruebas.cs` · **crea**

## Interfaz afectada

`PantallaGobierno`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- SEPS-2025-0148 Arts. 49 a 55: requisitos por cargo y grupo
- `SEPS-2025-0174` Arts. 20 num. 5, 21 num. 4, 24 num. 4, 25 inc. 3, 26 y 32 + `JPRF-T-2025-0158` Art. 27 (`DEC-87`, `DEC-90`, `DEC-93`, `DEC-94`): el Órgano Directivo designa y reemplaza al oficial de cumplimiento (sin suplente formal en V1 para grupos 1 y 2). Ante ausencia definitiva, registra los hechos con constancia en `pla_oficial_cumplimiento`: fecha de separación (`fecha_separacion`), dos avisos con fecha y archivo a la SEPS (`fecha_aviso_salida_seps`, `archivo_aviso_salida_seps_id`) y a la UAFE (`fecha_aviso_salida_uafe`, `archivo_aviso_salida_uafe_id`) con recordatorio a **`PLAZO_AVISO_SALIDA_OC`** (`3` días término, `0158` Art. 27), y designación/registro del reemplazo con recordatorio a **`PLAZO_DESIGNACION_OC`** (`30` días término, `0174` Art. 25 inc. 3). Asimismo registra la vigencia de calificación SEPS (**`VIGENCIA_CALIFICACION_OC`** = `24` meses, Art. 26) y la fecha de verificación anual de impedimentos (`fecha_verificacion_impedimentos`, Arts. 21 num. 4 y 32) como constancias clase B sin bloqueos por horas de capacitación ni composición del Comité. Como control operativo del sistema, mantiene un único oficial titular vigente en `pla_oficial_cumplimiento`.

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-106/CA-n")]`.

- **CA-1.** Dado: El socio fue elegido en sesión (CU-D4.3). Cuando se completa el flujo principal, entonces: Dignatario en funciones; el registro en la SEPS vence en 5 días.
- **CA-2.** Flujo 1a: Un dignatario cesa: el secretario registra la fecha de cese y termina.
- **CA-3.** Flujo 1b: Es la primera elección del órgano: el sistema registra el órgano con su tipo.
- **CA-4.** Flujo 2a: Falta un requisito: el sistema no posesiona, lista los pendientes y termina.
- **CA-5.** Flujo 3a: El cargo es el de oficial de cumplimiento: el secretario registra la designación con la resolución del órgano, la modalidad, la calidad, la calificación de la SEPS y el código UAFE; el sistema registra la separación del oficial anterior con su fecha y deja al designado como oficial vigente, que recibe las alertas.
- **CA-6.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-7.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-8.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_gob_verificacion_requisito__cargo`: el requisito no corresponde al cargo del dignatario o no esta vigente a la fecha
- `trg_pla_oficial_cumplimiento__uno_vigente`: registre antes la separación del oficial vigente; regla operativa del sistema de un único oficial titular vigente en `pla_oficial_cumplimiento`
- Además, reglas genéricas: 21 de «Bitácora encadenada», 1 de «Cierre de vigencia», 2 de «Inmutable», 4 de «Sin borrado», 1 de «Versión inmutable», 1 de «Vigencias sin solape».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioPosesionarDignatario` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `GobiernoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioPosesionarDignatario`, y su registro en `ModuloGobierno.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaGobiernoViewModel` implementa `IPantalla` de U-01 con el permiso `d4.posesionar_dignatario`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-43, SCRUM-107, SCRUM-44, SCRUM-40
