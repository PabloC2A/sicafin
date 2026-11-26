# SCRUM-89 · CU-D11.6 Mantener listas, factores y señales de alerta

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D11.6 Mantener listas, factores y señales de alerta · módulo D11 Prevención de lavado |
| Actor | Oficial de cumplimiento |
| Sprint · puntos · prioridad | 5 · 2 · High |
| Permiso | `d11.mantener_listas_factores_y_senales_de_alerta` · Oficial de cumplimiento=E · Estación de gerencia y crédito |

## Objetivo

Como oficial de cumplimiento, quiero mantener listas, factores y señales de alerta.

**Resultado esperado:** Lista, factor o señal vigente.

**Precondición:** —

**Flujo principal (de la ficha):**

1. El oficial elige qué mantiene: una lista de control, un factor de la matriz de riesgo o una señal de alerta.
2. El sistema registra el elemento.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D11 Prevención de lavado`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D11.6 Mantener listas, factores y señales de alerta` · fragmentos: alt
- Clases: FactorRiesgo, ListaControl, SenalAlerta (páginas: Aplicación · Prevención de lavado | Prevención de lavado de activos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ServicioMantenerListasFactoresYSenalesDeAlerta.mantener
- Tablas físicas: `pla_factor_riesgo`, `pla_lista_control`, `pla_senal_alerta`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D11/PrevencionDeLavado.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-44)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D11/ServicioMantenerListasFactoresYSenalesDeAlerta.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/FactorRiesgo.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/ListaControl.cs` · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/SenalAlerta.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/FactorRiesgoRepositorio.cs` (SQL con Dapper de `pla_factor_riesgo`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/ListaControlRepositorio.cs` (SQL con Dapper de `pla_lista_control`) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/SenalAlertaRepositorio.cs` (SQL con Dapper de `pla_senal_alerta`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D11/PrevencionDeLavadoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Servicio/Modulos/D11/ModuloPrevencionDeLavado.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-44)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/FactorRiesgoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/ListaControlPruebas.cs` · **extiende** (la crea SCRUM-44)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/SenalAlertaPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimiento.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimientoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-44)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D11/ServicioMantenerListasFactoresYSenalesDeAlertaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCumplimiento`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- SEPS-2025-0174: matriz de riesgo y señales de alerta

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-89/CA-n")]`.

- **CA-1.** Cuando se completa el flujo principal, entonces: Lista, factor o señal vigente.
- **CA-2.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 9 de «Bitácora encadenada», 3 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioMantenerListasFactoresYSenalesDeAlerta` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `PrevencionDeLavadoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioMantenerListasFactoresYSenalesDeAlerta`, y su registro en `ModuloPrevencionDeLavado.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCumplimientoViewModel` implementa `IPantalla` de U-01 con el permiso `d11.mantener_listas_factores_y_senales_de_alerta`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-44
