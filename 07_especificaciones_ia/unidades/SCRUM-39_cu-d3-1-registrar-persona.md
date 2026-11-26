# SCRUM-39 · CU-D3.1 Registrar persona

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D3.1 Registrar persona · módulo D3 Socios |
| Actor | Secretario |
| Sprint · puntos · prioridad | 3 · 5 · High |
| Permiso | `d3.registrar_persona` · Secretario=E · Estación de gerencia y crédito |

## Objetivo

Como secretario, quiero registrar persona.

**Resultado esperado:** Persona registrada una sola vez, con dirección, contactos, relaciones y consentimiento.

**Precondición:** —

**Flujo principal (de la ficha):**

1. El secretario ingresa la identificación.
2. El sistema valida la identificación y verifica que la persona no exista: se registra una sola vez.
3. El secretario ingresa los datos personales, la dirección, los contactos y las relaciones de parentesco, sociedad o dependencia.
4. El sistema registra la persona con su dirección vigente.
5. El sistema registra cada contacto y cada relación de vinculación.
6. El sistema pide el consentimiento de datos del titular (CU-D3.2).
7. El sistema confirma el registro.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D3 Socios`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D3.1 Registrar persona` · fragmentos: break, loop
- Clases: ArchivoDigital, ConsentimientoDatos, Persona (páginas: Aplicación · Socios | Personas, socios y órganos | Tipos compartidos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Persona.agregarContacto, Persona.agregarDireccion, Persona.otorgarConsentimiento, Persona.relacionarCon, Persona.revocarConsentimiento, ServicioRegistrarConsentimientoDeDatos.otorgarConsentimiento, ServicioRegistrarConsentimientoDeDatos.revocarConsentimiento, ServicioRegistrarPersona.buscarPersona, ServicioRegistrarPersona.registrarPersona
- Tablas físicas: `cmp_archivo_digital`, `per_consentimiento_datos`, `per_persona`, `per_persona_contacto`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D3/Socios.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-40)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D3/ServicioRegistrarPersona.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/ArchivoDigital.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/ConsentimientoDatos.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Persona.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/ArchivoDigitalRepositorio.cs` (SQL con Dapper de `cmp_archivo_digital`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/ConsentimientoDatosRepositorio.cs` (SQL con Dapper de `per_consentimiento_datos`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/PersonaRepositorio.cs` (SQL con Dapper de `per_persona`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Servicio/Modulos/D3/SociosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Servicio/Modulos/D3/ModuloSocios.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/ArchivoDigitalPruebas.cs` · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/ConsentimientoDatosPruebas.cs` · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/PersonaPruebas.cs` · **extiende** (la crea SCRUM-40)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaSocios.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Escritorio/Pantallas/PantallaSociosViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-40)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D3/ServicioRegistrarPersonaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaSocios`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Identificación validada (cédula, RUC, pasaporte o refugiado)
- LOPDP: consentimiento por finalidad

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-39/CA-n")]`.

- **CA-1.** Cuando se completa el flujo principal, entonces: Persona registrada una sola vez, con dirección, contactos, relaciones y consentimiento.
- **CA-2.** Flujo 2a: La persona ya existe: el sistema muestra su registro para actualizar sus contactos y termina.
- **CA-3.** La cédula se valida con el algoritmo módulo 10 y el RUC con su dígito verificador; si no pasa, el sistema muestra «Cédula inválida — verifique el número» y no deja continuar (RF-03).
- **CA-4.** Una cédula ya registrada muestra «Cédula ya registrada — verificar con el socio existente» (HU006 del máster).
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 12 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRegistrarPersona` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SociosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRegistrarPersona`, y su registro en `ModuloSocios.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaSociosViewModel` implementa `IPantalla` de U-01 con el permiso `d3.registrar_persona`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-40
