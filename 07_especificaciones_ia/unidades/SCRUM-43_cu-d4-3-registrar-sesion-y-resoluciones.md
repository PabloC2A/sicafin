# SCRUM-43 · CU-D4.3 Registrar sesión y resoluciones

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D4.3 Registrar sesión y resoluciones · módulo D4 Gobierno |
| Actor | Secretario (secundarios: Órgano de gobierno) |
| Sprint · puntos · prioridad | 4 · 5 · High |
| Permiso | `d4.registrar_sesion_y_resoluciones` · Secretario=E, Participantes externos (sin sesión)=Órgano de gobierno · Estación de gerencia y crédito |

## Objetivo

Como secretario, quiero registrar sesión y resoluciones.

**Resultado esperado:** Sesión y resoluciones con acta; toda decisión con efecto en dinero queda como resolución.

**Precondición:** Órgano registrado.

**Flujo principal (de la ficha):**

1. El secretario registra la sesión: órgano, clase, modalidad y asistentes.
2. El sistema verifica el quórum y crea la sesión.
3. El secretario registra cada resolución con su votación y adjunta el acta firmada.
4. El sistema archiva el acta y registra la resolución.
5. Si la resolución tiene efecto en dinero, el sistema lo aplica: crea el concepto de cargo aprobado o condona el cargo indicado.
6. El sistema muestra la resolución numerada.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D4 Gobierno`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D4.3 Registrar sesión y resoluciones` · fragmentos: alt, break
- Máquina de estados: ES-20 (ES-20 Cargo al socio)
- Clases: ArchivoDigital, CargoSocio, ConceptoCargo, Sesion (páginas: Aplicación · Gobierno | Personas, socios y órganos | Tipos compartidos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: CargoSocio.condonar, ServicioRegistrarSesionYResoluciones.adoptarResolucion, ServicioRegistrarSesionYResoluciones.registrarSesion, Sesion.adoptar
- Tablas físicas: `cmp_archivo_digital`, `gob_resolucion_organo`, `gob_sesion`, `per_cargo_socio`, `per_concepto_cargo`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D4/Gobierno.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D4/ServicioRegistrarSesionYResoluciones.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/ArchivoDigital.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/CargoSocio.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/ConceptoCargo.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Sesion.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/ArchivoDigitalRepositorio.cs` (SQL con Dapper de `cmp_archivo_digital`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/CargoSocioRepositorio.cs` (SQL con Dapper de `per_cargo_socio`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/ConceptoCargoRepositorio.cs` (SQL con Dapper de `per_concepto_cargo`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/SesionRepositorio.cs` (SQL con Dapper de `gob_sesion`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D4/GobiernoGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D4/ModuloGobierno.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/ArchivoDigitalPruebas.cs` · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/CargoSocioPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/ConceptoCargoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/SesionPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaGobierno.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaGobiernoViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D4/ServicioRegistrarSesionYResolucionesPruebas.cs` · **crea**

## Interfaz afectada

`PantallaGobierno`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Estatuto: quórum y votación
- Toda decisión con efecto en dinero es una resolución

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-43/CA-n")]`.

- **CA-1.** Dado: Órgano registrado. Cuando se completa el flujo principal, entonces: Sesión y resoluciones con acta; toda decisión con efecto en dinero queda como resolución.
- **CA-2.** Flujo 2a: No hay quórum: la sesión queda registrada sin resoluciones y termina.
- **CA-3.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-4.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 15 de «Bitácora encadenada», 1 de «Cierre de vigencia», 4 de «Inmutable», 5 de «Sin borrado», 1 de «Versión inmutable».

## Restricciones técnicas y normativas

- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRegistrarSesionYResoluciones` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `GobiernoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRegistrarSesionYResoluciones`, y su registro en `ModuloGobierno.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaGobiernoViewModel` implementa `IPantalla` de U-01 con el permiso `d4.registrar_sesion_y_resoluciones`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-40
