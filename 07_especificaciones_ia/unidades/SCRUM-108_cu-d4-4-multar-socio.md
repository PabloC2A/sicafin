# SCRUM-108 · CU-D4.4 Multar socio

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D4.4 Multar socio · módulo D4 Gobierno |
| Actor | Secretario |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 2 · Medium |
| Permiso | `d4.multar_socio` · Secretario=E · Estación de gerencia y crédito |

## Objetivo

Como secretario, quiero multar socio.

**Resultado esperado:** Un cargo pendiente por socio multado.

**Precondición:** Sesión registrada y concepto de multa aprobado.

**Flujo principal (de la ficha):**

1. El secretario elige la sesión, los socios inasistentes o con otra falta del estatuto y el concepto de multa.
2. El sistema crea un cargo por cada socio con el concepto de multa vigente.
3. Los cargos se cobran en ventanilla (CU-D1.5).

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D4 Gobierno`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D4.4 Multar socio` · fragmentos: loop
- Máquina de estados: ES-20 (ES-20 Cargo al socio)
- Clases: Sesion (páginas: Aplicación · Gobierno | Personas, socios y órganos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ServicioMultarSocio.multar, Sesion.multar
- Tablas físicas: `gob_sesion`, `per_cargo_socio`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D4/Gobierno.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-43)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D4/ServicioMultarSocio.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Sesion.cs` · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/SesionRepositorio.cs` (SQL con Dapper de `gob_sesion`) · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Servicio/Modulos/D4/GobiernoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Servicio/Modulos/D4/ModuloGobierno.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-43)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/SesionPruebas.cs` · **extiende** (la crea SCRUM-43)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaGobierno.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Escritorio/Pantallas/PantallaGobiernoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-43)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D4/ServicioMultarSocioPruebas.cs` · **crea**

## Interfaz afectada

`PantallaGobierno`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Estatuto: multa por inasistencia u otra falta

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-108/CA-n")]`.

- **CA-1.** Dado: Sesión registrada y concepto de multa aprobado. Cuando se completa el flujo principal, entonces: Un cargo pendiente por socio multado.
- **CA-2.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 6 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioMultarSocio` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `GobiernoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioMultarSocio`, y su registro en `ModuloGobierno.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaGobiernoViewModel` implementa `IPantalla` de U-01 con el permiso `d4.multar_socio`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-56, SCRUM-43
