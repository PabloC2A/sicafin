# SCRUM-142 · CU-D13.9 Desbloquear o dar de baja a un usuario

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D13.9 Desbloquear o dar de baja a un usuario · módulo D13 Seguridad y administración |
| Actor | Administrador del sistema |
| Sprint · puntos · prioridad | 3 · 2 · High |
| Permiso | `d13.desbloquear_o_dar_de_baja_a_un_usuario` · Administrador del sistema=E · Equipo principal (consola de administración) |

## Objetivo

Como administrador del sistema, quiero desbloquear o dar de baja a un usuario.

**Resultado esperado:** Usuario ACTIVO que cambia su clave en el siguiente ingreso, o usuario en BAJA sin roles vigentes.

**Precondición:** Usuario BLOQUEADO (desbloqueo) o ACTIVO o BLOQUEADO (baja).

**Flujo principal (de la ficha):**

1. El administrador elige al usuario y la acción: desbloquearlo tras alcanzar el límite `Seguridad:MaxIntentosFallidos` de intentos fallidos o darlo de baja con su fecha.
2. El sistema aplica la acción sobre el usuario.
3. El sistema deja la acción en la bitácora y confirma.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D13 Seguridad y administración`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D13.9 Desbloquear o dar de baja a un usuario` · fragmentos: alt, break
- Máquina de estados: ES-10 (ES-10 Usuario)
- Clases: Usuario (páginas: Aplicación · Seguridad y administración | Seguridad, auditoría y datos personales)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ServicioDesbloquearODarDeBajaAUnUsuario.gestionarAcceso, Usuario.darDeBaja, Usuario.desbloquear
- Tablas físicas: `aud_usuario`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D13/SeguridadYAdministracion.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-31)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D13/ServicioDesbloquearODarDeBajaAUnUsuario.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/Usuario.cs` · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/UsuarioRepositorio.cs` (SQL con Dapper de `aud_usuario`) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Servicio/Modulos/D13/SeguridadYAdministracionGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Servicio/Modulos/D13/ModuloSeguridadYAdministracion.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-31)
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/UsuarioPruebas.cs` · **extiende** (la crea SCRUM-31)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracion.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracionViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D13/ServicioDesbloquearODarDeBajaAUnUsuarioPruebas.cs` · **crea**

## Interfaz afectada

`PantallaAdministracion`, en Equipo principal (consola de administración). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- El administrador no ve ni define la clave del usuario
- Un usuario en BAJA conserva su historial en la bitácora y no vuelve a ingresar

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-142/CA-n")]`.

- **CA-1.** Dado: Usuario `BLOQUEADO` (por alcanzar `Seguridad:MaxIntentosFallidos` en `SCRUM-31`) para desbloqueo, o `ACTIVO`/`BLOQUEADO` para baja. Cuando se completa el flujo principal, entonces: Usuario `ACTIVO` que reinicia su contador de fallos y cambia su clave en el siguiente ingreso, o usuario en `BAJA` sin roles vigentes.
- **CA-2.** Flujo 2a: Se pide la baja del único administrador del sistema: el sistema la rechaza y termina.
- **CA-3.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-4.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioDesbloquearODarDeBajaAUnUsuario` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SeguridadYAdministracionGrpc.cs`, que solo traduce el mensaje y llama a `ServicioDesbloquearODarDeBajaAUnUsuario`, y su registro en `ModuloSeguridadYAdministracion.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaAdministracionViewModel` implementa `IPantalla` de U-01 con el permiso `d13.desbloquear_o_dar_de_baja_a_un_usuario`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-31
