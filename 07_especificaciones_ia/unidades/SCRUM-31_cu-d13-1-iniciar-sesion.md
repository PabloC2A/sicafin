# SCRUM-31 · CU-D13.1 Iniciar sesión

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D13.1 Iniciar sesión · módulo D13 Seguridad y administración |
| Actor | Usuario interno |
| Sprint · puntos · prioridad | 2 · 3 · High |
| Permiso | `d13.iniciar_sesion` · Usuario interno=E · Estación de caja |

## Objetivo

Como usuario interno, quiero iniciar sesión.

**Resultado esperado:** Sesión abierta; cada acción queda atribuida a ella en la bitácora.

**Precondición:** Usuario ACTIVO (sin `fecha_baja`) perteneciente a persona natural; las cuentas técnicas no humanas (`nombre_usuario = 'sistema'` / persona jurídica) son rechazadas en el flujo interactivo `IniciarSesion` y solo operan sesiones internas de servicio.

**Flujo principal (de la ficha):**

1. El usuario ingresa su usuario y su clave.
2. El sistema verifica la clave.
3. El sistema abre la sesión con la IP y el dispositivo.
4. El sistema muestra el menú de los roles del usuario.

> Dónde se lee y se graba: `Usuario` y `SesionUsuario` se leen y graban con sus repositorios (`Repositorios/`, SQL directo con Dapper según `ADR-035`) dentro de la `UnidadDeTrabajo` de U-01. El método gRPC `IniciarSesion` está exento de token previo mediante `[AllowAnonymous]` en `ValidadorSesion` (U-01); los intentos fallidos y el bloqueo al alcanzar `Seguridad:MaxIntentosFallidos` (configuración institucional de seguridad definida en `ADR-032` y `U-01`, por defecto `5` intentos) se persisten mediante **registro secuencial** (primero `ROLLBACK` de la operación rechazada y, después, una transacción nueva `BEGIN IMMEDIATE … COMMIT` usando la sesión técnica dedicada en `ctx_sesion()`, exigida por los disparadores de auditoría). Los roles y permisos del usuario, para el menú, se leen con `ConsultaSql` de `aud_usuario_rol` y `aud_rol_permiso` (solo lectura; esas tablas no se escriben en esta unidad), y la respuesta del inicio de sesión los devuelve al escritorio. Vencimiento (CA-3, RNF-05): `ValidadorSesion` (de U-01, que esta unidad extiende) lleva la última actividad de cada sesión en la memoria del servicio, porque el esquema no tiene una columna para ella y no se cambia. Pasados los minutos de `Seguridad:MinutosInactividad` en la configuración del servicio (por defecto `30`), graba `fin` en `aud_sesion_usuario` con la propia sesión en `ctx_sesion()` y rechaza con `E-SEG-SESION-VENCIDA`. Una sesión abierta sin actividad en memoria (el servicio se reinició) se trata como vencida. Menú (paso 4): esta unidad extiende `MainWindow` y `MainWindowViewModel` (de U-00, conectados al catálogo por U-01). Primero muestran el inicio de sesión. Después, el menú solo con las pantallas del catálogo cuyo permiso tiene el usuario. Ante `E-SEG-SESION` o `E-SEG-SESION-VENCIDA` vuelven al inicio de sesión. Es lo único que se agrega a esos archivos.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D13 Seguridad y administración`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D13.1 Iniciar sesión` · fragmentos: break
- Máquina de estados: ES-10 (ES-10 Usuario)
- Clases: SesionUsuario, Usuario (páginas: Aplicación · Seguridad y administración | Seguridad, auditoría y datos personales)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ServicioIniciarSesion.iniciarSesion, Usuario.bloquear, Usuario.iniciarSesion
- Tablas físicas: `aud_sesion_usuario`, `aud_usuario`
- Librería decidida: argon2id con `Konscious.Security.Cryptography.Argon2` (véase `00_gobernanza/DECISIONES.md`, DEC-81); el rol arquitecto agrega el paquete en `Directory.Packages.props` con versión fija, la referencia en el `.csproj` del proyecto que lo usa y los `packages.lock.json` de ese proyecto y de todos los que lo heredan (`dotnet restore --use-lock-file`), para que `dotnet restore --locked-mode` pase

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D13/SeguridadYAdministracion.proto` (solo los mensajes de este caso de uso) · **crea**
- `Directory.Packages.props` (solo Konscious.Security.Cryptography.Argon2, con versión fija; ADR-033) · **extiende** (la crea U-00)
- `src/SICAFIN.Infraestructura.Datos/SICAFIN.Infraestructura.Datos.csproj` (solo la referencia a Konscious.Security.Cryptography.Argon2) · **extiende** (la crea U-00)
- `src/SICAFIN.Infraestructura.Datos/packages.lock.json` · **extiende** (la crea U-00)
- `src/SICAFIN.Servicio/packages.lock.json` (dependencias transitivas) · **extiende** (la crea U-00)
- `src/SICAFIN.Infraestructura.Operacion/packages.lock.json` (dependencias transitivas) · **extiende** (la crea U-00)
- `tests/SICAFIN.Pruebas/packages.lock.json` (dependencias transitivas) · **extiende** (la crea U-00)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D13/ServicioIniciarSesion.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/SesionUsuario.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/Usuario.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/SesionUsuarioRepositorio.cs` (SQL con Dapper de `aud_sesion_usuario`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/UsuarioRepositorio.cs` (SQL con Dapper de `aud_usuario`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D13/SeguridadYAdministracionGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D13/ModuloSeguridadYAdministracion.cs` (solo el registro de este caso de uso) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Seguridad/DerivadorClaves.cs` (implementación de IDerivadorClaves con argon2id) · **crea**
- `src/SICAFIN.Servicio/Sesion/ValidadorSesion.cs` (solo el vencimiento por inactividad, CA-3) · **extiende** (la crea U-01)
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/SesionUsuarioPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/UsuarioPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracion.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracionViewModel.cs` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/MainWindow.axaml(.cs)` (solo el inicio de sesión y el menú por roles) · **extiende** (la crea U-00)
- `src/SICAFIN.Escritorio/MainWindowViewModel.cs` (solo el inicio de sesión y el menú por roles) · **extiende** (la crea U-00)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D13/ServicioIniciarSesionPruebas.cs` · **crea**

## Interfaz afectada

`PantallaAdministracion`, en Estación de caja. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- OWASP ASVS 5.0 V6: la clave se guarda con una función de derivación resistente (argon2id)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-31/CA-n")]`.

- **CA-1.** Dado: Usuario ACTIVO perteneciente a persona natural. Cuando se completa el flujo principal sin token previo (`[AllowAnonymous]` en `IniciarSesion`), entonces: el sistema genera un token opaco aleatorio criptográfico de al menos 256 bits distinto de `sesion_usuario_id`, guarda únicamente `huella_token = sha256(token)` (única e inmutable) en `aud_sesion_usuario`, devuelve el token en claro una sola vez sobre TLS y cada acción posterior queda atribuida a `sesion_usuario_id` en la bitácora sin persistir ni registrar el token en `aud_bitacora_auditoria` ni en logs.
- **CA-2.** Flujo 2a: La clave no es válida: el sistema aplica **registro secuencial** (`ROLLBACK` de la operación y, después, una transacción nueva `BEGIN IMMEDIATE … COMMIT` con sesión técnica en `ctx_sesion()`) para persistir el intento fallido (`huella_token IS NULL`) y, al alcanzar el límite `Seguridad:MaxIntentosFallidos`, bloquea el usuario y encadena la bitácora. Cambiar `Seguridad:MaxIntentosFallidos` cambia el límite sin tocar el código.
- **CA-3.** La sesión expira tras los minutos configurados en `Seguridad:MinutosInactividad` y pide volver a autenticarse (RNF-05); cambiar `Seguridad:MinutosInactividad` cambia el plazo sin tocar el código.
- **CA-4.** El desbloqueo de un usuario solo lo hace un administrador con ese permiso (RNF-08).
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-7.** Reutilizar un `sesion_usuario_id` leído de `aud_bitacora_auditoria` en el encabezado `sicafin-sesion` falla (`E-SEG-SESION`), y enviar por gRPC el identificador de la sesión técnica interna de `sistema` (`01920000-0000-7000-8000-000000000001`) también falla (`E-SEG-SESION`); además, el token emitido en claro nunca aparece en `aud_sesion_usuario`, `aud_bitacora_auditoria` ni logs.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada», 1 de «Inmutable», 1 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioIniciarSesion` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SeguridadYAdministracionGrpc.cs`, que solo traduce el mensaje y llama a `ServicioIniciarSesion`, y su registro en `ModuloSeguridadYAdministracion.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaAdministracionViewModel` implementa `IPantalla` de U-01 con el permiso `d13.iniciar_sesion`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, U-00
