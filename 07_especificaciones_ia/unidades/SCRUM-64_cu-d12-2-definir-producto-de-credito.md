# SCRUM-64 · CU-D12.2 Definir producto de crédito

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D12.2 Definir producto de crédito · módulo D12 Normas y parámetros |
| Actor | Representante legal (secundarios: Órgano directivo) |
| Sprint · puntos · prioridad | 7 · 3 · High |
| Permiso | `d12.definir_producto_de_credito` · Representante legal=E, Participantes externos (sin sesión)=Órgano directivo · Estación de gerencia y crédito |

## Objetivo

Como representante legal, quiero definir producto de crédito.

**Resultado esperado:** Producto de crédito ACTIVO.

**Precondición:** Resolución del directivo.

**Flujo principal (de la ficha):**

1. El representante registra el producto de crédito aprobado: segmento, montos, plazos, método, orden de imputación y perfiles de sujeto.
2. El sistema verifica que la tasa no pase la máxima vigente del segmento.
3. El sistema crea el producto con su orden de imputación y sus perfiles.
4. El sistema activa el producto.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D12 Normas y parámetros`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D12.2 Definir producto de crédito` · fragmentos: break, opt
- Máquina de estados: ES-14 (ES-14 Producto financiero)
- Clases: ProductoCredito, SegmentoCredito (páginas: Aplicación · Normas y parámetros | Originación de crédito)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ProductoCredito.activar, SegmentoCredito.tasaMaximaVigente, ServicioDefinirProductoDeCredito.definirProductoCredito
- Tablas físicas: `cre_producto_credito`, `cre_segmento_credito`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D12/NormasYParametros.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-38)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D12/ServicioDefinirProductoDeCredito.cs` · **crea**
- `src/SICAFIN.Dominio/OriginacionDeCredito/ProductoCredito.cs` · **crea**
- `src/SICAFIN.Dominio/OriginacionDeCredito/SegmentoCredito.cs` · **extiende** (la crea SCRUM-63)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/ProductoCreditoRepositorio.cs` (SQL con Dapper de `cre_producto_credito`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/SegmentoCreditoRepositorio.cs` (SQL con Dapper de `cre_segmento_credito`) · **extiende** (la crea SCRUM-63)
- `src/SICAFIN.Servicio/Modulos/D12/NormasYParametrosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Servicio/Modulos/D12/ModuloNormasYParametros.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-38)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/ProductoCreditoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/SegmentoCreditoPruebas.cs` · **extiende** (la crea SCRUM-63)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativa.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-38)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D12/ServicioDefinirProductoDeCreditoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaNormativa`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Tasas máximas por segmento del BCE y la JPRF
- Sin multa por mora, comisiones ni cargos por crédito, ni penalidad por precancelación (Libro I Arts. 296 y 300, por integración)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-64/CA-n")]`.

- **CA-1.** Dado: Resolución del directivo. Cuando se completa el flujo principal, entonces: Producto de crédito ACTIVO.
- **CA-2.** Flujo 1a: El segmento aún no existe en el catálogo: el sistema lo registra.
- **CA-3.** Flujo 2a: La tasa pasa la máxima del segmento: el sistema rechaza y termina.
- **CA-4.** Flujo 4a: El directivo suspende o retira un producto de crédito existente: el representante registra la resolución (como en CU-D12.1) y termina.
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 6 de «Bitácora encadenada», 2 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioDefinirProductoDeCredito` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `NormasYParametrosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioDefinirProductoDeCredito`, y su registro en `ModuloNormasYParametros.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaNormativaViewModel` implementa `IPantalla` de U-01 con el permiso `d12.definir_producto_de_credito`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-38, SCRUM-63
