# SCRUM-107 · CU-D4.2 Verificar requisitos del cargo

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D4.2 Verificar requisitos del cargo · módulo D4 Gobierno |
| Actor | Secretario |
| Sprint · puntos · prioridad | 4 · 3 · High |
| Permiso | `d4.verificar_requisitos_del_cargo` · Secretario=E · Estación de gerencia y crédito |

## Objetivo

Como secretario, quiero verificar requisitos del cargo.

**Resultado esperado:** Requisitos verificados con respaldo; composición del órgano evaluada.

**Precondición:** Dignatario elegido o en funciones.

**Flujo principal (de la ficha):**

1. El secretario elige al dignatario.
2. El sistema obtiene los requisitos del cargo para el grupo vigente de la caja y los que faltan.
3. El sistema muestra los pendientes.
4. El secretario registra cada requisito con su respaldo.
5. El sistema archiva el respaldo y registra la verificación.
6. El sistema comprueba si la composición del órgano cumple el grupo y lo muestra.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D4 Gobierno`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D4.2 Verificar requisitos del cargo` · fragmentos: break
- Clases: ArchivoDigital, Dignatario, GrupoCaja, VerificadorRequisitosCargo (páginas: Aplicación · Gobierno | Personas, socios y órganos | Regulación y límites | Tipos compartidos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Dignatario.verificarRequisito, GrupoCaja.requisitos, ServicioVerificarRequisitosDelCargo.consultarRequisitos, ServicioVerificarRequisitosDelCargo.verificarRequisito, VerificadorRequisitosCargo.composicionCumple, VerificadorRequisitosCargo.pendientes
- Tablas físicas: `cmp_archivo_digital`, `gob_dignatario`, `gob_verificacion_requisito`, `reg_grupo_caja`, `reg_requisito_cargo`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D4/Gobierno.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-43)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D4/ServicioVerificarRequisitosDelCargo.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/ArchivoDigital.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Dignatario.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/GrupoCaja.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/VerificadorRequisitosCargo.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/ArchivoDigitalRepositorio.cs` (SQL con Dapper de `cmp_archivo_digital`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/DignatarioRepositorio.cs` (SQL con Dapper de `gob_dignatario`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/GrupoCajaRepositorio.cs` (SQL con Dapper de `reg_grupo_caja`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D4/GobiernoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Servicio/Modulos/D4/ModuloGobierno.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-43)
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/ArchivoDigitalPruebas.cs` · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/DignatarioPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/GrupoCajaPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/VerificadorRequisitosCargoPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaGobierno.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Escritorio/Pantallas/PantallaGobiernoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-43)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D4/ServicioVerificarRequisitosDelCargoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaGobierno`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- SEPS-2025-0148 Arts. 49, 50, 52 y 55
- Al cambiar de grupo aparecen los requisitos nuevos

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-107/CA-n")]`.

- **CA-1.** Dado: Dignatario elegido o en funciones. Cuando se completa el flujo principal, entonces: Requisitos verificados con respaldo; composición del órgano evaluada.
- **CA-2.** Flujo 5a: Se registra que no cumple sin observación: el sistema no registra y termina.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_gob_verificacion_requisito__cargo`: el requisito no corresponde al cargo del dignatario o no esta vigente a la fecha
- Además, reglas genéricas: 15 de «Bitácora encadenada», 1 de «Cierre de vigencia», 2 de «Inmutable», 4 de «Sin borrado», 1 de «Versión inmutable», 1 de «Vigencias sin solape».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioVerificarRequisitosDelCargo` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `GobiernoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioVerificarRequisitosDelCargo`, y su registro en `ModuloGobierno.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaGobiernoViewModel` implementa `IPantalla` de U-01 con el permiso `d4.verificar_requisitos_del_cargo`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-43, SCRUM-40
