# SCRUM-145 · CU-D12.8 Atender alertas de cumplimiento

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D12.8 Atender alertas de cumplimiento · módulo D12 Normas y parámetros |
| Actor | Representante legal |
| Sprint · puntos · prioridad | 13 · 2 · Medium |
| Permiso | `d12.atender_alertas_de_cumplimiento` · Representante legal=E · Estación de gerencia y crédito |

## Objetivo

Como representante legal, quiero atender alertas de cumplimiento.

**Resultado esperado:** Alerta CERRADA con su gestión y su justificación.

**Precondición:** Alerta ABIERTA, generada al evaluar las reglas de cumplimiento (CU-D15.6).

**Flujo principal (de la ficha):**

1. El representante legal abre la alerta, asigna al responsable y registra la acción para corregir el incumplimiento.
2. El sistema registra la gestión y pone la alerta en gestión.
3. Cuando el incumplimiento se corrige, el representante legal cierra la alerta con su justificación.
4. El sistema cierra la alerta y conserva su historial.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D12 Normas y parámetros`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D12.8 Atender alertas de cumplimiento`
- Máquina de estados: ES-19 (ES-19 Alerta de cumplimiento)
- Clases: AlertaCumplimiento (páginas: Aplicación · Normas y parámetros | Regulación y límites)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AlertaCumplimiento.cerrar, AlertaCumplimiento.gestionar, ServicioAtenderAlertasDeCumplimiento.cerrarAlertaCumplimiento, ServicioAtenderAlertasDeCumplimiento.gestionarAlertaCumplimiento
- Tablas físicas: `reg_alerta_cumplimiento`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D12/NormasYParametros.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-38)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D12/ServicioAtenderAlertasDeCumplimiento.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/AlertaCumplimiento.cs` · **extiende** (la crea SCRUM-117)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/AlertaCumplimientoRepositorio.cs` (SQL con Dapper de `reg_alerta_cumplimiento`) · **extiende** (la crea SCRUM-117)
- `src/SICAFIN.Servicio/Modulos/D12/NormasYParametrosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Servicio/Modulos/D12/ModuloNormasYParametros.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-38)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/AlertaCumplimientoPruebas.cs` · **extiende** (la crea SCRUM-117)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativa.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-38)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D12/ServicioAtenderAlertasDeCumplimientoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaNormativa`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Control de cumplimiento normativo
- Toda alerta tiene responsable y justificación de cierre

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-145/CA-n")]`.

- **CA-1.** Dado: Alerta ABIERTA, generada al evaluar las reglas de cumplimiento (CU-D15.6). Cuando se completa el flujo principal, entonces: Alerta CERRADA con su gestión y su justificación.
- **CA-2.** Flujo 3a: El incumplimiento persiste en la siguiente evaluación: el sistema mantiene la alerta en gestión y termina.
- **CA-3.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-4.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAtenderAlertasDeCumplimiento` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `NormasYParametrosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAtenderAlertasDeCumplimiento`, y su registro en `ModuloNormasYParametros.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaNormativaViewModel` implementa `IPantalla` de U-01 con el permiso `d12.atender_alertas_de_cumplimiento`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-117, SCRUM-38
