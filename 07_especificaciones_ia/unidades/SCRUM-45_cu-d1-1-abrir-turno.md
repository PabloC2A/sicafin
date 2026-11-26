# SCRUM-45 · CU-D1.1 Abrir turno

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D1.1 Abrir turno · módulo D1 Ventanilla |
| Actor | Cajero |
| Sprint · puntos · prioridad | 4 · 2 · Highest |
| Permiso | `d1.abrir_turno` · Cajero=E · Estación de caja |

## Objetivo

Como cajero, quiero abrir turno.

**Resultado esperado:** Turno ABIERTO a nombre del cajero, con su saldo inicial.

**Precondición:** El cajero inició sesión (CU-D13.1).

**Flujo principal (de la ficha):**

1. El cajero elige su caja y declara el efectivo inicial.
2. El sistema verifica que la caja no tenga otro turno abierto y que el cajero no tenga un turno abierto en otra caja.
3. El sistema abre el turno a nombre del cajero con el saldo inicial.
4. El sistema muestra el turno abierto.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D1 Ventanilla`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D1.1 Abrir turno` · fragmentos: break
- Máquina de estados: ES-06 (ES-06 Turno de caja)
- Actividad: AC-01 (AC-01 Abrir y cerrar caja)
- Clases: Caja, TurnoCaja (páginas: Aplicación · Ventanilla | Caja y tesorería)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Caja.abrirTurno, ServicioAbrirTurno.abrirTurno
- Tablas físicas: `tes_caja`, `tes_turno_caja`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D1/Ventanilla.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D1/ServicioAbrirTurno.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/Caja.cs` · **extiende** (la crea SCRUM-35)
- `src/SICAFIN.Dominio/CajaYTesoreria/TurnoCaja.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/CajaRepositorio.cs` (SQL con Dapper de `tes_caja`) · **extiende** (la crea SCRUM-35)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TurnoCajaRepositorio.cs` (SQL con Dapper de `tes_turno_caja`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D1/VentanillaGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D1/ModuloVentanilla.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/CajaPruebas.cs` · **extiende** (la crea SCRUM-35)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TurnoCajaPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaVentanilla.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaVentanillaViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D1/ServicioAbrirTurnoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaVentanilla`, en Estación de caja. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Un turno abierto por caja y por cajero

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-45/CA-n")]`.

- **CA-1.** Dado: El cajero inició sesión (CU-D13.1). Cuando se completa el flujo principal, entonces: Turno ABIERTO a nombre del cajero, con su saldo inicial.
- **CA-2.** Flujo 2a: La caja ya tiene un turno abierto: el sistema lo informa y termina.
- **CA-3.** Flujo 2b: El cajero ya tiene un turno abierto en otra caja: el sistema lo informa y termina.
- **CA-4.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_tes_turno_caja__un_turno_por_caja`: la caja ya tiene un turno abierto
- `trg_tes_turno_caja__un_turno_por_cajero`: el cajero ya tiene un turno abierto en otra caja
- Además, reglas genéricas: 6 de «Bitácora encadenada», 1 de «Inmutable», 1 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-04:** Un turno abierto por caja y por cajero. *En el código:* Obligatorio; la base también lo comprueba.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAbrirTurno` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `VentanillaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAbrirTurno`, y su registro en `ModuloVentanilla.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaVentanillaViewModel` implementa `IPantalla` de U-01 con el permiso `d1.abrir_turno`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-31, SCRUM-35
