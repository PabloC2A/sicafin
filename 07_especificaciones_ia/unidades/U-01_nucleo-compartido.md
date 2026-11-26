# U-01 · Núcleo compartido: puertos, resultado, dinero, contrato base, sesión, idempotencia, persistencia y composición

| | |
|---|---|
| Clave Jira | **SCRUM-155** (épica `SCRUM-6`, Sprint 1, `V1`) |
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica habilitante de la V1 (DEC-81, DEC-82) |
| Sprint | 1, después de U-00 (`SCRUM-154`) y SCRUM-80 |
| Puntos | 13 (en Jira `SCRUM-155`, Sprint 1; DEC-82) |

## Objetivo

Crear una sola vez lo que todas las unidades comparten, para que ninguna lo invente ni lo duplique: los puertos de aplicación, `Resultado<T>` y `Error`, `Dinero` y `Tasa`, el mensaje base del contrato gRPC, la unidad de trabajo con su idempotencia, la sesión, la lectura de parámetros vigentes, la base de la persistencia (unidad de trabajo, manejadores de tipo de Dapper y consultas SQL, `ADR-035`) y la composición de los dos ejecutables (host gRPC, registro de servicios, menú y navegación del escritorio). Las demás unidades dependen de U-01 y **solo extienden** estas piezas (regla de propiedad de la especificación general, sección 10). La ubicación de los puertos sigue `ADR-034`: los puertos que la aplicación necesita residen en `SICAFIN.Aplicacion/Puertos/` y los implementa la infraestructura; las estrategias de cálculo residen en `SICAFIN.Dominio/Estrategias/`.

| Puerto (`src/SICAFIN.Aplicacion/Puertos/`) | Qué representa |
|---|---|
| `IParametrosVigentes` | lee reg_parametro_normativo según su vigencia |
| `IBitacora` | disparadores de bitácora encadenada, sello diario y verificación de la cadena |
| `IConsultasContables` | vistas v_con_* y 06_consultas_reportes_basicos.sql |
| `IActualizadorBase` | aplica las migraciones y fija PRAGMA user_version |
| `IExportadorReporte` | generación PDF/Excel en servidor (`SICAFIN.Infraestructura.Reportes`); vista previa e impresión en `SICAFIN.Escritorio` |
| `IRespaldoBase` | respaldo en línea cifrado (`SqliteConnection.BackupDatabase` hacia destino `cipher=sqlcipher&legacy=4`) con verificación automática de cabecera no-plaintext, huella y restauración |
| `IImportadorApertura` | plantillas de apertura y plan de cuentas |
| `ISesion` | usuario, rol y sesión de quien llama; la toma el servicio del encabezado de la llamada e incluye el ámbito interno `AmbitoSistema()` para conmutar y restablecer `ctx_sesion()` hacia la sesión técnica de `sistema` en operaciones internas (`SCRUM-83`, `SCRUM-31`, `D15`) |
| `IUnidadDeTrabajo` | transacción `BEGIN IMMEDIATE … COMMIT`, idempotencia por identificador de comando y confirmación |
| `ITraductorErrores` | traduce todo rechazo de la base a un `Error` por el código estable (`E-…`) con que comienza el mensaje del disparador (`ADR-034`) y mensaje en español con ortografía completa (`DEC-06`), sin exponer nunca el texto crudo de SQLite (lo implementa SCRUM-81) |
| `IDerivadorClaves` | deriva y verifica claves con argon2id (lo implementa SCRUM-31 con Konscious, ADR-033) |

Los repositorios no tienen puerto genérico: cada unidad que crea una raíz de agregado crea su puerto `I<Raiz>Repositorio` en `SICAFIN.Aplicacion/Puertos/` y su implementación en `SICAFIN.Infraestructura.Datos/Repositorios/<Paquete>/` (`ADR-035`).

| Estrategia de dominio (`src/SICAFIN.Dominio/Estrategias/`) | Qué representa |
|---|---|
| `IGeneradorEstructura` | GeneradorB11, GeneradorD01, GeneradorC02, GeneradorResu y GeneradorRegistroCrediticio, clases del dominio |
| `IMetodoAmortizacion` | MetodoFrances y MetodoAleman, clases del dominio |

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/Comun/comun.proto` · **crea**
- `src/SICAFIN.Servicio/Program.cs` (solo la llamada al host y al registro de servicios, CA-7 y CA-11) · **extiende** (la crea U-00)
- `src/SICAFIN.Servicio/Host/ServidorGrpc.cs` · **crea**
- `src/SICAFIN.Servicio/Host/RegistroServicios.cs` · **crea**
- `src/SICAFIN.Servicio/Host/IModuloServicio.cs` · **crea**
- `src/SICAFIN.Escritorio/App.axaml(.cs)` (solo la llamada a la composición, CA-12) · **extiende** (la crea U-00)

**Backend Developer**

- `src/SICAFIN.Aplicacion/Puertos/IParametrosVigentes.cs` · **crea**
- `src/SICAFIN.Aplicacion/Puertos/IBitacora.cs` · **crea**
- `src/SICAFIN.Aplicacion/Puertos/IConsultasContables.cs` · **crea**
- `src/SICAFIN.Aplicacion/Puertos/IActualizadorBase.cs` · **crea**
- `src/SICAFIN.Aplicacion/Puertos/IExportadorReporte.cs` · **crea**
- `src/SICAFIN.Aplicacion/Puertos/IRespaldoBase.cs` · **crea**
- `src/SICAFIN.Aplicacion/Puertos/IImportadorApertura.cs` · **crea**
- `src/SICAFIN.Aplicacion/Puertos/ISesion.cs` · **crea**
- `src/SICAFIN.Aplicacion/Puertos/IUnidadDeTrabajo.cs` · **crea**
- `src/SICAFIN.Aplicacion/Puertos/ITraductorErrores.cs` · **crea**
- `src/SICAFIN.Aplicacion/Puertos/IDerivadorClaves.cs` · **crea**
- `src/SICAFIN.Dominio/Estrategias/IGeneradorEstructura.cs` · **crea**
- `src/SICAFIN.Dominio/Estrategias/IMetodoAmortizacion.cs` · **crea**
- `src/SICAFIN.Dominio/Comun/Resultado.cs` · **crea**
- `src/SICAFIN.Dominio/Comun/Dinero.cs` · **crea**
- `src/SICAFIN.Dominio/Comun/Tasa.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/UnidadDeTrabajo.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/ParametrosVigentes.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Persistencia/ManejadoresDeTipo.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Persistencia/ConsultaSql.cs` · **crea**
- `src/SICAFIN.Servicio/Sesion/ValidadorSesion.cs` · **crea**
- `src/SICAFIN.Servicio/Sesion/SesionActual.cs` · **crea**
- `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/Comun/ResultadoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/Comun/DineroPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/Comun/PuertosPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Servicios/CanalServicio.cs` · **crea**
- `src/SICAFIN.Escritorio/Composicion.cs` · **crea**
- `src/SICAFIN.Escritorio/Navegacion/IPantalla.cs` · **crea**
- `src/SICAFIN.Escritorio/Navegacion/CatalogoPantallas.cs` · **crea**
- `src/SICAFIN.Escritorio/MainWindow.axaml(.cs)` (solo el menú del catálogo y la región de contenido, CA-12) · **extiende** (la crea U-00)
- `src/SICAFIN.Escritorio/MainWindowViewModel.cs` (solo el menú del catálogo y la región de contenido, CA-12) · **extiende** (la crea U-00)

**QA Engineer**

- `tests/SICAFIN.Pruebas/Nucleo/UnidadDeTrabajoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Nucleo/ParametrosVigentesPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Nucleo/SesionPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Nucleo/ServidorGrpcPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Nucleo/PersistenciaPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Nucleo/ComposicionPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Nucleo/NavegacionPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Nucleo/CanalServicioPruebas.cs` (CA-13) · **crea**
- `tests/SICAFIN.Pruebas/Nucleo/ObservabilidadPruebas.cs` (CA-14) · **crea**
- `tests/SICAFIN.Pruebas/Arquitectura/CachePruebas.cs` (CA-15) · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "U-01/CA-n")]`.

- **CA-1.** `Resultado<T>` representa un éxito con su valor o un `Error` con código estable, mensaje y tipo (funcional o técnico). `Error.Funcional(codigo, mensaje)` y `Error.Tecnico(codigo, mensaje)` son las únicas formas de crearlo; un servicio nunca lanza una excepción para un rechazo funcional.
- **CA-2.** `Dinero` guarda centavos enteros exactos en `long`: suma y resta exactas, sin `float` ni `decimal` persistido; `Dinero.DeCentavos(long)` construye el monto entero sin redondeo adicional y toda conversión desde `decimal` o desde cálculos en millonésimas redondea al centavo con `MidpointRounding.AwayFromZero`. `Tasa` guarda millonésimas en `long`. Las pruebas de dominio cubren el redondeo y el desborde.
- **CA-3.** Los 11 puertos de la tabla existen en `SICAFIN.Aplicacion/Puertos/` y las 2 estrategias en `SICAFIN.Dominio/Estrategias/`, con las operaciones del diagrama de clases o las de esta unidad (`ISesion`, `IUnidadDeTrabajo`, `ITraductorErrores`, `IDerivadorClaves`). `SICAFIN.Dominio` sigue sin referencias y no contiene puertos de aplicación (prueba de arquitectura de U-00). `PuertosPruebas.cs` lo comprueba por reflexión sobre los ensamblados de dominio y aplicación.
- **CA-4.** `UnidadDeTrabajo` abre la conexión con la fábrica de SCRUM-80 configurando explícitamente **`Pooling=False`** (garantizando conexiones limpias sin reutilización de estado de sesión entre llamadas gRPC concurrentes), inicia la transacción mediante `SqliteConnection.BeginTransaction(deferred: false)` (`BEGIN IMMEDIATE`) y entrega la conexión y la transacción a los repositorios (`ADR-035`; nunca una transacción `DEFERRED`), confirma con `COMMIT` y, ante cualquier fallo, deshace todo. Para rechazos que exigen registrar un evento auditado (alertas PLA en `pla_alerta_lavado` para `SCRUM-84` o intentos fallidos de inicio de sesión en `SCRUM-31`), nunca abre una segunda conexión concurrente (evitando `SQLITE_BUSY` con escritor único), sino que ejecuta **registro secuencial**: `ROLLBACK` de la operación rechazada y, después, una transacción nueva `BEGIN IMMEDIATE … COMMIT` que escribe la alerta PLA o el intento fallido. Un rechazo de la base nunca llega al usuario con el texto crudo de SQLite ni del `RAISE`: se traduce siempre mediante `ITraductorErrores`, por el código con que comienza el mensaje del disparador, a un `Error` con código estable (`E-…`) y mensaje redactado en español de Ecuador con ortografía completa y tildes conforme a `DEC-06` (lo implementa SCRUM-81; el traductor de respaldo de U-01 devuelve el código genérico `E-DAT-000` con un mensaje claro en español completo y registra el nombre del disparador únicamente en el log interno de diagnóstico, nunca en la interfaz). Asimismo, `IRespaldoBase` exige verificar automáticamente que toda copia de respaldo generada con `SqliteConnection.BackupDatabase` hacia destino cifrado (`ADR-031`) no inicia con la cabecera en texto plano `"SQLite format 3"`.
- **CA-5.** Idempotencia: el identificador del comando (UUIDv7) es el identificador del registro principal que crea la operación de escritura (por ejemplo, `tes_transaccion.transaccion_id`). `YaProcesado(comandoId)` aplica únicamente a comandos de escritura (las consultas de solo lectura no usan `YaProcesado`); busca ese registro y, si existe, devuelve el resultado original sin volver a escribir; un comando que solo cambia un estado ya alcanzado devuelve el mismo resultado. La prueba repite un comando y comprueba que no hay una segunda fila ni un segundo evento de bitácora.
- **CA-6.** Sesión (`ADR-032`): al iniciar sesión en SCRUM-31 (CU-D13.1), el servicio genera un **token opaco aleatorio criptográfico de al menos 256 bits** (`RandomNumberGenerator.GetBytes(32)`), completamente independiente de `sesion_usuario_id`, y almacena únicamente su resumen SHA-256 en `aud_sesion_usuario.huella_token` (único e inmutable); el token en claro nunca se persiste en la base ni se registra en `aud_bitacora_auditoria` ni en logs. El escritorio envía ese token en el encabezado gRPC `sicafin-sesion` sobre TLS, con expiración deslizante configurada en `Seguridad:MinutosInactividad` (por defecto `30` minutos), bloqueo por intentos fallidos configurado en `Seguridad:MaxIntentosFallidos` (por defecto `5` intentos) y revocación inmediata en cierre o baja. `ValidadorSesion` exime explícitamente con `[AllowAnonymous]` la operación `IniciarSesion` (`SCRUM-31`), calcula `sha256(token)` para buscar la sesión por `huella_token`, rechaza siempre por gRPC la sesión técnica interna de `sistema` (`01920000-0000-7000-8000-000000000001` / `4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1`, cuya `huella_token` es `NULL` y solo es utilizable dentro del propio servicio), rechaza con `E-SEG-SESION` cualquier llamada sin encabezado, con token inválido, expirado, revocado/cerrado (`fin` no nulo) o de un usuario no activo, y nunca toma el autor del comando del mensaje: lo toma de la sesión. `SesionActual` implementa `ISesion` (usuario, rol, sesión) y propaga el `sesion_usuario_id` resuelto a `ctx_sesion()` mediante **`AsyncLocal` con limpieza determinista** al concluir cada llamada (en conjunto con `Pooling=False`). Expone además el ámbito interno desechable `AmbitoSistema()` (restringido a `SICAFIN.Servicio` / `SICAFIN.Infraestructura.Datos` y nunca invocable desde encabezados gRPC), que guarda el `sesion_usuario_id` actual, conmuta `ctx_sesion()` a la sesión técnica interna de `sistema` (`01920000-0000-7000-8000-000000000001`) y **restablece incondicionalmente** el valor previo en `Dispose()` (`try … finally`); este mecanismo se emplea dentro de la misma transacción para la contabilización automática (`SCRUM-83`), en la transacción secuencial de auditoría de intentos fallidos de inicio de sesión (`SCRUM-31`) y en procesos programados (`D15`). `SesionPruebas.cs` incluye pruebas que verifican: (a) reutilizar un `sesion_usuario_id` tomado de `aud_bitacora_auditoria` como token `sicafin-sesion` falla con `E-SEG-SESION`; (b) enviar el identificador de la sesión técnica de `sistema` (`01920000-0000-7000-8000-000000000001`) por gRPC falla con `E-SEG-SESION`; (c) el token en claro no aparece en `aud_sesion_usuario`, `aud_bitacora_auditoria` ni logs; y (d) `AmbitoSistema()` conmuta `ctx_sesion()` a `sistema` y restablece siempre la sesión humana previa al salir, incluso si ocurre una excepción. El vencimiento por inactividad (RNF-05) lo agrega SCRUM-31 en `ValidadorSesion`.
- **CA-7.** `ServidorGrpc` levanta Kestrel con HTTP/2 y TLS sobre certificado con **SAN DNS y dirección IP de la LAN** emitido por CA interna privada (`ADR-032`), configurando límites explícitos (`MaxReceiveMessageSize` y `MaxSendMessageSize >= 32 MB`) o *streaming* de servidor para entregas mayores a 4 MB (`SCRUM-147`) y limitación de tasa (*rate limiting*, `Microsoft.AspNetCore.RateLimiting`) en autenticación y endpoints críticos. `comun.proto` define `ComandoId`, `Error`, `Dinero` (centavos) y el encabezado de sesión (`sicafin-sesion`), y lo importan los `.proto` de cada módulo.
- **CA-8.** `ParametrosVigentes` implementa `IParametrosVigentes`: devuelve el valor de `reg_parametro_normativo` vigente a una fecha y, si no hay versión vigente, devuelve «sin valor» (no una excepción ni un valor por defecto escrito en el código). Es la única implementación: las unidades que necesitan un parámetro nuevo lo leen por código de parámetro, sin tocar esta clase.
- **CA-9.** `CanalServicio` (escritorio) abre el canal gRPC con TLS hacia el servicio validando el certificado mediante *pinning* SPKI (huella SHA-256 de la clave pública de la CA interna, `ADR-032`) y límites de mensaje alineados (`MaxReceiveMessageSize >= 32 MB` / *streaming*), agrega el encabezado de sesión cuando hay una (`EstablecerSesion`, que llama SCRUM-31) y entrega los clientes generados de cada módulo (`Cliente<T>()`); el escritorio no referencia `SICAFIN.Infraestructura.Datos`, `SICAFIN.Infraestructura.Reportes`, `QuestPDF`, `ClosedXML` ni librerías comerciales de Avalonia Pro.
- **CA-10.** Persistencia (`ADR-035`): `SICAFIN.Infraestructura.Datos` accede a la base solo con `Microsoft.Data.Sqlite.Core` y `Dapper`, sobre la conexión y la transacción `BEGIN IMMEDIATE` que entrega `UnidadDeTrabajo`; ninguna clase abre otra conexión ni otra transacción. `ManejadoresDeTipo` registra una sola vez los manejadores de tipo de Dapper: `Guid` como texto en minúsculas de 36 caracteres, `DateOnly` como `yyyy-MM-dd`, marcas de tiempo en UTC como `yyyy-MM-ddTHH:mm:ss.fffZ`, y `Dinero` y `Tasa` como enteros `long`. No se usan EF Core, migraciones ni `EnsureCreated`: el esquema canónico es `03_datos/modelo-fisico-sqlite/` (sincronizado con `sqlite/`). `ConsultaSql` ejecuta SQL parametrizado con Dapper sobre las vistas `v_*` y las consultas de `03_datos/modelo-fisico-sqlite/06_consultas_reportes_basicos.sql`, con la misma conexión. La prueba usa un repositorio de prueba sobre una tabla con disparadores de bitácora y comprueba que las fechas, los identificadores y los montos que escribe pasan las restricciones `CHECK` del esquema y vuelven a leerse sin cambios.
- **CA-11.** Composición del servicio: `Program.cs` (de U-00) llama a `ServidorGrpc` y a `RegistroServicios`; es lo único que U-01 le agrega. `RegistroServicios` registra lo común, que está en `ModuloComun.cs`: la fábrica de SCRUM-80 (`Microsoft.Data.Sqlite.Core 10.0.15` + `SQLite3MC.PCLRaw.bundle 2.7.1`, `>= 2.7.1`, MIT, esquema compatible SQLCipher v4) con sus opciones (ruta y clave custodiada según `ADR-031` con `System.Security.Cryptography.ProtectedData` DPAPI `CurrentUser` bajo cuenta de servicio con `LoadUserProfile = true` y recuperación partida en dos custodios; sin exponer opción de prueba sin cifrado en el host), la `UnidadDeTrabajo` (`Pooling=False` y `BEGIN IMMEDIATE`) por llamada con la clave cruda de `256` bits de `ADR-039`, los manejadores de tipo de Dapper, `ConsultaSql`, `ParametrosVigentes`, `TimeProvider.System` como única fuente de tiempo (`ADR-036`), la sesión y un traductor de errores de respaldo que SCRUM-81 reemplaza. Además descubre por reflexión cada `IModuloServicio` de `SICAFIN.Servicio` (`Modulos/<D#>/Modulo<Nombre>.cs`), y de los ensamblados adicionales que se le pasen, y le pide registrar sus servicios y mapear su servicio gRPC. Así, cada unidad agrega su caso de uso en su módulo sin tocar `Program.cs` ni `RegistroServicios.cs`. La prueba arranca el host real en `127.0.0.1`, en un puerto libre y con un certificado de prueba que genera la propia prueba (`CertificateRequest` de .NET; ningún certificado en el repositorio), con un módulo de prueba de su ensamblado; lo llama con `Grpc.Net.Client`, que el proyecto de pruebas recibe por su referencia a `SICAFIN.Escritorio`, y comprueba que el módulo se descubre y responde. No usa `Microsoft.AspNetCore.TestHost` ni otro paquete fuera de la sección 2 de la especificación general.
- **CA-12.** Composición del escritorio (MVVM con `CommunityToolkit.Mvvm`, `ADR-037`): `App.axaml.cs` (de U-00) crea la ventana principal desde `Composicion` en lugar de crear directamente `MainWindowViewModel`; es el único cambio sobre lo de U-00. `Composicion` arma a mano `CanalServicio`, `CatalogoPantallas` y `MainWindowViewModel`; no hay contenedor de dependencias en el escritorio. Los ViewModels heredan de `ObservableObject` y declaran sus propiedades observables y comandos con `[ObservableProperty]` (propiedades parciales) y `[RelayCommand]`. `CatalogoPantallas` descubre por reflexión los ViewModels que implementan `IPantalla` (título, módulo y permisos) y los crea con el `CanalServicio`. `MainWindow` y `MainWindowViewModel` muestran el menú del catálogo y abren la pantalla elegida en la región de contenido. El inicio de sesión y el filtro del menú por roles los agrega SCRUM-31.
- **CA-13 (Reintento ante resultado incierto · `DISENO_DE_SISTEMA.md` §3 y §6).** `CanalServicio` reintenta un comando de escritura solo ante errores transitorios de transporte (`Unavailable`, `DeadlineExceeded`), con un máximo de 3 intentos, retroceso exponencial con *jitter* y el mismo `ComandoId`. Si tras el último intento el resultado sigue incierto, el escritorio muestra «verificación pendiente», consulta el resultado del comando original y no habilita una nueva captura hasta conocerlo. Un rechazo funcional `E-…` nunca se reintenta.
- **CA-14 (Métricas y registro · `ADR-037`).** El servicio publica con `System.Diagnostics.Metrics` un histograma de espera y de ejecución de `BEGIN IMMEDIATE`, el conteo de comandos repetidos atendidos por idempotencia y el conteo de rechazos por código `E-…`. El registro usa `[LoggerMessage]` con el proveedor del visor de eventos de Windows; una prueba comprueba que ningún mensaje contiene el token de sesión, la clave de la base ni la identificación de una persona.
- **CA-15 (Política de caché · `DISENO_DE_SISTEMA.md` §5).** Ningún componente guarda en memoria saldos, estado de caja y turnos, acumulados PLA/RESU, sesiones ni registros de idempotencia. Una prueba de arquitectura falla si una clase de `SICAFIN.Aplicacion` o de `SICAFIN.Infraestructura.Datos` usa `IMemoryCache` o un diccionario estático fuera de la lista permitida (parámetros, plan de cuentas, feriados y división territorial), y en ese caso exige invalidar la entrada en la misma unidad de trabajo que versiona el catálogo.

## Infraestructura común: quién la crea y quién la extiende

| Pieza | La crea | La extiende cada unidad funcional |
|---|---|---|
| Acceso a datos | U-01: `UnidadDeTrabajo`, `ManejadoresDeTipo` y `ConsultaSql` sobre la fábrica de SCRUM-80 | Con el puerto de su raíz de agregado en `src/SICAFIN.Aplicacion/Puertos/` y su repositorio en `src/SICAFIN.Infraestructura.Datos/Repositorios/<Paquete>/<Clase>Repositorio.cs` (`ADR-035`); no se abren conexiones propias |
| Host gRPC | U-01: `ServidorGrpc`, `RegistroServicios`, `IModuloServicio` (rol arquitecto) | En `src/SICAFIN.Servicio/Modulos/<D#>/<Nombre>Grpc.cs` (los métodos de su caso de uso) y `Modulo<Nombre>.cs` (su registro), con el rol backend |
| Piezas comunes del servicio | U-01: `ModuloComun.cs` | SCRUM-81, 83 a 87, 147 y 153 registran allí su pieza |
| Arranque | U-00: `Program.cs` (los dos), `App.axaml(.cs)`, `MainWindow`; U-01 los conecta | Nadie más los toca, salvo SCRUM-31: inicio de sesión y menú por roles en `MainWindow` |
| Escritorio | U-01: `Composicion`, `CanalServicio`, `IPantalla`, `CatalogoPantallas` | Cada pantalla implementa `IPantalla` en su ViewModel |
| Paquetes | U-00: todos los de la sección 2 salvo los que incorporan SCRUM-31 y SCRUM-147 | SCRUM-31 (Konscious) y SCRUM-147 (QuestPDF y ClosedXML), con `Directory.Packages.props`, el `.csproj` y los `packages.lock.json` que heredan |

## Trabajo por rol

1. **Software Architect.** `comun.proto`, el host (`ServidorGrpc`, `RegistroServicios`, `IModuloServicio`) y sus llamadas en `Program.cs` (CA-7 y CA-11), y la llamada a `Composicion` en `App.axaml.cs` (CA-12). Se integra primero.
2. **Backend Developer.** Puertos, `Resultado`, `Dinero`, `Tasa`, `UnidadDeTrabajo`, `ParametrosVigentes`, la persistencia (`ManejadoresDeTipo`, `ConsultaSql`), `ValidadorSesion`, `SesionActual` y `ModuloComun` (código de CA-1 a CA-6, CA-8, CA-10 y la parte de registro de CA-11), con las pruebas de dominio sin base de CA-1 a CA-3.
3. **Frontend Developer.** `CanalServicio`, `Composicion`, `IPantalla`, `CatalogoPantallas` y el menú en `MainWindow` (código de CA-9 y CA-12), sin lógica de negocio.
4. **QA Engineer.** Pruebas de `tests/SICAFIN.Pruebas/Nucleo/` contra una copia temporal de `caja-inicial.db` (CA-4 a CA-12).

## Prueba de cada criterio

Cada criterio tiene un rol responsable y su archivo de prueba. Cada rol implementa y verifica los criterios asignados en su archivo de prueba; en integración deben pasar todos los criterios de la unidad.

| Criterio | Rol | Archivo de prueba |
|---|---|---|
| CA-1 | Backend Developer | `tests/SICAFIN.Pruebas/Dominio/Comun/ResultadoPruebas.cs` |
| CA-2 | Backend Developer | `tests/SICAFIN.Pruebas/Dominio/Comun/DineroPruebas.cs` |
| CA-3 | Backend Developer | `tests/SICAFIN.Pruebas/Dominio/Comun/PuertosPruebas.cs` |
| CA-4 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/UnidadDeTrabajoPruebas.cs` |
| CA-5 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/UnidadDeTrabajoPruebas.cs` |
| CA-6 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/SesionPruebas.cs` |
| CA-7 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/ServidorGrpcPruebas.cs` |
| CA-8 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/ParametrosVigentesPruebas.cs` |
| CA-9 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/ComposicionPruebas.cs` |
| CA-10 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/PersistenciaPruebas.cs` |
| CA-11 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/ServidorGrpcPruebas.cs` |
| CA-12 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/ComposicionPruebas.cs`; `tests/SICAFIN.Pruebas/Nucleo/NavegacionPruebas.cs` |
| CA-13 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/CanalServicioPruebas.cs` |
| CA-14 | QA Engineer | `tests/SICAFIN.Pruebas/Nucleo/ObservabilidadPruebas.cs` |
| CA-15 | QA Engineer | `tests/SICAFIN.Pruebas/Arquitectura/CachePruebas.cs` |

## Restricciones técnicas y normativas

- **S-02 · DECIDIDO:** gRPC sobre TLS en el puerto 5443 (`ADR-032`). Puerto y certificado en configuración; autenticación de sesión por token opaco `sicafin-sesion` y TLS con CA interna privada.
- **S-07 · DECIDIDO:** cifrado con **SQLite3 Multiple Ciphers** (`SQLite3MC.PCLRaw.bundle >= 2.7.1`, compatible SQLCipher v4; `ADR-031`), detrás de la fábrica de SCRUM-80, con custodia DPAPI bajo cuenta dedicada del servicio, clave de recuperación partida en dos custodios, respaldo cifrado mediante `SqliteConnection.BackupDatabase` y rotación `PRAGMA rekey` en modo WAL.
- **D-01 · DECIDIDO:** solo `SICAFIN.Servicio` abre la base.

## Depende de o invoca

U-00, SCRUM-80
