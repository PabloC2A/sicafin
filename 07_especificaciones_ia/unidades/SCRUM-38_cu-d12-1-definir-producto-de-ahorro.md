# SCRUM-38 · CU-D12.1 Definir producto de ahorro

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D12.1 Definir producto de ahorro · módulo D12 Normas y parámetros |
| Actor | Representante legal (secundarios: Órgano directivo) |
| Sprint · puntos · prioridad | 3 · 5 · High |
| Permiso | `d12.definir_producto_de_ahorro` · Representante legal=E, Participantes externos (sin sesión)=Órgano directivo · Estación de gerencia y crédito |

## Objetivo

Como representante legal, quiero definir producto de ahorro.

**Resultado esperado:** Producto ACTIVO con sus componentes y tasas vigentes.

**Precondición:** Resolución del directivo.

**Flujo principal (de la ficha):**

1. El representante registra el producto de ahorro aprobado por el directivo: componentes, retirabilidad y tasas.
2. El sistema crea cada componente y fija su tasa vigente.
3. El sistema activa el producto solo si tiene su evaluación de riesgo de lavado.
4. El sistema muestra el resultado.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D12 Normas y parámetros`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D12.1 Definir producto de ahorro` · fragmentos: break, loop
- Máquina de estados: ES-14 (ES-14 Producto financiero)
- Clases: ComponenteAhorro, ProductoFinanciero (páginas: Aplicación · Normas y parámetros | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ComponenteAhorro.fijarTasa, ProductoFinanciero.activar, ProductoFinanciero.retirar, ProductoFinanciero.suspender, ServicioDefinirProductoDeAhorro.definirProductoAhorro, ServicioDefinirProductoDeAhorro.retirarProducto, ServicioDefinirProductoDeAhorro.suspender
- Tablas físicas: `aho_componente_ahorro`, `cmp_producto_financiero`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general).

**Software Architect**

- `src/SICAFIN.Contratos/D12/NormasYParametros.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D12/ServicioDefinirProductoDeAhorro.cs` · **crea**
- `src/SICAFIN.Dominio/ProductosYAhorro/ComponenteAhorro.cs` · **crea**
- `src/SICAFIN.Dominio/ProductosYAhorro/ProductoFinanciero.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/ComponenteAhorroRepositorio.cs` (SQL con Dapper de `aho_componente_ahorro`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/ProductoFinancieroRepositorio.cs` (SQL con Dapper de `cmp_producto_financiero`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D12/NormasYParametrosGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D12/ModuloNormasYParametros.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/ComponenteAhorroPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/ProductoFinancieroPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativa.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativaViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D12/ServicioDefinirProductoDeAhorroPruebas.cs` · **crea**

## Interfaz afectada

`PantallaNormativa`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

- Fondos mortuorios, ruedas y grupos solidarios (conflicto 7) (registro N-03, decidido: no se implementa en la V1; DEC-70 y DEC-78 (10)).

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- SEPS-2025-0174: evaluación de riesgo antes de lanzar un producto
- Los servicios básicos de ahorro (depósito, retiro y transferencia interna) no tienen cargo (Libro I Art. 290 num. 12, por integración); cualquier cargo futuro exige autorización de la SEPS y aceptación previa del socio (Art. 292)
- Un producto suspendido se reactiva con activar; un producto retirado no vuelve

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-38/CA-n")]`.

- **CA-1.** Dado: Resolución del directivo. Cuando se completa el flujo principal, entonces: Producto ACTIVO con sus componentes y tasas vigentes.
- **CA-2.** Flujo 1a: El directivo suspende el producto: el representante registra la resolución y termina.
- **CA-3.** Flujo 3a: Falta la evaluación de riesgo del producto: el sistema no lo activa.
- **CA-4.** Flujo 1b: El directivo retira el producto: el representante registra la resolución y el producto deja de ofrecerse; termina.
- **CA-5.** El producto define el saldo mínimo de la cuenta y la tasa pasiva por tramo; la tasa pasiva es de libre contratación (Libro I, Título I, Cap. XI, Art. 22) y la fija el órgano competente de la caja (UR-06; DEC-64).
- **CA-6.** Queda fuera: Fondos mortuorios, ruedas y grupos solidarios (conflicto 7). El componente FONDO_SOLIDARIO no se crea ni se activa; cualquier aporte del socio es ahorro en su cuenta única (registro N-03, decidido: no se implementa en la V1; DEC-70 y DEC-78 (10)).
- **CA-7.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-8.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 6 de «Bitácora encadenada», 1 de «Cierre de vigencia», 2 de «Sin borrado», 1 de «Versión inmutable».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **N-03:** Fondos mortuorios, ruedas y grupos solidarios (conflicto 7). *En el código:* No implementar: el componente FONDO_SOLIDARIO no se crea ni se activa; cualquier aporte del socio es ahorro en su cuenta única.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioDefinirProductoDeAhorro` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `NormasYParametrosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioDefinirProductoDeAhorro`, y su registro en `ModuloNormasYParametros.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaNormativaViewModel` implementa `IPantalla` de U-01 con el permiso `d12.definir_producto_de_ahorro`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01
