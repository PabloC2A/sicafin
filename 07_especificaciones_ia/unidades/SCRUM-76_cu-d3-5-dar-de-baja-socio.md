# SCRUM-76 · CU-D3.5 Dar de baja socio

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D3.5 Dar de baja socio · módulo D3 Socios |
| Actor | Secretario (secundarios: Órgano directivo) |
| Sprint · puntos · prioridad | 10 · 2 · Medium |
| Permiso | `d3.dar_de_baja_socio` · Secretario=E, Representante legal=P, Participantes externos (sin sesión)=Órgano directivo · Estación de gerencia y crédito |

## Objetivo

Como secretario, quiero dar de baja socio.

**Resultado esperado:** Socio RETIRADO, EXCLUIDO o FALLECIDO, con historial; liquidación pendiente.

**Precondición:** Socio ACTIVO.

**Flujo principal (de la ficha):**

1. El secretario registra la causa: retiro voluntario con su solicitud, exclusión con la resolución o fallecimiento con el acta.
2. El sistema cambia el estado del socio según la causa y guarda el historial.
3. El sistema deja pendiente la liquidación de haberes (CU-D3.6).
4. El sistema confirma la baja.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D3 Socios`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D3.5 Dar de baja socio` · fragmentos: alt, break, opt
- Máquina de estados: ES-01 (ES-01 Socio)
- Clases: Socio (páginas: Aplicación · Socios | Personas, socios y órganos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ServicioDarDeBajaSocio.darDeBaja, Socio.excluir, Socio.registrarFallecimiento, Socio.retirar
- Tablas físicas: `per_socio`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D3/Socios.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-40)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D3/ServicioDarDeBajaSocio.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Socio.cs` · **extiende** (la crea SCRUM-41)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/SocioRepositorio.cs` (SQL con Dapper de `per_socio`) · **extiende** (la crea SCRUM-41)
- `src/SICAFIN.Servicio/Modulos/D3/SociosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Servicio/Modulos/D3/ModuloSocios.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/SocioPruebas.cs` · **extiende** (la crea SCRUM-41)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaSocios.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Escritorio/Pantallas/PantallaSociosViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-40)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D3/ServicioDarDeBajaSocioPruebas.cs` · **crea**

## Interfaz afectada

`PantallaSocios`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Estatuto: causas de salida del socio
- Si los socios activos quedan por debajo de MINIMO_SOCIOS (10, norma de cajas Arts. 310.1.c y 318.2.f), el sistema genera la alerta para el representante legal y el órgano de control; la causal la declara la SEPS

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-76/CA-n")]`.

- **CA-1.** Dado: Socio ACTIVO. Cuando se completa el flujo principal, entonces: Socio RETIRADO, EXCLUIDO o FALLECIDO, con historial; liquidación pendiente.
- **CA-2.** Flujo 2a: El socio es dignatario en funciones: el sistema pide cesarlo antes (CU-D4.1) y termina.
- **CA-3.** Flujo 2b: El socio es garante de un crédito vigente: el sistema aplica la regla configurada por la caja y lo informa.
- **CA-4.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_per_socio__persona_natural`: solo una persona natural puede ser socia (JPRF Art. 306)
- Además, reglas genéricas: 3 de «Bitácora encadenada».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioDarDeBajaSocio` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SociosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioDarDeBajaSocio`, y su registro en `ModuloSocios.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaSociosViewModel` implementa `IPantalla` de U-01 con el permiso `d3.dar_de_baja_socio`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-106, SCRUM-40, SCRUM-41
