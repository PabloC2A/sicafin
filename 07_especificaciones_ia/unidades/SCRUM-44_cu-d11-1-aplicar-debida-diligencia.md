# SCRUM-44 · CU-D11.1 Aplicar debida diligencia

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D11.1 Aplicar debida diligencia · módulo D11 Prevención de lavado |
| Actor | Oficial de cumplimiento |
| Sprint · puntos · prioridad | 4 · 5 · High |
| Permiso | `d11.aplicar_debida_diligencia` · Oficial de cumplimiento=E · Estación de gerencia y crédito |

## Objetivo

Como oficial de cumplimiento, quiero aplicar debida diligencia.

**Resultado esperado:** Diligencia hecha y perfil de riesgo calculado; la persona puede vincularse.

**Precondición:** Persona registrada (CU-D3.1).

**Flujo principal (de la ficha):**

1. El oficial elige la persona, su rol (socio, dignatario, empleado o proveedor) y el tipo de diligencia.
2. Si la persona aún no es contraparte con ese rol, el sistema la registra.
3. El sistema consulta las listas de control.
4. El sistema inicia la diligencia simplificada o reforzada.
5. El sistema muestra las coincidencias y el formulario a completar.
6. El oficial registra el formulario conozca a su contraparte, con la actividad económica, los ingresos y el origen de los fondos, y, si es persona expuesta políticamente, su declaración.
7. El sistema registra el formulario y la declaración PEP.
8. El sistema calcula el perfil de riesgo de la contraparte y lo muestra.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D11 Prevención de lavado`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D11.1 Aplicar debida diligencia` · fragmentos: break, opt
- Clases: Contraparte, DeclaracionPep, ListaControl (páginas: Aplicación · Prevención de lavado | Prevención de lavado de activos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Contraparte.actualizarConozca, Contraparte.declararPep, Contraparte.iniciarDiligencia, Contraparte.perfilar, ListaControl.consultar, ServicioAplicarDebidaDiligencia.iniciarDiligencia, ServicioAplicarDebidaDiligencia.registrarConozca
- Tablas físicas: `pla_consulta_lista`, `pla_contraparte`, `pla_debida_diligencia`, `pla_declaracion_pep`, `pla_formulario_conozca`, `pla_lista_control`, `pla_perfil_riesgo`, `pla_perfil_riesgo_detalle`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general).

**Software Architect**

- `src/SICAFIN.Contratos/D11/PrevencionDeLavado.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D11/ServicioAplicarDebidaDiligencia.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/Contraparte.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/DeclaracionPep.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/ListaControl.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/ContraparteRepositorio.cs` (SQL con Dapper de `pla_contraparte` e incluye `pla_consulta_lista`, `pla_debida_diligencia`, `pla_formulario_conozca`, `pla_perfil_riesgo` y `pla_perfil_riesgo_detalle` como parte del agregado) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/DeclaracionPepRepositorio.cs` (SQL con Dapper de `pla_declaracion_pep`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/ListaControlRepositorio.cs` (SQL con Dapper de `pla_lista_control`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D11/PrevencionDeLavadoGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D11/ModuloPrevencionDeLavado.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/ContrapartePruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/DeclaracionPepPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/ListaControlPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimiento.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimientoViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D11/ServicioAplicarDebidaDiligenciaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCumplimiento`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- `SEPS-2025-0174` Arts. 40 y 47 (`DEC-94`): tres niveles de riesgo (`BAJO`, `MEDIO`, `ALTO`) y dos tipos de debida diligencia (`BAJO` → `SIMPLIFICADA`; `MEDIO` y `ALTO` → `REFORZADA`; no existe diligencia «estándar»; la simplificada no procede ante sospecha).
- `JPRF-T-2025-0158` Art. 36 num. 9 (`MAX_MESES_ACTUALIZACION_CONTRAPARTE` = `12` meses en `reg_parametro_normativo`): la periodicidad de actualización de la contraparte (`pla_contraparte.frecuencia_actualizacion_meses`) se acota entre `1` y `12` meses (por defecto `12`, configurable por la caja dentro de ese rango).
- Declaración PEP y perfil que reúne actividad económica, ingresos, origen de los fondos, condición PEP y nivel de riesgo.

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-44/CA-n")]`.

- **CA-1.** Dado: Persona registrada (CU-D3.1). Cuando se completa el flujo principal, entonces: Diligencia hecha y perfil de riesgo calculado; la persona puede vincularse.
- **CA-2.** Flujo 3a: Hay coincidencia en listas: el sistema suspende la diligencia, avisa al oficial y termina.
- **CA-3.** El formulario **conozca a su contraparte** (`pla_formulario_conozca` / KYC) registra la actividad económica con código CIIU, ingresos mensuales y origen lícito de los fondos, consulta listas de control (`pla_consulta_lista`), exige declaración PEP (`pla_declaracion_pep`) cuando la contraparte o su cónyuge/pariente/asociado tiene condición PEP, registra la diligencia (`pla_debida_diligencia`) y asigna el perfil de riesgo con su desglose (`pla_perfil_riesgo`, `pla_perfil_riesgo_detalle`; UR-36).
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 18 de «Bitácora encadenada», 1 de «Corte congelado», 2 de «Inmutable», 5 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAplicarDebidaDiligencia` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `PrevencionDeLavadoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAplicarDebidaDiligencia`, y su registro en `ModuloPrevencionDeLavado.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCumplimientoViewModel` implementa `IPantalla` de U-01 con el permiso `d11.aplicar_debida_diligencia`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-39
