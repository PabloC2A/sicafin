# SCRUM-61 · CU-D15.7 Sellar bitácora

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D15.7 Sellar bitácora · módulo D15 Procesos programados |
| Actor | Reloj del sistema |
| Sprint · puntos · prioridad | 6 · 2 · Medium |
| Permiso | `d15.sellar_bitacora` · Reloj del sistema=E · Equipo principal · SICAFIN.Servicio (planificador) |

## Objetivo

Como reloj del sistema, quiero sellar bitácora.

**Resultado esperado:** Sello diario de la bitácora con su comprobante emitido; cualquier alteración posterior se detecta (CU-D14.4).

**Precondición:** Fin del día.

**Flujo principal (de la ficha):**

1. El reloj dispara el cierre del día.
2. El sistema calcula la huella raíz de los eventos del día, encadenados, y guarda el sello.
3. El sistema emite el comprobante del sello con la huella raíz, para que se anote en el acta mensual del órgano de control, lo archiva con su huella y registra la emisión en el sello.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D15 Procesos programados`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D15.7 Sellar bitácora`
- Escenarios de arquitectura: SC-4
- Clases: ArchivoDigital, EventoBitacora, SelloBitacora (páginas: Aplicación · Procesos programados | Seguridad, auditoría y datos personales | Tipos compartidos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IBitacora.sellarDia, SelloBitacora.adjuntarComprobante, ServicioSellarBitacora.sellarDia
- Tablas físicas: `aud_bitacora_auditoria`, `aud_sello_bitacora`, `cmp_archivo_digital`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D15/ProcesosProgramados.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D15/ServicioSellarBitacora.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/ArchivoDigital.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/EventoBitacora.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/SelloBitacora.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Bitacora.cs` (implementación de IBitacora, si aún no existe) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/ArchivoDigitalRepositorio.cs` (SQL con Dapper de `cmp_archivo_digital`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/EventoBitacoraRepositorio.cs` (SQL con Dapper de `aud_bitacora_auditoria`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/SelloBitacoraRepositorio.cs` (SQL con Dapper de `aud_sello_bitacora`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D15/ProcesosProgramadosGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D15/ModuloProcesosProgramados.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/ArchivoDigitalPruebas.cs` · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/EventoBitacoraPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/SelloBitacoraPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesos.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesosViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D15/ServicioSellarBitacoraPruebas.cs` · **crea**

## Interfaz afectada

`PlanificadorProcesos`, en Equipo principal · SICAFIN.Servicio (planificador). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- SEPS-2025-0174 Art. 53: bitácora inalterable
- Anclaje externo (DEC-78): el hash raíz se imprime y una persona del órgano de control lo anota en el acta mensual; el sistema emite el comprobante y registra la emisión, no firma el acta

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-61/CA-n")]`.

- **CA-1.** Dado: Fin del día. Cuando se completa el flujo principal, entonces: Sello diario de la bitácora con su comprobante emitido; cualquier alteración posterior se detecta (CU-D14.4).
- **CA-2.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-3.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-4.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_aud_bitacora_auditoria__cadena`: la cadena de huellas no coincide
- `trg_aud_bitacora_auditoria__con_sesion`: toda escritura necesita la sesion del usuario que la hace (ctx_sesion)
- `trg_aud_bitacora_auditoria__sello_unico`: el evento ya fue sellado
- Además, reglas genéricas: 6 de «Bitácora encadenada», 3 de «Inmutable», 3 de «Sin borrado».

## Restricciones técnicas y normativas

- **P-02:** Anclaje externo de la huella de la bitácora. *En el código:* Obligatorio: CU-D15.7 sella el día, emite el comprobante con el hash raíz y registra la emisión en el sello; la persona lo anota en el acta.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioSellarBitacora` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ProcesosProgramadosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioSellarBitacora`, y su registro en `ModuloProcesosProgramados.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PlanificadorProcesosViewModel` implementa `IPantalla` de U-01 con el permiso `d15.sellar_bitacora`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-40
