# SCRUM-36 · CU-D13.5 Mantener catálogos externos

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D13.5 Mantener catálogos externos · módulo D13 Seguridad y administración |
| Actor | Administrador del sistema |
| Sprint · puntos · prioridad | 3 · 5 · Medium |
| Permiso | `d13.mantener_catalogos_externos` · Administrador del sistema=E · Equipo principal (consola de administración) |

## Objetivo

Como administrador del sistema, quiero mantener catálogos externos.

**Resultado esperado:** Catálogo vigente con sus valores y homologaciones.

**Precondición:** Manual técnico del ente.

**Flujo principal (de la ficha):**

1. El administrador carga el catálogo publicado por un ente (SEPS, BCE, UAFE) con su versión y sus valores.
2. Si el ente es nuevo, el sistema lo registra.
3. El sistema registra el catálogo con sus valores vigentes y sus homologaciones.
4. El sistema verifica la traducción de un código interno al del ente.
5. El sistema confirma la carga.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D13 Seguridad y administración`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D13.5 Mantener catálogos externos` · fragmentos: alt, break, opt
- Clases: CatalogoExterno, EnteRegulador, JerarquiaNormativa, PoliticaRetencion (páginas: Aplicación · Seguridad y administración | Regulación y límites | Tipos compartidos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: CatalogoExterno.traducir, ServicioMantenerCatalogosExternos.cargarCatalogo, ServicioMantenerCatalogosExternos.registrarTabla
- Tablas físicas: `aud_politica_retencion`, `cmp_catalogo_externo`, `cmp_valor_catalogo`, `reg_ente_regulador`, `reg_jerarquia_normativa`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D13/SeguridadYAdministracion.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-31)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D13/ServicioMantenerCatalogosExternos.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/CatalogoExterno.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/EnteRegulador.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/JerarquiaNormativa.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/PoliticaRetencion.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/CatalogoExternoRepositorio.cs` (SQL con Dapper de `cmp_catalogo_externo`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/EnteReguladorRepositorio.cs` (SQL con Dapper de `reg_ente_regulador`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/JerarquiaNormativaRepositorio.cs` (SQL con Dapper de `reg_jerarquia_normativa`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/PoliticaRetencionRepositorio.cs` (SQL con Dapper de `aud_politica_retencion`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D13/SeguridadYAdministracionGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Servicio/Modulos/D13/ModuloSeguridadYAdministracion.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-31)
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/CatalogoExternoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/EnteReguladorPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/JerarquiaNormativaPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/PoliticaRetencionPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracion.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracionViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D13/ServicioMantenerCatalogosExternosPruebas.cs` · **crea**

## Interfaz afectada

`PantallaAdministracion`, en Equipo principal (consola de administración). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Los códigos externos se resuelven con la fecha del hecho

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-36/CA-n")]`.

- **CA-1.** Dado: Manual técnico del ente. Cuando se completa el flujo principal, entonces: Catálogo vigente con sus valores y homologaciones.
- **CA-2.** Flujo 1a: Se registra un nivel de la jerarquía normativa o una política de retención de documentos y termina.
- **CA-3.** Incluye las actividades económicas alineadas al CIIU y los destinos de crédito del catálogo aprobado (UR-08).
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 15 de «Bitácora encadenada», 1 de «Cierre de vigencia», 5 de «Sin borrado», 1 de «Versión inmutable», 1 de «Vigencias sin solape».

## Restricciones técnicas y normativas

- **N-06:** C01 campo 32: Tabla 88 o Tabla 80. *En el código:* Obligatorio: el catálogo del campo se toma de cmp_catalogo_externo, no del código.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioMantenerCatalogosExternos` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SeguridadYAdministracionGrpc.cs`, que solo traduce el mensaje y llama a `ServicioMantenerCatalogosExternos`, y su registro en `ModuloSeguridadYAdministracion.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaAdministracionViewModel` implementa `IPantalla` de U-01 con el permiso `d13.mantener_catalogos_externos`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-31
