# SCRUM-69 · CU-D5.3 Analizar capacidad de pago

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D5.3 Analizar capacidad de pago · módulo D5 Originación de crédito |
| Actor | Oficial de crédito |
| Sprint · puntos · prioridad | 8 · 5 · High |
| Permiso | `d5.analizar_capacidad_de_pago` · Oficial de crédito=E · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero analizar capacidad de pago.

**Resultado esperado:** Análisis registrado; la solicitud pasa a comité.

**Precondición:** Expediente completo (CU-D5.2).

**Flujo principal (de la ficha):**

1. El oficial ingresa ingresos, gastos, deudas, la evaluación 5C y, si la caja revisa el buró fuera del sistema, su fecha y puntaje.
2. El sistema registra el resultado del buró que el oficial ingresó a mano, con el consentimiento del socio.
3. El sistema verifica si el socio está vinculado a dignatarios o empleados.
4. El sistema registra el análisis con el resultado del buró ingresado a mano.
5. El sistema muestra la capacidad de pago, el endeudamiento y la recomendación.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D5 Originación de crédito`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D5.3 Analizar capacidad de pago` · fragmentos: break
- Máquina de estados: ES-04 (ES-04 Solicitud de crédito)
- Actividad: AC-02 (AC-02 Conceder un crédito)
- Clases: Persona, SolicitudCredito (páginas: Aplicación · Originación de crédito | Originación de crédito | Personas, socios y órganos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Persona.esVinculadaA, ServicioAnalizarCapacidadDePago.analizar, ServicioAnalizarCapacidadDePago.desistir, SolicitudCredito.analizar, SolicitudCredito.desistir
- Tablas físicas: `cre_analisis_credito`, `cre_solicitud_credito`, `per_persona`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D5/OriginacionDeCredito.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-68)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D5/ServicioAnalizarCapacidadDePago.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Persona.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Dominio/OriginacionDeCredito/SolicitudCredito.cs` · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/PersonaRepositorio.cs` (SQL con Dapper de `per_persona`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/SolicitudCreditoRepositorio.cs` (SQL con Dapper de `cre_solicitud_credito`) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Servicio/Modulos/D5/OriginacionDeCreditoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Servicio/Modulos/D5/ModuloOriginacionDeCredito.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-68)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/PersonaPruebas.cs` · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/SolicitudCreditoPruebas.cs` · **extiende** (la crea SCRUM-68)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCredito.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCreditoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-68)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D5/ServicioAnalizarCapacidadDePagoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCredito`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Consentimiento del socio para revisar el buró
- Límites a vinculados
- El sistema no se conecta a ningún buró: el puntaje es un dato opcional que escribe el oficial

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-69/CA-n")]`.

- **CA-1.** Dado: Expediente completo (CU-D5.2). Cuando se completa el flujo principal, entonces: Análisis registrado; la solicitud pasa a comité.
- **CA-2.** Flujo 3a: El socio es vinculado: el análisis lo marca y la resolución exige el nivel de aprobación de vinculados.
- **CA-3.** El sistema no se conecta a ningún buró ni registro crediticio; el puntaje es un dato opcional que escribe el oficial.
- **CA-4.** Flujo 1a: El socio desiste de la solicitud: el oficial registra el motivo, la solicitud queda DESISTIDA y termina (también antes del análisis).
- **CA-5.** El sistema no usa el género como criterio de evaluación del crédito (JPRFM-2026-008-F Art. 4; DEC-61).
- **CA-6.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-7.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 9 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAnalizarCapacidadDePago` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `OriginacionDeCreditoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAnalizarCapacidadDePago`, y su registro en `ModuloOriginacionDeCredito.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCreditoViewModel` implementa `IPantalla` de U-01 con el permiso `d5.analizar_capacidad_de_pago`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-68, SCRUM-40
