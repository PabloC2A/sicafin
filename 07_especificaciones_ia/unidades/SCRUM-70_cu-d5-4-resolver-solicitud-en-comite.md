# SCRUM-70 · CU-D5.4 Resolver solicitud en comité

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D5.4 Resolver solicitud en comité · módulo D5 Originación de crédito |
| Actor | Oficial de crédito (secundarios: Comité de crédito) |
| Sprint · puntos · prioridad | 9 · 5 · High |
| Permiso | `d5.resolver_solicitud_en_comite` · Oficial de crédito=E, Participantes externos (sin sesión)=Comité de crédito · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero resolver solicitud en comité.

**Resultado esperado:** Solicitud APROBADA o NEGADA con resolución y votos.

**Precondición:** Solicitud analizada (CU-D5.3).

**Flujo principal (de la ficha):**

1. El oficial presenta la solicitud analizada al comité.
2. El sistema consulta en el manual de crédito aprobado el nivel de aprobación que corresponde al monto y al riesgo.
3. El sistema verifica que el expediente esté completo.
4. El sistema muestra el nivel y las firmas requeridas.
5. El oficial registra el voto de cada vocal y la resolución de la sesión.
6. El sistema registra cada voto; un vocal con conflicto de interés no vota.
7. El sistema registra la resolución en la sesión.
8. El sistema registra la decisión del comité según los votos: aprobada si los favorables llegan a las firmas del nivel; si no, negada con el motivo.
9. El sistema notifica la resolución al socio.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D5 Originación de crédito`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D5.4 Resolver solicitud en comité` · fragmentos: alt, break, loop
- Máquina de estados: ES-04 (ES-04 Solicitud de crédito)
- Actividad: AC-02 (AC-02 Conceder un crédito)
- Clases: ManualCredito, Sesion, SolicitudCredito (páginas: Aplicación · Originación de crédito | Originación de crédito | Personas, socios y órganos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ManualCredito.nivelPara, ServicioResolverSolicitudEnComite.presentarAComite, ServicioResolverSolicitudEnComite.resolver, Sesion.adoptar, SolicitudCredito.aprobar, SolicitudCredito.expedienteCompleto, SolicitudCredito.negar, SolicitudCredito.votar
- Tablas físicas: `cre_nivel_aprobacion`, `cre_solicitud_credito`, `gob_resolucion_organo`, `gob_sesion`, `pla_manual_interno`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D5/OriginacionDeCredito.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-68)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D5/ServicioResolverSolicitudEnComite.cs` · **crea**
- `src/SICAFIN.Dominio/OriginacionDeCredito/ManualCredito.cs` · **extiende** (la crea SCRUM-66)
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Sesion.cs` · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Dominio/OriginacionDeCredito/SolicitudCredito.cs` · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/ManualCreditoRepositorio.cs` (SQL con Dapper de `pla_manual_interno`) · **extiende** (la crea SCRUM-66)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/SesionRepositorio.cs` (SQL con Dapper de `gob_sesion`) · **extiende** (la crea SCRUM-43)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/SolicitudCreditoRepositorio.cs` (SQL con Dapper de `cre_solicitud_credito`) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Servicio/Modulos/D5/OriginacionDeCreditoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Servicio/Modulos/D5/ModuloOriginacionDeCredito.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-68)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/ManualCreditoPruebas.cs` · **extiende** (la crea SCRUM-66)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/SesionPruebas.cs` · **extiende** (la crea SCRUM-43)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/SolicitudCreditoPruebas.cs` · **extiende** (la crea SCRUM-68)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCredito.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCreditoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-68)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D5/ServicioResolverSolicitudEnComitePruebas.cs` · **crea**

## Interfaz afectada

`PantallaCredito`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Niveles de aprobación del manual de crédito
- Sin votos con conflicto de interés

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-70/CA-n")]`.

- **CA-1.** Dado: Solicitud analizada (CU-D5.3). Cuando se completa el flujo principal, entonces: Solicitud APROBADA o NEGADA con resolución y votos.
- **CA-2.** Flujo 3a: Falta un documento: el sistema no presenta la solicitud (CU-D5.2) y termina.
- **CA-3.** Flujo 6a: El socio está sobreendeudado y el comité acepta la excepción: el sistema la registra con su justificación.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 15 de «Bitácora encadenada», 3 de «Inmutable», 4 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioResolverSolicitudEnComite` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `OriginacionDeCreditoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioResolverSolicitudEnComite`, y su registro en `ModuloOriginacionDeCredito.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCreditoViewModel` implementa `IPantalla` de U-01 con el permiso `d5.resolver_solicitud_en_comite`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-68, SCRUM-69, SCRUM-66, SCRUM-43
