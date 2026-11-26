# SCRUM-114 · CU-D8.5 Cerrar ejercicio y abrir el siguiente

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D8.5 Cerrar ejercicio y abrir el siguiente · módulo D8 Contabilidad y cierre |
| Actor | Contador (secundarios: Asamblea general) |
| Sprint · puntos · prioridad | 11 · 8 · Highest |
| Permiso | `d8.cerrar_ejercicio_y_abrir_el_siguiente` · Contador=E, Participantes externos (sin sesión)=Asamblea general · Estación de contabilidad |

## Objetivo

Como contador, quiero cerrar ejercicio y abrir el siguiente.

**Resultado esperado:** Ejercicio CERRADO con reserva y excedentes; el siguiente, abierto.

**Precondición:** Los doce períodos del ejercicio están cerrados.

**Flujo principal (de la ficha):**

1. El contador pide cerrar el ejercicio, con sus doce períodos cerrados.
2. El sistema calcula el resultado y la propuesta de distribución: primero la reserva legal y luego el resto en proporción a la base de cada socio.
3. El sistema muestra la propuesta de distribución.
4. El contador registra la resolución de la asamblea.
5. El sistema registra el cierre que aprobó la asamblea y cierra el ejercicio.
6. El sistema abre el ejercicio siguiente con su primer período.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D8 Contabilidad y cierre`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D8.5 Cerrar ejercicio y abrir el siguiente`
- Máquina de estados: ES-07 (ES-07 Asiento contable), ES-13 (ES-13 Ejercicio contable)
- Clases: AsientoContable, CierreEjercicio, Ejercicio (páginas: Aplicación · Contabilidad y cierre | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: CierreEjercicio.aprobar, CierreEjercicio.asignarReserva, CierreEjercicio.distribuir, Ejercicio.abrirPeriodo, Ejercicio.cerrar, ServicioCerrarEjercicioYAbrirElSiguiente.aprobarCierre, ServicioCerrarEjercicioYAbrirElSiguiente.cerrarEjercicio
- Tablas físicas: `con_asiento_contable`, `con_cierre_ejercicio`, `con_distribucion_excedente`, `con_ejercicio`, `con_periodo_contable`, `con_reserva_legal`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D8/ContabilidadYCierre.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-37)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D8/ServicioCerrarEjercicioYAbrirElSiguiente.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/CierreEjercicio.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/Ejercicio.cs` · **extiende** (la crea SCRUM-57)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/CierreEjercicioRepositorio.cs` (SQL con Dapper de `con_cierre_ejercicio` e incluye detalle `con_distribucion_excedente` y `con_reserva_legal` como parte del agregado) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/EjercicioRepositorio.cs` (SQL con Dapper de `con_ejercicio`) · **extiende** (la crea SCRUM-57)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/PeriodoContableRepositorio.cs` (SQL con Dapper de `con_periodo_contable`) · **extiende** (la crea SCRUM-57)
- `src/SICAFIN.Servicio/Modulos/D8/ContabilidadYCierreGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Servicio/Modulos/D8/ModuloContabilidadYCierre.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/CierreEjercicioPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/EjercicioPruebas.cs` · **extiende** (la crea SCRUM-57)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidad.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidadViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D8/ServicioCerrarEjercicioYAbrirElSiguientePruebas.cs` · **crea**

## Interfaz afectada

`PantallaContabilidad`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Reserva legal antes de distribuir: el porcentaje RESERVA_EXCEDENTES_PCT lo aprueba el órgano de gobierno según el estatuto (norma de cajas Art. 313), con referencia LOEPS Art. 50 por integración (al menos 30 % de los excedentes)
- No se aplica la distribución del LOEPS Art. 54, que presupone capital social
- La asamblea decide con informe previo del órgano de control (SEPS-2025-0148 Art. 20.a); el sistema calcula y simula

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-114/CA-n")]`.

- **CA-1.** Dado: Los doce períodos del ejercicio están cerrados. Cuando se completa el flujo principal, entonces: Ejercicio CERRADO con reserva y excedentes; el siguiente, abierto.
- **CA-2.** Conforme al **Art. 50 de la LOEPS**, el cierre diferencia explícitamente `excedente_socios` (operaciones con socios, sujeto al Fondo Irrepartible de Reserva Legal y reparto aprobado por la asamblea sobre ahorro promedio o intereses pagados) de `utilidad_terceros` (operaciones con terceros). La reserva legal sigue el porcentaje parametrizado aprobado por el órgano de gobierno.
- **CA-3.** Valor del socio = excedente a repartir × base del socio ÷ suma de las bases, al centavo; la diferencia de redondeo se asigna para que la suma sea exactamente el monto. Ejemplo: excedente USD 1.000 y reserva aprobada del 30 % = USD 300; USD 700 entre bases de USD 6.000 y USD 4.000 → USD 420 y USD 280 (SAC2020 2.3 n.º 34).
- **CA-4.** Si el resultado es pérdida, no hay reparto y el cierre solo registra el resultado.
- **CA-5.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-6.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-7.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_con_periodo_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_periodo_contable__sin_borradores`: hay asientos en borrador
- Además, reglas genéricas: 18 de «Bitácora encadenada», 4 de «Inmutable», 4 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCerrarEjercicioYAbrirElSiguiente` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ContabilidadYCierreGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCerrarEjercicioYAbrirElSiguiente`, y su registro en `ModuloContabilidadYCierre.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaContabilidadViewModel` implementa `IPantalla` de U-01 con el permiso `d8.cerrar_ejercicio_y_abrir_el_siguiente`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-37, SCRUM-46, SCRUM-57
