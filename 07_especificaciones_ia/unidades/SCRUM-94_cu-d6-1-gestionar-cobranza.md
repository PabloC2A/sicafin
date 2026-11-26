# SCRUM-94 · CU-D6.1 Gestionar cobranza

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D6.1 Gestionar cobranza · módulo D6 Cartera y cobranza |
| Actor | Oficial de crédito (secundarios: Socio) |
| Sprint · puntos · prioridad | 8 · 3 · High |
| Permiso | `d6.gestionar_cobranza` · Oficial de crédito=E, Participantes externos (sin sesión)=Socio · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero gestionar cobranza.

**Resultado esperado:** Gestión registrada en el historial de cobranza.

**Precondición:** Hay créditos con cuotas vencidas.

**Flujo principal (de la ficha):**

1. El oficial consulta los créditos en mora y elige uno.
2. El sistema muestra los créditos con sus días de mora y la etapa que corresponde.
3. El oficial registra la gestión: etapa, medio, resultado y compromiso de pago.
4. El sistema registra la gestión sin cargo para el socio.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D6 Cartera y cobranza`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D6.1 Gestionar cobranza` · fragmentos: break
- Clases: ArchivoDigital, Credito, GestionCobranza (páginas: Aplicación · Cartera y cobranza | Crédito y cobranza | Tipos compartidos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Credito.aplicarAlivio, ServicioGestionarCobranza.consultarMora, ServicioGestionarCobranza.diferir, ServicioGestionarCobranza.registrarGestion
- Tablas físicas: `cmp_archivo_digital`, `cre_credito`, `cre_gestion_cobranza`, `cre_credito_alivio`, `cre_medida_alivio`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D6/CarteraYCobranza.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D6/ServicioGestionarCobranza.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/ArchivoDigital.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Dominio/CreditoYCobranza/GestionCobranza.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/ArchivoDigitalRepositorio.cs` (SQL con Dapper de `cmp_archivo_digital`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito`) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/GestionCobranzaRepositorio.cs` (SQL con Dapper de `cre_gestion_cobranza`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D6/CarteraYCobranzaGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D6/ModuloCarteraYCobranza.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/ArchivoDigitalPruebas.cs` · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/GestionCobranzaPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCartera.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaCarteraViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D6/ServicioGestionarCobranzaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCartera`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Etapas preventiva, extrajudicial y judicial
- Sin cargo por notificación
- JPRFM-2026-051-F Arts. 4 a 7 (DEC-71): el diferimiento extraordinario es potestativo y no se automatiza; hasta 90 días, una sola vez por deudor, cuotas trasladadas al final, sin interés ordinario, de mora ni cargos en el período, calificación congelada y sin reversar provisiones; la caja decide y el sistema valida los límites y guarda la evidencia

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-94/CA-n")]`.

- **CA-1.** Dado: Hay créditos con cuotas vencidas. Cuando se completa el flujo principal, entonces: Gestión registrada en el historial de cobranza.
- **CA-2.** Flujo 3a: La caja resolvió aplicar el diferimiento extraordinario de JPRFM-2026-051-F y el deudor lo aceptó por escrito: el oficial registra la reprogramación manual con la medida de alivio registrada, la resolución, la evaluación de afectación, la tabla informada y la aceptación; el sistema verifica que no pase de 90 días y que el deudor no tenga otro diferimiento, archiva la evidencia, registra el diferimiento con las cuotas trasladadas al final y termina.
- **CA-3.** Flujo 4a: La etapa es judicial: el sistema exige el número de juicio.
- **CA-4.** Desde los 180 días de vencimiento el crédito pasa a la etapa judicial con número de juicio y abogado patrocinador (UR-16).
- **CA-5.** Una prórroga o justificación de mora se registra con su respaldo en el expediente (UR-15).
- **CA-6.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-7.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-8.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 15 de «Bitácora encadenada», 3 de «Inmutable», 4 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioGestionarCobranza` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `CarteraYCobranzaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioGestionarCobranza`, y su registro en `ModuloCarteraYCobranza.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCarteraViewModel` implementa `IPantalla` de U-01 con el permiso `d6.gestionar_cobranza`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-63, SCRUM-40, SCRUM-51
