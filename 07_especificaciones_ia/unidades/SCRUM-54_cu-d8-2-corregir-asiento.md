# SCRUM-54 · CU-D8.2 Corregir asiento

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D8.2 Corregir asiento · módulo D8 Contabilidad y cierre |
| Actor | Contador |
| Sprint · puntos · prioridad | 6 · 3 · High |
| Permiso | `d8.corregir_asiento` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero corregir asiento.

**Resultado esperado:** Borrador ANULADO, o asiento aprobado compensado por su reverso aprobado.

**Precondición:** Asiento registrado.

**Flujo principal (de la ficha):**

1. El contador elige el asiento y registra el motivo de la corrección.
2. Si el asiento está en borrador, el sistema lo anula; si está aprobado, crea el asiento inverso en el período abierto.
3. El sistema muestra la corrección.
4. Para un reverso, un contador distinto del que lo elaboró lo aprueba.
5. El sistema registra la aprobación del reverso.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D8 Contabilidad y cierre`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D8.2 Corregir asiento` · fragmentos: alt
- Máquina de estados: ES-07 (ES-07 Asiento contable)
- Actividad: AC-03 (AC-03 Cerrar el mes)
- Clases: AsientoContable (páginas: Aplicación · Contabilidad y cierre | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.anular, AsientoContable.aprobar, AsientoContable.revertir, ServicioCorregirAsiento.aprobarAsiento, ServicioCorregirAsiento.corregirAsiento
- Tablas físicas: `con_asiento_contable`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D8/ContabilidadYCierre.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-37)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D8/ServicioCorregirAsiento.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D8/ContabilidadYCierreGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Servicio/Modulos/D8/ModuloContabilidadYCierre.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidad.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidadViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D8/ServicioCorregirAsientoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaContabilidad`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Un borrador se anula; un asiento aprobado se corrige con su reverso
- El que aprueba no es el que elabora

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-54/CA-n")]`.

- **CA-1.** Dado: Asiento registrado. Cuando se completa el flujo principal, entonces: Borrador ANULADO, o asiento aprobado compensado por su reverso aprobado.
- **CA-2.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-3.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-4.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_con_asiento_contable__reverso_de_aprobado`: solo se revierte un asiento aprobado
- `trg_con_asiento_contable__reverso_espejo`: el reverso debe tener las mismas cuentas y valores del original en sentido contrario
- Además, reglas genéricas: 3 de «Bitácora encadenada», 1 de «Inmutable», 1 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCorregirAsiento` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ContabilidadYCierreGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCorregirAsiento`, y su registro en `ModuloContabilidadYCierre.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaContabilidadViewModel` implementa `IPantalla` de U-01 con el permiso `d8.corregir_asiento`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-37, SCRUM-46
