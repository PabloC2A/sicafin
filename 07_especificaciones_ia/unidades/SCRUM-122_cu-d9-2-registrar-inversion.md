# SCRUM-122 · CU-D9.2 Registrar inversión

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D9.2 Registrar inversión · módulo D9 Tesorería institucional |
| Actor | Contador (secundarios: Órgano directivo) |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 3 · Medium |
| Permiso | `d9.registrar_inversion` · Contador=E, Participantes externos (sin sesión)=Órgano directivo · Estación de contabilidad |

## Objetivo

Como contador, quiero registrar inversión.

**Resultado esperado:** Inversión registrada para su calificación trimestral (CU-D7.2).

**Precondición:** Resolución del directivo.

**Flujo principal (de la ficha):**

1. El contador registra la inversión aprobada por el directivo: entidad, monto, plazo, tasa y base de días (`tes_inversion.base_dias`, con valor por defecto desde `BASE_DIAS_ANIO` vigente en `reg_parametro_normativo`).
2. El sistema verifica que la entidad sea del sistema financiero autorizado.
3. El sistema registra la inversión.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D9 Tesorería institucional`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D9.2 Registrar inversión` · fragmentos: break
- Clases: EntidadSfn, Inversion (páginas: Aplicación · Tesorería institucional | Caja y tesorería)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ServicioRegistrarInversion.registrarInversion
- Tablas físicas: `con_asiento_contable`, `con_asiento_detalle`, `con_plan_cuenta`, `tes_entidad_sfn`, `tes_inversion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D9/TesoreriaInstitucional.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-98)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D9/ServicioRegistrarInversion.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/Inversion.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/EntidadSfnRepositorio.cs` (SQL con Dapper de `tes_entidad_sfn` para validar entidad autorizada en Flujo 2) · **extiende** (la crea SCRUM-98)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/InversionRepositorio.cs` (SQL con Dapper de `tes_inversion` con `cuenta_contable_id` y `asiento_id`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable` e incluye `con_asiento_detalle`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D9/TesoreriaInstitucionalGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-98)
- `src/SICAFIN.Servicio/Modulos/D9/ModuloTesoreriaInstitucional.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-98)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/InversionPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaTesoreria.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-98)
- `src/SICAFIN.Escritorio/Pantallas/PantallaTesoreriaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-98)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D9/ServicioRegistrarInversionPruebas.cs` · **crea**

## Interfaz afectada

`PantallaTesoreria`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Inversiones solo en entidades autorizadas
- Base anual de cálculo registrada en `tes_inversion.base_dias` (`360` o `365` según contrato del DPF; por defecto desde `BASE_DIAS_ANIO` vigente en `reg_parametro_normativo`, `v_reg_parametro_vigente`), sin divisor fijo en el código

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-122/CA-n")]`.

- **CA-1.** Dado: Resolución del directivo. Cuando se completa el flujo principal, entonces: Inversión registrada para su calificación trimestral (CU-D7.2).
- **CA-2.** Flujo 2a: La entidad no está autorizada: el sistema rechaza y termina.
- **CA-3.** La unidad registra en `tes_inversion` la tasa, el plazo, `base_dias`, la fecha de vencimiento/cronograma y los parámetros de cálculo de rendimiento (CA-4, RF-09), sin introducir dependencias ni modificar archivos de otros módulos; la ejecución por lotes del devengamiento diario de intereses por cobrar corresponde al módulo de cierre diario (`D15`, dependencia posterior en producción).
- **CA-4.** El rendimiento de una inversión a plazo (DPF) de la caja es interés simple: capital × tasa × días del plazo ÷ `tes_inversion.base_dias` (o `BASE_DIAS_ANIO` vigente en `reg_parametro_normativo` cuando no se pacte otra base), sin divisor fijo en el código. Ejemplo con `tes_inversion.base_dias = 360`: USD 10.000 al 5 % por 180 días → USD 250 (SAC2020 1.4 n.º 16; el plazo fijo existe solo como inversión de la caja, nunca como captación de socios).
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-7.** Cambiar `tes_inversion.base_dias` (`360`/`365`) o `BASE_DIAS_ANIO` en `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`) modifica el cálculo de rendimiento de nuevas inversiones sin tocar el código fuente.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRegistrarInversion` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `TesoreriaInstitucionalGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRegistrarInversion`, y su registro en `ModuloTesoreriaInstitucional.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaTesoreriaViewModel` implementa `IPantalla` de U-01 con el permiso `d9.registrar_inversion`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Definiciones pendientes para la V2

Antes de refinar esta unidad para la V2 hay que definir, con verificación cruzada (`DEC-36`): la cuenta de balance, el devengo de rendimientos y la presentación de los DPF en otras entidades (`Art. 316.8`), y la separación contable de las utilidades de inversiones propias frente a los excedentes (`LOEPS Art. 139`, `LRTI Art. 9.19`). Salieron de `PENDIENTES.md` (antes `PEN-31` y `PEN-55`) al pasar las inversiones a la V2.

## Depende de o invoca

U-01, SCRUM-83, SCRUM-98
