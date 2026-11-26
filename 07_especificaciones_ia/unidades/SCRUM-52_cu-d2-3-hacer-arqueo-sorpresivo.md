# SCRUM-52 · CU-D2.3 Hacer arqueo sorpresivo

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D2.3 Hacer arqueo sorpresivo · módulo D2 Supervisión de caja |
| Actor | Supervisor |
| Sprint · puntos · prioridad | 10 · 2 · Medium |
| Permiso | `d2.hacer_arqueo_sorpresivo` · Supervisor=E · Estación de caja |

## Objetivo

Como supervisor, quiero hacer arqueo sorpresivo.

**Resultado esperado:** Arqueo sorpresivo cerrado con su acta; el turno continúa.

**Precondición:** La caja tiene un turno abierto.

**Flujo principal (de la ficha):**

1. El supervisor elige la caja en operación y registra el conteo sin aviso previo.
2. El sistema crea el arqueo sorpresivo con el saldo del sistema en ese momento y registra cada denominación.
3. El sistema muestra la diferencia.
4. El supervisor registra la justificación del cajero, si hay diferencia, y el acta firmada.
5. El sistema cierra el arqueo con el supervisor como testigo y adjunta el acta; el turno sigue abierto.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D2 Supervisión de caja`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D2.3 Hacer arqueo sorpresivo` · fragmentos: break, loop
- Actividad: AC-01 (AC-01 Abrir y cerrar caja)
- Clases: ArqueoCaja (páginas: Aplicación · Supervisión de caja | Caja y tesorería)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ArqueoCaja.adjuntarActa, ArqueoCaja.cerrar, ArqueoCaja.contar, ServicioHacerArqueoSorpresivo.arquearSorpresivo, ServicioHacerArqueoSorpresivo.cerrarArqueo
- Tablas físicas: `tes_arqueo_caja`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D2/SupervisionDeCaja.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-50)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D2/ServicioHacerArqueoSorpresivo.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/ArqueoCaja.cs` · **extiende** (la crea SCRUM-48)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/ArqueoCajaRepositorio.cs` (SQL con Dapper de `tes_arqueo_caja`) · **extiende** (la crea SCRUM-48)
- `src/SICAFIN.Servicio/Modulos/D2/SupervisionDeCajaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-50)
- `src/SICAFIN.Servicio/Modulos/D2/ModuloSupervisionDeCaja.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-50)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/ArqueoCajaPruebas.cs` · **extiende** (la crea SCRUM-48)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaSupervision.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-50)
- `src/SICAFIN.Escritorio/Pantallas/PantallaSupervisionViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-50)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D2/ServicioHacerArqueoSorpresivoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaSupervision`, en Estación de caja. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Arqueo sorpresivo con testigo distinto del cajero

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-52/CA-n")]`.

- **CA-1.** Dado: La caja tiene un turno abierto. Cuando se completa el flujo principal, entonces: Arqueo sorpresivo cerrado con su acta; el turno continúa.
- **CA-2.** Flujo 5a: Hay diferencia sin justificación: el sistema no cierra el arqueo.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Sin turno ABIERTO del cajero la operación no se registra (registro R-01; la base no lo comprueba).
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_tes_arqueo_caja__testigo_distinto`: el testigo no puede ser el cajero del turno
- `trg_tes_arqueo_caja__testigo_exigido`: la caja exige testigo del arqueo (el sorpresivo siempre lo lleva)
- Además, reglas genéricas: 3 de «Bitácora encadenada», 1 de «Inmutable», 1 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-01:** Turno abierto del cajero solo en las operaciones que reciben o entregan efectivo. *En el código:* Obligatorio en el servicio, solo para las operaciones o las ramas con efectivo. La base no lo comprueba: la prueba de aceptación va en la especificación.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioHacerArqueoSorpresivo` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SupervisionDeCajaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioHacerArqueoSorpresivo`, y su registro en `ModuloSupervisionDeCaja.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaSupervisionViewModel` implementa `IPantalla` de U-01 con el permiso `d2.hacer_arqueo_sorpresivo`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-50, SCRUM-48
