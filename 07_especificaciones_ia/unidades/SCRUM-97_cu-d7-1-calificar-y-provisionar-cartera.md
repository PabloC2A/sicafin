# SCRUM-97 · CU-D7.1 Calificar y provisionar cartera

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D7.1 Calificar y provisionar cartera · módulo D7 Riesgo y provisiones |
| Actor | Contador |
| Sprint · puntos · prioridad | 10 · 8 · High |
| Permiso | `d7.calificar_y_provisionar_cartera` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero calificar y provisionar cartera.

**Resultado esperado:** Cortes de cartera congelados y provisión contabilizada.

**Precondición:** Fin de trimestre; política de provisión aprobada (CU-D12.6).

**Flujo principal (de la ficha):**

1. El contador elige la fecha de corte trimestral.
2. El sistema aplica a cada crédito vigente la matriz de calificación aprobada (días de mora y segmento), calcula su provisión y congela su corte.
3. El sistema contabiliza la provisión de la cartera.
4. El sistema muestra la cartera por categoría y la provisión.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D7 Riesgo y provisiones`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D7.1 Calificar y provisionar cartera` · fragmentos: loop
- Actividad: AC-03 (AC-03 Cerrar el mes)
- Clases: CalculadorProvision, GeneradorAsientos, MatrizCalificacion, MotorCalificacion (páginas: Aplicación · Riesgo y provisiones | Calificación y provisiones | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: CalculadorProvision.base, CalculadorProvision.requerida, GeneradorAsientos.provisionarCartera, MatrizCalificacion.contiene, MotorCalificacion.calificarCredito, ServicioCalificarYProvisionarCartera.calificarCartera
- Tablas físicas: `con_asiento_contable`, `cre_corte_credito`, `cre_matriz_calificacion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D7/RiesgoYProvisiones.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D7/ServicioCalificarYProvisionarCartera.cs` · **crea**
- `src/SICAFIN.Dominio/CalificacionYProvisiones/CalculadorProvision.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CalificacionYProvisiones/MatrizCalificacion.cs` · **extiende** (la crea SCRUM-96)
- `src/SICAFIN.Dominio/CalificacionYProvisiones/MotorCalificacion.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CalificacionYProvisiones/MatrizCalificacionRepositorio.cs` (SQL con Dapper de `cre_matriz_calificacion`) · **extiende** (la crea SCRUM-96)
- `src/SICAFIN.Servicio/Modulos/D7/RiesgoYProvisionesGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D7/ModuloRiesgoYProvisiones.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/CalificacionYProvisiones/CalculadorProvisionPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CalificacionYProvisiones/MatrizCalificacionPruebas.cs` · **extiende** (la crea SCRUM-96)
- `tests/SICAFIN.Pruebas/Dominio/CalificacionYProvisiones/MotorCalificacionPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaRiesgo.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaRiesgoViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D7/ServicioCalificarYProvisionarCarteraPruebas.cs` · **crea**

## Interfaz afectada

`PantallaRiesgo`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- COMYF Arts. 204 y 205: calificación y provisiones obligatorias
- Calificación por días de mora y segmento con la matriz versionada que aprueba el órgano directivo con acta (Libro I Cap. XXXVI Secs. IV y V, por integración); sin esa aprobación el sistema calcula días de mora y envejecimiento, pero no contabiliza provisiones
- Provisión al 100 % de la mínima (Disposición Transitoria 1.ª)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-97/CA-n")]`.

- **CA-1.** Dado: Fin de trimestre; política de provisión aprobada (CU-D12.6). Cuando se completa el flujo principal, entonces: Cortes de cartera congelados y provisión contabilizada.
- **CA-2.** La categoría A1 a E sale de la banda de días de mora de la matriz del segmento con que se concedió el crédito; una sola matriz por segmento, lo que evita el doble estándar de microcrédito de SAC2020.
- **CA-3.** Provisión requerida = base de provisión × porcentaje de la banda, donde base = saldo total − cobertura autoliquidable, no el capital vencido. Ejemplo con banda del 20 % y saldo de USD 9.233,20 sin garantía autoliquidable → USD 1.846,64 (corrige SAC2020 1.5 n.º 20).
- **CA-4.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_cre_corte_credito__banda_insert`: la categoria no corresponde al segmento y a los dias de mora, o la politica no esta vigente (Art. 44; C02 V20.0)
- `trg_cre_corte_credito__banda_update`: la categoria no corresponde al segmento y a los dias de mora, o la politica no esta vigente (Art. 44; C02 V20.0)
- Además, reglas genéricas: 9 de «Bitácora encadenada», 1 de «Cierre de vigencia», 1 de «Corte congelado», 1 de «Inmutable», 3 de «Sin borrado», 1 de «Versión inmutable», 1 de «Vigencias sin solape».

## Restricciones técnicas y normativas

- **N-02:** Calificación de activos de riesgo y provisiones con la matriz de cooperativas, por integración (conflicto 10). *En el código:* Obligatorio: bandas como datos versionados (cre_matriz_calificacion) que aprueba el órgano directivo con acta; sin esa aprobación no se contabilizan provisiones; nada de bandas en el código.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCalificarYProvisionarCartera` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `RiesgoYProvisionesGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCalificarYProvisionarCartera`, y su registro en `ModuloRiesgoYProvisiones.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaRiesgoViewModel` implementa `IPantalla` de U-01 con el permiso `d7.calificar_y_provisionar_cartera`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-96, SCRUM-83, SCRUM-46
