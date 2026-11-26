# SCRUM-72 · CU-D5.5 Conceder crédito

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D5.5 Conceder crédito · módulo D5 Originación de crédito |
| Actor | Oficial de crédito (secundarios: Socio) |
| Sprint · puntos · prioridad | 10 · 8 · High |
| Permiso | `d5.conceder_credito` · Oficial de crédito=E, Participantes externos (sin sesión)=Socio · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero conceder crédito.

**Resultado esperado:** Crédito CONCEDIDO con su tabla y su pagaré en custodia; aún sin desembolsar.

**Precondición:** Solicitud APROBADA (CU-D5.4).

**Flujo principal (de la ficha):**

1. El oficial formaliza el crédito aprobado: pagaré firmado y método de amortización.
2. El sistema toma la tasa que fija el manual aprobado, dentro de la máxima del segmento.
3. El sistema registra la concesión y genera la tabla con el método elegido y la base de días leída desde `BASE_DIAS_ANIO` vigente en `reg_parametro_normativo` (`v_reg_parametro_vigente` vía `IParametrosVigentes.baseDiasAnio`); el primer período irregular cobra los días reales y la última cuota cierra el saldo en cero.
4. El sistema muestra la tabla, la tasa efectiva anual, el plazo y las condiciones que se informan al socio.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D5 Originación de crédito`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D5.5 Conceder crédito`
- Máquina de estados: ES-05 (ES-05 Crédito), ES-21 (ES-21 Cuota de crédito)
- Actividad: AC-02 (AC-02 Conceder un crédito)
- Clases: Credito, ManualCredito (páginas: Aplicación · Originación de crédito | Crédito y cobranza | Originación de crédito)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IMetodoAmortizacion.generarTabla, IParametrosVigentes.baseDiasAnio, ManualCredito.tasaPara, ServicioConcederCredito.conceder
- Tablas físicas: `cre_credito`, `cre_cuota_credito`, `pla_manual_interno`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D5/OriginacionDeCredito.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-68)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D5/ServicioConcederCredito.cs` · **crea**
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Dominio/OriginacionDeCredito/ManualCredito.cs` · **extiende** (la crea SCRUM-66)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito` e incluye detalle `cre_cuota_credito` como parte del agregado) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/ManualCreditoRepositorio.cs` (SQL con Dapper de `pla_manual_interno`) · **extiende** (la crea SCRUM-66)
- `src/SICAFIN.Servicio/Modulos/D5/OriginacionDeCreditoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Servicio/Modulos/D5/ModuloOriginacionDeCredito.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-68)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/ManualCreditoPruebas.cs` · **extiende** (la crea SCRUM-66)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCredito.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCreditoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-68)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D5/ServicioConcederCreditoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCredito`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Interés sobre saldos; tasa efectiva real, no nominal × 12
- Base anual de cálculo leída desde `BASE_DIAS_ANIO` vigente en `reg_parametro_normativo` (`v_reg_parametro_vigente` vía `IParametrosVigentes.baseDiasAnio`), sin divisor fijo en el código
- Tasa dentro de la máxima del segmento
- JPRFM-2026-008-F Art. 7: la tabla informa al socio la tasa efectiva, el plazo y las condiciones (DEC-61)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-72/CA-n")]`.

- **CA-1.** Dado: Solicitud APROBADA (CU-D5.4). Cuando se completa el flujo principal, entonces: Crédito CONCEDIDO con su tabla y su pagaré en custodia; aún sin desembolsar.
- **CA-2.** La tasa efectiva anual no supera la máxima del segmento vigente; la comparación definitiva se hace al desembolsar, con la máxima del mes del desembolso (DEC-64; hallazgo H-6 del máster).
- **CA-3.** Método francés: cuota = P × i ÷ (1 − (1 + i)^−n), con i = tasa nominal anual × días del período ÷ `BASE_DIAS_ANIO` leído de `reg_parametro_normativo` vigente (`v_reg_parametro_vigente` vía `IParametrosVigentes.baseDiasAnio`), sin divisor fijo en el código. Ejemplo con valor semilla de prueba (`BASE_DIAS_ANIO = 360`): USD 10.000 a 12 meses al 15 % anual con períodos de 30 días → cuota USD 902,58 (SAC2020 1.1 n.º 1).
- **CA-4.** Método alemán: capital fijo P ÷ n e interés sobre el saldo; la primera cuota del mismo ejemplo es USD 833,33 + USD 125,00 = USD 958,33 (SAC2020 1.1 n.º 2). No existe método flat: el modelo solo admite FRANCES y ALEMAN.
- **CA-5.** Primer período irregular: el interés usa los días reales; con 45 días el interés de la primera cuota es USD 187,50 (SAC2020 1.1 n.º 4).
- **CA-6.** La última cuota absorbe el redondeo: la suma del capital de las cuotas es exactamente el monto concedido y el saldo final es USD 0,00 (SAC2020 1.1 n.º 5).
- **CA-7.** La tasa efectiva anual (TIE) se calcula con la TIR anualizada de los flujos de caja desde la tabla de cuotas **descontando cualquier retención, encaje o cargo inicial retenido al desembolso** (`flujo neto entregado = monto concedido − retenciones/cargos iniciales`), jamás como tasa nominal × 12: sin retenciones el ejemplo al 15 % nominal da 16,08 % efectiva, y toda retención incrementa la TIE validada contra la tasa máxima vigente del segmento (corrige la brecha de SAC2020 1.2 n.º 11).
- **CA-8.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-9.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-10.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-11.** Cambiar `BASE_DIAS_ANIO` en `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`, cerrando `vigente_hasta` e insertando una nueva versión vigente) modifica el cálculo de intereses y cuotas de las nuevas tablas de amortización sin tocar el código fuente.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 9 de «Bitácora encadenada».

## Restricciones técnicas y normativas

- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioConcederCredito` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `OriginacionDeCreditoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioConcederCredito`, y su registro en `ModuloOriginacionDeCredito.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCreditoViewModel` implementa `IPantalla` de U-01 con el permiso `d5.conceder_credito`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-70, SCRUM-68, SCRUM-51, SCRUM-66
