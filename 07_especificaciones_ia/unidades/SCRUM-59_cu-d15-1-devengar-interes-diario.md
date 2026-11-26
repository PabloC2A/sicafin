# SCRUM-59 · CU-D15.1 Devengar interés diario

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D15.1 Devengar interés diario · módulo D15 Procesos programados |
| Actor | Reloj del sistema |
| Sprint · puntos · prioridad | 7 · 3 · High |
| Permiso | `d15.devengar_interes_diario` · Reloj del sistema=E · Equipo principal · SICAFIN.Servicio (planificador) |

## Objetivo

Como reloj del sistema, quiero devengar interés diario.

**Resultado esperado:** Interés diario registrado por cuenta.

**Precondición:** Fin del día.

**Flujo principal (de la ficha):**

1. El reloj dispara el cierre del día.
2. Para cada cuenta activa, el sistema calcula el interés del día con la tasa vigente del componente, los días reales y la base de días leída de `BASE_DIAS_ANIO` vigente en `reg_parametro_normativo` (`IParametrosVigentes.baseDiasAnio`).

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D15 Procesos programados`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D15.1 Devengar interés diario` · fragmentos: loop
- Escenarios de arquitectura: SC-4
- Clases: ComponenteAhorro, CuentaAhorro, MotorInteres (páginas: Aplicación · Procesos programados | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ComponenteAhorro.tasaVigente, CuentaAhorro.devengar, IParametrosVigentes.baseDiasAnio, MotorInteres.devengarDia, ServicioDevengarInteresDiario.devengarDia
- Tablas físicas: `aho_componente_ahorro`, `aho_cuenta_ahorro`, `aho_interes_ahorro_diario`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D15/ProcesosProgramados.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-61)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D15/ServicioDevengarInteresDiario.cs` · **crea**
- `src/SICAFIN.Dominio/ProductosYAhorro/ComponenteAhorro.cs` · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Dominio/ProductosYAhorro/MotorInteres.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/ComponenteAhorroRepositorio.cs` (SQL con Dapper de `aho_componente_ahorro`) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro`) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Servicio/Modulos/D15/ProcesosProgramadosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Servicio/Modulos/D15/ModuloProcesosProgramados.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-61)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/ComponenteAhorroPruebas.cs` · **extiende** (la crea SCRUM-38)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **extiende** (la crea SCRUM-46)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/MotorInteresPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesos.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesosViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-61)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D15/ServicioDevengarInteresDiarioPruebas.cs` · **crea**

## Interfaz afectada

`PlanificadorProcesos`, en Equipo principal · SICAFIN.Servicio (planificador). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

- Fondos mortuorios, ruedas y grupos solidarios (conflicto 7) (registro N-03, decidido: no se implementa en la V1; DEC-70 y DEC-78 (10)).

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Codificación JPRF Libro I Cap. X Art. 45: base de 360 días

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-59/CA-n")]`.

- **CA-1.** Dado: Fin del día. Cuando se completa el flujo principal, entonces: Interés diario registrado por cuenta.
- **CA-2.** Ejecutar dos veces el cierre del mismo día no duplica el devengamiento (idempotencia, HU016).
- **CA-3.** Interés del día = saldo × tasa anual × 1 ÷ `BASE_DIAS_ANIO` leído de `reg_parametro_normativo` vigente (SAC2020 1.3 n.º 12); cambiar `BASE_DIAS_ANIO` cambia el cálculo sin tocar el código.
- **CA-4.** El redondeo diario no acumula error: con saldo constante de USD 500 al 4 % anual, el interés de 30 días es USD 1,67. Redondear cada día al centavo daría USD 1,80, por eso el devengamiento diario guarda la fracción y el redondeo se hace al capitalizar.
- **CA-5.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-6.** Queda fuera: Fondos mortuorios, ruedas y grupos solidarios (conflicto 7). El componente FONDO_SOLIDARIO no se crea ni se activa; cualquier aporte del socio es ahorro en su cuenta única (registro N-03, decidido: no se implementa en la V1; DEC-70 y DEC-78 (10)).
- **CA-7.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-8.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_aho_interes_ahorro_diario__base_360`: la base de dias debe ser la del parametro BASE_DIAS_ANIO vigente (Codificacion JPRF L. I Cap. X Art. 45)
- `trg_aho_interes_ahorro_diario__capitalizacion`: el devengamiento ya fue capitalizado
- Además, reglas genéricas: 9 de «Bitácora encadenada», 1 de «Inmutable», 2 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **N-03:** Fondos mortuorios, ruedas y grupos solidarios (conflicto 7). *En el código:* No implementar: el componente FONDO_SOLIDARIO no se crea ni se activa; cualquier aporte del socio es ahorro en su cuenta única.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioDevengarInteresDiario` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ProcesosProgramadosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioDevengarInteresDiario`, y su registro en `ModuloProcesosProgramados.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PlanificadorProcesosViewModel` implementa `IPantalla` de U-01 con el permiso `d15.devengar_interes_diario`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-61, SCRUM-38, SCRUM-46
