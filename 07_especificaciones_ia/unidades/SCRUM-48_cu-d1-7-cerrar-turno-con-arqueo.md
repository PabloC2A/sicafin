# SCRUM-48 · CU-D1.7 Cerrar turno con arqueo

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D1.7 Cerrar turno con arqueo · módulo D1 Ventanilla |
| Actor | Cajero (secundarios: Supervisor) |
| Sprint · puntos · prioridad | 6 · 5 · Highest |
| Permiso | `d1.cerrar_turno_con_arqueo` · Cajero=E, Supervisor=P · Estación de caja |

## Objetivo

Como cajero, quiero cerrar turno con arqueo.

**Resultado esperado:** Turno CERRADO con su arqueo y acta; una diferencia queda pendiente de regularizar (CU-D8.1).

**Precondición:** Turno abierto.

**Flujo principal (de la ficha):**

1. El cajero registra el conteo del efectivo por denominación.
2. El sistema crea el arqueo de cierre con el saldo del sistema y registra cada denominación.
3. El sistema muestra la diferencia entre el conteo y el saldo del sistema.
4. El cajero registra la justificación si hay diferencia y el acta firmada; cuando la caja exige testigo, el supervisor confirma el arqueo.
5. El sistema cierra el arqueo con el testigo y adjunta el acta.
6. El sistema cierra el turno.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D1 Ventanilla`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D1.7 Cerrar turno con arqueo` · fragmentos: break, loop
- Máquina de estados: ES-06 (ES-06 Turno de caja)
- Actividad: AC-01 (AC-01 Abrir y cerrar caja)
- Escenarios de arquitectura: SC-2, SC-4
- Clases: ArqueoCaja, TurnoCaja (páginas: Aplicación · Ventanilla | Caja y tesorería)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ArqueoCaja.adjuntarActa, ArqueoCaja.cerrar, ArqueoCaja.contar, ServicioCerrarTurnoConArqueo.arquear, ServicioCerrarTurnoConArqueo.cerrarArqueo, TurnoCaja.cerrar
- Tablas físicas: `tes_arqueo_caja`, `tes_turno_caja`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D1/Ventanilla.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-45)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D1/ServicioCerrarTurnoConArqueo.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/ArqueoCaja.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/TurnoCaja.cs` · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/ArqueoCajaRepositorio.cs` (SQL con Dapper de `tes_arqueo_caja`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TurnoCajaRepositorio.cs` (SQL con Dapper de `tes_turno_caja`) · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Servicio/Modulos/D1/VentanillaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Servicio/Modulos/D1/ModuloVentanilla.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-45)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/ArqueoCajaPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TurnoCajaPruebas.cs` · **extiende** (la crea SCRUM-45)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaVentanilla.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Escritorio/Pantallas/PantallaVentanillaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-45)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D1/ServicioCerrarTurnoConArqueoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaVentanilla`, en Estación de caja. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- El testigo es distinto del cajero cuando la caja lo exige (parámetro de la institución); si no lo exige, el cierre queda registrado como excepción
- Faltante o sobrante con justificación

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-48/CA-n")]`.

- **CA-1.** Dado: Turno abierto. Cuando se completa el flujo principal, entonces: Turno CERRADO con su arqueo y acta; una diferencia queda pendiente de regularizar (CU-D8.1).
- **CA-2.** Flujo 5a: La caja exige testigo y el testigo es el mismo cajero, o falta la justificación de una diferencia: el sistema no cierra y termina.
- **CA-3.** Flujo 5b: La caja no exige testigo: el sistema cierra el arqueo y registra la excepción con el usuario, la fecha y la justificación.
- **CA-4.** Físico = Σ denominación × cantidad; diferencia = físico − saldo del sistema. Ejemplo: 3 × USD 100 + 5 × USD 20 + 7 × USD 1 = USD 407 contra USD 410 en el sistema → faltante de USD 3, que exige justificación (SAC2020 2.4 n.º 37).
- **CA-5.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-6.** Sin turno ABIERTO del cajero la operación no se registra (registro R-01; la base no lo comprueba).
- **CA-7.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-8.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_tes_arqueo_caja__testigo_distinto`: el testigo no puede ser el cajero del turno
- `trg_tes_arqueo_caja__testigo_exigido`: la caja exige testigo del arqueo (el sorpresivo siempre lo lleva)
- Además, reglas genéricas: 6 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-01:** Turno abierto del cajero solo en las operaciones que reciben o entregan efectivo. *En el código:* Obligatorio en el servicio, solo para las operaciones o las ramas con efectivo. La base no lo comprueba: la prueba de aceptación va en la especificación.
- **R-04:** Un turno abierto por caja y por cajero. *En el código:* Obligatorio; la base también lo comprueba.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCerrarTurnoConArqueo` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `VentanillaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCerrarTurnoConArqueo`, y su registro en `ModuloVentanilla.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaVentanillaViewModel` implementa `IPantalla` de U-01 con el permiso `d1.cerrar_turno_con_arqueo`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-45, SCRUM-46
