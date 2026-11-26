# SCRUM-42 · CU-D3.4 Abrir cuenta de ahorro

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D3.4 Abrir cuenta de ahorro · módulo D3 Socios |
| Actor | Secretario (secundarios: Socio) |
| Sprint · puntos · prioridad | 6 · 3 · High |
| Permiso | `d3.abrir_cuenta_de_ahorro` · Secretario=E, Participantes externos (sin sesión)=Socio · Estación de gerencia y crédito |

## Objetivo

Como secretario, quiero abrir cuenta de ahorro.

**Resultado esperado:** Cuenta ACTIVA con sus componentes en cero.

**Precondición:** Socio ACTIVO.

**Flujo principal (de la ficha):**

1. El secretario elige al socio admitido.
2. El sistema verifica que el socio no tenga otra cuenta: una cuenta por socio.
3. El sistema abre la cuenta con un saldo en cero por cada componente del producto de ahorro.
4. El sistema muestra el número de la cuenta.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D3 Socios`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D3.4 Abrir cuenta de ahorro` · fragmentos: break, opt
- Máquina de estados: ES-02 (ES-02 Cuenta de ahorro)
- Clases: CuentaAhorro (páginas: Aplicación · Socios | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ServicioAbrirCuentaDeAhorro.abrirCuenta
- Tablas físicas: `aho_cuenta_ahorro`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D3/Socios.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-40)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D3/ServicioAbrirCuentaDeAhorro.cs` · **crea**
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro`) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Servicio/Modulos/D3/SociosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Servicio/Modulos/D3/ModuloSocios.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **extiende** (la crea SCRUM-46)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaSocios.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Escritorio/Pantallas/PantallaSociosViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-40)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D3/ServicioAbrirCuentaDeAhorroPruebas.cs` · **crea**

## Interfaz afectada

`PantallaSocios`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Una cuenta de ahorro por socio
- El monto mínimo de apertura es un parámetro de la caja; cero significa que no se exige

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-42/CA-n")]`.

- **CA-1.** Dado: Socio ACTIVO. Cuando se completa el flujo principal, entonces: Cuenta ACTIVA con sus componentes en cero.
- **CA-2.** Flujo 2a: El socio ya tiene cuenta: el sistema la muestra y termina.
- **CA-3.** Flujo 3a: La caja exige un monto mínimo de apertura: el sistema lo indica y el depósito se registra en una caja (CU-D1.2).
- **CA-4.** Si el socio entrega un depósito inicial, la apertura y el depósito (CU-D1.2) se registran en la misma unidad de trabajo; ante un fallo no queda nada a medias (UR-23, RF-05).
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAbrirCuentaDeAhorro` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SociosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAbrirCuentaDeAhorro`, y su registro en `ModuloSocios.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaSociosViewModel` implementa `IPantalla` de U-01 con el permiso `d3.abrir_cuenta_de_ahorro`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-46, SCRUM-40
