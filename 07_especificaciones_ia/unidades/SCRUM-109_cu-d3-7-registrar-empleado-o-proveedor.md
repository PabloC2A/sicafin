# SCRUM-109 · CU-D3.7 Registrar empleado o proveedor

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D3.7 Registrar empleado o proveedor · módulo D3 Socios |
| Actor | Secretario |
| Sprint · puntos · prioridad | 11 · 2 · Medium |
| Permiso | `d3.registrar_empleado_o_proveedor` · Secretario=E · Estación de gerencia y crédito |

## Objetivo

Como secretario, quiero registrar empleado o proveedor.

**Resultado esperado:** Empleado o proveedor registrado, pendiente de debida diligencia.

**Precondición:** La persona está registrada (CU-D3.1).

**Flujo principal (de la ficha):**

1. El secretario elige la persona registrada y el rol: empleado o proveedor.
2. El sistema registra el rol.
3. El sistema pide al oficial de cumplimiento la debida diligencia del nuevo rol (CU-D11.1).

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D3 Socios`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D3.7 Registrar empleado o proveedor` · fragmentos: alt, break
- Máquina de estados: ES-22 (ES-22 Proveedor)
- Clases: Empleado, Proveedor (páginas: Aplicación · Socios | Personas, socios y órganos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Empleado.desvincular, Proveedor.cambiarEstado, ServicioRegistrarEmpleadoOProveedor.registrarRol, ServicioRegistrarEmpleadoOProveedor.terminarRol
- Tablas físicas: `per_empleado`, `per_proveedor`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D3/Socios.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-40)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D3/ServicioRegistrarEmpleadoOProveedor.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Empleado.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Proveedor.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/EmpleadoRepositorio.cs` (SQL con Dapper de `per_empleado`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/ProveedorRepositorio.cs` (SQL con Dapper de `per_proveedor`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D3/SociosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Servicio/Modulos/D3/ModuloSocios.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/EmpleadoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/ProveedorPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaSocios.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Escritorio/Pantallas/PantallaSociosViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-40)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D3/ServicioRegistrarEmpleadoOProveedorPruebas.cs` · **crea**

## Interfaz afectada

`PantallaSocios`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- SEPS-2025-0174 Art. 4: diligencia también a empleados y proveedores

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-109/CA-n")]`.

- **CA-1.** Dado: La persona está registrada (CU-D3.1). Cuando se completa el flujo principal, entonces: Empleado o proveedor registrado, pendiente de debida diligencia.
- **CA-2.** Flujo 1a: El rol termina: el secretario registra la desvinculación del empleado o el nuevo estado del proveedor y termina.
- **CA-3.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-4.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 6 de «Bitácora encadenada».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRegistrarEmpleadoOProveedor` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SociosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRegistrarEmpleadoOProveedor`, y su registro en `ModuloSocios.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaSociosViewModel` implementa `IPantalla` de U-01 con el permiso `d3.registrar_empleado_o_proveedor`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-39, SCRUM-44, SCRUM-40
