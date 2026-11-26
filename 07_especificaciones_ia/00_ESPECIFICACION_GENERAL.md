# Especificación general · SICAFIN V1

Estado: **APPROVED**, aprobado por Pablo Criollo (Product Owner) el **19/11/2026**. Rige para las **100 unidades APPROVED** de la V1 (`100` elementos registrados en Jira, incluidas `SCRUM-154`/`U-00` y `SCRUM-155`/`U-01`) y ordena la ejecución en **15 sprints** (`DEC-16`, `DEC-80` a `DEC-83`, [ADR.md](../00_gobernanza/ADR.md)).

Esta especificación es normativa para todas las fichas de `unidades/` y para todos los roles del equipo y agentes de IA. Las reglas de una unidad concreta pueden ser más restrictivas, nunca más laxas. Ante cualquier contradicción entre una unidad y este documento, la implementación se detiene y se escala al Software Architect / Product Owner.

## Decisiones arquitectónicas consolidadas

Las siguientes decisiones registradas en [ADR.md](../00_gobernanza/ADR.md) y [DECISIONES.md](../00_gobernanza/DECISIONES.md) rigen de forma transversal para todo el sistema y eximen a las fichas individuales de repetirlas:

| Código | Decisión consolidada | Alcance técnico obligatorio |
|---|---|---|
| `ADR-001` | Base SQLite única en equipo principal (`D-01`) | `caja.db` vive en el equipo principal dedicado y solo la abre `SICAFIN.Servicio`. Se prohíbe el acceso por carpeta compartida SMB |
| `ADR-002` | Operación desconectada e independencia de formatos (`D-02`, `S-05`) | Sin integración en línea con SEPS, UAFE ni SRI; el sistema genera archivos y la entrega es manual. El backend queda desacoplado para futuras interfaces |
| `S-01` | Interfaz de escritorio en Windows | Avalonia UI con FluentAvalonia (`DEC-78`). Ningún proyecto fuera de `SICAFIN.Escritorio` depende de Avalonia |
| `ADR-031` | Cifrado SQLite3 Multiple Ciphers y custodia DPAPI (`S-07`) | SQLite cifrada mediante `Microsoft.Data.Sqlite.Core` (`10.0.15`) + `SQLite3MC.PCLRaw.bundle` (`2.7.1`, `>= 2.7.1`, MIT) en esquema compatible SQLCipher v4 (`cipher=sqlcipher`, `legacy=4`). Cero secretos en código; clave por `SqliteConnectionStringBuilder.Password` protegida vía **DPAPI (`CurrentUser`)** bajo cuenta dedicada, recuperación partida en **2 custodios**, respaldo cifrado con `SqliteConnection.BackupDatabase` y rotación con `PRAGMA rekey` en modo WAL |
| `ADR-032` | Transporte gRPC sobre TLS y sesión opaca (`S-02`) | Comunicación HTTP/2 sobre TLS en puerto `5443` detrás de `SICAFIN.Contratos` con **CA interna privada (pinning de certificado)**. Token opaco `sicafin-sesion` con expiración deslizante de **30 min configurable** y revocación inmediata en cierre o baja |
| `ADR-033` | Librerías especializadas autorizadas y criterio de licencias (`DEC-88`) | Inventario obligatorio en `00_gobernanza/LICENCIAS_TERCEROS.md`. `Konscious.Security.Cryptography.Argon2` (`Infraestructura.Datos`), `QuestPDF` (Community v3.0 con disparadores de revisión) y `ClosedXML` (`Infraestructura.Reportes` en servidor, sin referencia directa a `SixLabors.*`, fuentes embebidas `OFL-1.1`) |
| `ADR-034` | Clean Architecture y ubicación de las reglas | Dominio sin dependencias en el centro; puertos de aplicación en `SICAFIN.Aplicacion/Puertos/`, implementados por la infraestructura. **La base garantiza integridad y el dominio decide:** los disparadores de clase I y II permanecen en la base; las decisiones de negocio (clase III) residen en el dominio. Todo `RAISE` comienza con su código `E-…` |
| `ADR-035` | Acceso a datos con SQL directo y Dapper | `Microsoft.Data.Sqlite.Core` + `Dapper`; un repositorio por raíz de agregado con su SQL; sin EF Core ni mapeos; prueba que prepara cada SQL contra `caja-inicial.db` |
| `ADR-036` | Fecha operativa de la caja | Fecha de negocio persistida que avanza con el cierre diario; tiempo solo desde `TimeProvider`; vistas y consultas de corte sin `'now'` |
| `ADR-037` | Capacidades integradas de .NET 10 / C# 14 y librerías que reducen código | Integradas antes que paquetes; `CommunityToolkit.Mvvm`, `Riok.Mapperly` y `Dapper`; `FsCheck` y `Stryker.NET` en pruebas con alcance limitado; sin MediatR, AutoMapper ni librería de validación |
| `ADR-038` | Mantenibilidad con un equipo de dos personas | Esquema generado desde el diccionario con control en CI; conjunto mantenido de diagramas; fichas archivadas al cerrar la unidad; cifras en una sola fuente; configuración de agentes única |

## Principio de diseño: el sistema facilita, la persona decide

SICAFIN no sustituye responsabilidades legales ni criterio profesional dentro de la caja. Registra, organiza, valida, controla, documenta, traza y reporta; las aprobaciones, resoluciones, calificaciones y excepciones corresponden siempre a las personas autorizadas:

**Usuario → Acción → Registro → Evidencia → Reporte**

- **Usuario:** operador autenticado con sesión vigente; toda escritura exige sesión activa en `ctx_sesion()`.
- **Acción:** acto operativo o resolutivo ejecutado por una persona identificada.
- **Registro:** persistencia atómica sujeta a los parámetros normativos y disparadores de la base.
- **Evidencia:** bitácora encadenada SHA-256, comprobantes y respaldos con huella.
- **Reporte:** consulta o exportación formal elaborada en servidor a partir de registros auditados.

## 1. Objetivo y alcance

Construir la V1 de SICAFIN para cajas de ahorro y cajas comunales del Ecuador (`reg_institucion.tipo_entidad`). El alcance aprobado comprende **100 elementos en Jira** (`84` historias y `16` tareas, **402 puntos**, incluidas `SCRUM-154`/`U-00` de `8` puntos y `SCRUM-155`/`U-01` de `13` puntos), planificadas en **15 sprints de dos semanas** (`14` de construcción + Sprint `15` piloto `SCRUM-88` + paralelo asistido hasta completar dos cierres mensuales; horizonte orientativo de ~38 semanas hasta producción). Incluye la verificación de la bitácora sellada (`DEC-16`); la auditoría interna completa pasa a la V2. Las **17 unidades de la V2 (52 puntos)** permanecen en estado `DRAFT` (`DEC-17`).

Una unidad está terminada cuando cumple conjuntamente:

1. Compilación limpia sin advertencias (`-warnaserror`) y formato verificado.
2. Pruebas automáticas xUnit de todos sus criterios de aceptación en verde.
3. Pruebas de arquitectura en verde y verificación de alcance estricto de archivos por rol.
4. Revisión independiente aprobada conforme al principio EGM.

## 2. Pila técnica y desacoplamiento de reportes

Las versiones exactas se centralizan en `Directory.Packages.props`. `U-00` fija las dependencias base y únicamente `SCRUM-31` y `SCRUM-147` incorporan los paquetes específicos autorizados en `ADR-033`. Antes de agregar un paquete se usa la capacidad integrada de .NET 10 / C# 14 que resuelve la necesidad (`ADR-037`).

| Pieza | Elección técnica | Responsabilidad y límites |
|---|---|---|
| Lenguaje y runtime | **C# 14 · .NET 10 LTS** | `AnalysisLevel=10.0` fijo, `Nullable` habilitado y `TreatWarningsAsErrors` |
| Motor y cifrado | `Microsoft.Data.Sqlite.Core` (`10.0.15`, nunca `Microsoft.Data.Sqlite`) + `SQLite3MC.PCLRaw.bundle` (`2.7.1`, `>= 2.7.1`, MIT) | Exclusivo en `SICAFIN.Infraestructura.Datos` detrás de `FabricaConexiones` (`SCRUM-80`, esquema compatible SQLCipher v4 `cipher=sqlcipher&legacy=4`; nunca más de un bundle SQLitePCLRaw) |
| Acceso a datos | `Dapper` (`2.1.100`, Apache-2.0) sobre `Microsoft.Data.Sqlite.Core` (`ADR-035`) | Un repositorio por raíz de agregado con su SQL en `SICAFIN.Infraestructura.Datos/Repositorios/`; `ConsultaSql` para vistas `v_*` y reportes básicos; sin EF Core |
| Mapeo entre capas | `Riok.Mapperly` (`4.3.1`, Apache-2.0, generador de código) | Mapeos `.proto` ↔ DTO de aplicación en `SICAFIN.Servicio` y dominio ↔ DTO en `SICAFIN.Aplicacion`; un miembro sin mapear es un aviso de compilación, que `TreatWarningsAsErrors` convierte en error |
| Host y tiempo | Host genérico de .NET con `Microsoft.Extensions.Hosting.WindowsServices` (`10.0.15`), `BackgroundService` y `TimeProvider` | `SICAFIN.Servicio` corre como servicio de Windows; `PlanificadorProcesos` es un `BackgroundService`; todo el código obtiene el tiempo de `TimeProvider` (`ADR-036`) |
| Transporte y tasa | `Grpc.AspNetCore`, `Grpc.Net.Client`, `Google.Protobuf`, `Grpc.Core.Api`, `Grpc.Tools` (y `Microsoft.AspNetCore.RateLimiting` integrado en el framework compartido `Microsoft.AspNetCore.App` de .NET 10) | Contratos `.proto` en `SICAFIN.Contratos` sobre TLS (puerto 5443), límites `>= 32 MB` / *streaming* y limitación de tasa en `SICAFIN.Servicio` |
| Interfaz de usuario | `Avalonia` (`>= 12.1.0`, fijada `12.2.0`), `Avalonia.Desktop`, `FluentAvaloniaUI` (`3.1.0`) | Exclusivo en `SICAFIN.Escritorio`; solo marco MIT gratuito (prohibidas herramientas de pago o comunitarias de Avalonia Accelerate) y MVVM con `CommunityToolkit.Mvvm` (`8.4.2`, MIT, `ADR-037`) |
| Pruebas | `xunit.v3`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `FsCheck` (`3.6.0`, BSD-3-Clause), `Microsoft.Extensions.TimeProvider.Testing` (`10.11.1`, MIT) y la herramienta `dotnet-stryker` (`5.1.0`, Apache-2.0) | En `tests/SICAFIN.Pruebas`; FsCheck solo para las invariantes de dinero y Stryker nocturno solo sobre los módulos de dinero del dominio (`ADR-037`) |
| Contraseñas y custodia | `Konscious.Security.Cryptography.Argon2`, `System.Security.Cryptography.ProtectedData` (`10.0.15`) | Argon2id (`$argon2id$`) en `SICAFIN.Infraestructura.Datos` y Windows DPAPI (`CurrentUser`, `LoadUserProfile=true`) en `SICAFIN.Servicio` (`ADR-031`, `ADR-033`) |
| Generación documental | `QuestPDF` (Community v3.0 *headless*) y `ClosedXML` (sin referencia directa a `SixLabors.*`) | Exclusivo en `SICAFIN.Infraestructura.Reportes` dentro de `SICAFIN.Servicio` con fuentes embebidas redistribuibles (`Inter`, `Noto Sans`, `OFL-1.1`; `ADR-033`, `LICENCIAS_TERCEROS.md`) |

### Desacoplamiento limpio entre cliente de escritorio y generación de documentos

**`SICAFIN.Escritorio` solo depende de `SICAFIN.Contratos`** (además de sus librerías gratuitas de UI y cliente gRPC, sin licencias comerciales de Avalonia Pro). Toda generación de archivos PDF (`QuestPDF`, `UseSystemFonts = false` con carpeta `fonts/`) y libros Excel (`ClosedXML`, `DefaultGraphicEngine.CreateOnlyWithFonts(...)`) reside exclusivamente en **`SICAFIN.Infraestructura.Reportes`**, ejecutada en modo *headless* dentro de **`SICAFIN.Servicio`**. El servidor entrega vía gRPC (con límites explícitos `>= 32 MB` o *streaming* para reportes mayores a 4 MB) los datos estructurados y binarios al cliente; `SICAFIN.Escritorio` muestra vista previa estructurada gratuita en pantalla y abre o imprime localmente en impresoras USB/LAN A4 mediante el sistema operativo, evitando arrastrar `SICAFIN.Dominio`, `SICAFIN.Infraestructura.Reportes`, `QuestPDF` o `ClosedXML` a las estaciones de ventanilla.

## 3. Comandos oficiales de verificación

```text
dotnet restore --locked-mode
dotnet build SICAFIN.sln -warnaserror
dotnet test tests/SICAFIN.Pruebas --filter "Categoria!=Carga"
SICAFIN_PRUEBA_CARGA=1 dotnet test tests/SICAFIN.Pruebas --filter "Categoria=Carga"
dotnet test tests/SICAFIN.Pruebas --filter "Historia=SCRUM-46"
dotnet test tests/SICAFIN.Pruebas --filter "Categoria=Arquitectura"
dotnet format SICAFIN.sln --verify-no-changes
```

La prueba de carga (`Categoria=Carga`, `SCRUM-26`) requiere `SICAFIN_PRUEBA_CARGA=1` y se ejecuta manualmente fuera de la suite continua (~35 minutos).

## 4. Estructura del proyecto

El [diseño objetivo del núcleo financiero](../01_diagramas/NUCLEO_FINANCIERO.md) fija el orden de escrituras, la doble firma, la fecha operativa, la evidencia tras rechazos y el cierre de apertura. Las fichas propietarias verifican esos contratos.

El código fuente convive en la raíz de la solución junto a las carpetas de diseño de solo lectura (`00_gobernanza`, `01_diagramas`, `02_planificacion`, `03_datos`, `07_especificaciones_ia`, `08_agentes`, `10_producto`, `Leyes`).

```text
SICAFIN.sln
Directory.Build.props                 -> Nullable, TreatWarningsAsErrors, LangVersion 14, AnalysisLevel 10.0, ImplicitUsings
Directory.Packages.props              -> Versiones centralizadas con CentralPackageTransitivePinningEnabled=true (paquetes de la sección 2 y transitivas fijadas)
src/
  SICAFIN.Contratos/D#/               -> Contratos .proto por módulo (D1 Ventanilla, D2 Supervisión, …)
  SICAFIN.Dominio/<Paquete>/          -> Agregados, entidades, objetos de valor y servicios de dominio (cero dependencias externas)
  SICAFIN.Dominio/Comun/              -> Resultado<T>, Error, Dinero y Tasa (U-01)
  SICAFIN.Dominio/Estrategias/        -> IMetodoAmortizacion e IGeneradorEstructura con sus implementaciones (U-01)
  SICAFIN.Aplicacion/Puertos/         -> Puertos de aplicación (U-01) y un puerto por raíz de agregado (ADR-034)
  SICAFIN.Aplicacion/D#/              -> Servicios de aplicación por caso de uso; Comun/ para SD-C1 a SD-C5
  SICAFIN.Infraestructura.Datos/      -> FabricaConexiones (SCRUM-80), Persistencia/ (UnidadDeTrabajo, ManejadoresDeTipo, ConsultaSql), Repositorios/<Paquete>/ y traductor de errores
  SICAFIN.Infraestructura.Reportes/   -> Generación de PDF (QuestPDF) y Excel (ClosedXML) ejecutada en servidor
  SICAFIN.Infraestructura.Operacion/  -> Respaldo cifrado SQLite3MC, restauración, carga de apertura y plan de cuentas
  SICAFIN.Servicio/                   -> Program.cs (U-00), Host/ (Software Architect); Sesion/ y Modulos/ (Backend Developer)
  SICAFIN.Escritorio/                 -> Program.cs, App.axaml(.cs), Composicion, Servicios/CanalServicio, Navegacion/, Pantallas/
tests/SICAFIN.Pruebas/
  Arquitectura/                       -> Reglas de dependencia entre proyectos (PQ-01), licencias y preparación de cada SQL contra el esquema (ADR-035)
  Humo/                               -> Pruebas de humo por proyecto y arranque de ejecutables (U-00)
  Nucleo/                             -> Pruebas del núcleo compartido sobre copia temporal de caja-inicial.db (U-01)
  Infraestructura/                    -> Pruebas de fábrica de conexiones, traductor de errores y respaldo/restauración (SCRUM-80, 81, 87)
  Documentacion/                      -> Verificación automatizada de ADRs en docs/adr/ (SCRUM-26, 27)
  Dominio/<Paquete>/                  -> Pruebas unitarias puras sin base de datos, ejemplos fijos de las fichas y propiedades FsCheck de las invariantes de dinero
  D#/                                 -> Pruebas de integración por caso de uso contra copia temporal de caja-inicial.db
  Carga/                              -> Pruebas de carga concurrente con SICAFIN_PRUEBA_CARGA=1 (SCRUM-26)
  Comun/                              -> BaseDePrueba.cs (copia temporal, pragmas, sha256() y ctx_sesion()) y pruebas SD-C1 a SD-C5
docs/adr/                             -> Decisiones de arquitectura registradas en código
.github/                              -> Flujos de integración continua y plantillas de revisión
```

Las pantallas (`.axaml`) enlazan datos y comandos hacia `Pantalla<Modulo>ViewModel.cs` sin lógica de negocio en code-behind (`.axaml.cs`). Los paquetes de dominio siguen el nombre del diagrama de clases en PascalCase sin tildes (ej. `CajaYTesoreria`).

## 5. Estándares de código, reglas SQLite y persistencia

```csharp
namespace SICAFIN.Aplicacion.D1;

/// CU-D1.1 Abrir turno · SD-D1.1 · SCRUM-45
public sealed class ServicioAbrirTurno(IUnidadDeTrabajo uow, ICajaRepositorio cajas, ISesion sesion)
{
    public async Task<Resultado<TurnoAbierto>> AbrirTurno(AbrirTurnoComando cmd, CancellationToken ct)
    {
        if (await uow.YaProcesado(cmd.ComandoId, ct) is { } previo) return previo.Como<TurnoAbierto>();

        await using var tx = await uow.Iniciar(ct); // BEGIN IMMEDIATE
        var caja = await cajas.Obtener(cmd.CajaId, ct);
        if (caja.TieneTurnoAbierto) return Error.Funcional("E-TES-TURNO-ABIERTO", "La caja ya tiene un turno abierto");

        TurnoCaja turno = caja.AbrirTurno(sesion.Usuario, Dinero.DeCentavos(cmd.SaldoInicialCentavos));
        await cajas.Guardar(caja, ct);
        return await tx.Confirmar(cmd.ComandoId, new TurnoAbierto(turno.Id), ct);
    }
}
```

### Reglas obligatorias de dominio, SQLite y persistencia

1. **Precisión financiera y redondeo:** los montos se almacenan como `long` en centavos y las tasas como `long` en millonésimas. Todo redondeo financiero intermedio desde `decimal` hacia centavos (`long`) aplica obligatoriamente **`MidpointRounding.AwayFromZero`**. Queda prohibido el uso de `float`, `double` o persistir `decimal` sin conversión entera en SQLite.
2. **Conexiones, cifrado SQLite3 Multiple Ciphers y sesión SQLite:** toda conexión proviene de `FabricaConexiones` (`SCRUM-80`, con `Microsoft.Data.Sqlite.Core 10.0.15` + `SQLite3MC.PCLRaw.bundle 2.7.1`, `>= 2.7.1`, esquema compatible SQLCipher v4 `cipher=sqlcipher&legacy=4`, clave entregada mediante `SqliteConnectionStringBuilder.Password` y custodiada con `ProtectedData` DPAPI `CurrentUser` y `LoadUserProfile = true`) con clave cruda de `256` bits (`x'…'`) y **`Pooling=False`** (`ADR-039`), y limpieza determinista con `AsyncLocal` para `ctx_sesion()`. El modo sin cifrado queda estrictamente aislado en una opción `internal` de prueba (`InternalsVisibleTo("SICAFIN.Pruebas")`). Al crear una base cifrada nueva, `PRAGMA auto_vacuum = INCREMENTAL; VACUUM;` se ejecuta **después** de inicializar el esquema (`ADR-031`). Ante `user_version < esperada`, la fábrica expone estado restringido de arranque para ejecutar `CU-D16.1`/`CU-D16.2` sin dependencia circular hacia `SCRUM-140`; las migraciones DDL ejecutan `PRAGMA foreign_keys = OFF` **fuera** de la transacción DDL y verifican `foreign_key_check` y `v_aud_cadena_rota` al finalizar.
3. **Transacciones `BEGIN IMMEDIATE` y registro secuencial tras rechazo:** `UnidadDeTrabajo` abre toda transacción de escritura sobre la conexión física mediante `SqliteConnection.BeginTransaction(deferred: false)` (`BEGIN IMMEDIATE`) y entrega la conexión y la transacción a los repositorios (`ADR-035`), quedando prohibida toda transacción `DEFERRED`. Con escritor único en SQLite no se abre una segunda conexión de escritura concurrente ni una transacción anidada o autónoma (lo que causaría `SQLITE_BUSY`): cuando un rechazo requiere persistir una alerta PLA (`SCRUM-84`) o un intento fallido de inicio de sesión (`SCRUM-31`), se aplica **registro secuencial** —primero `ROLLBACK` de la operación rechazada para liberar el bloqueo y, después, una transacción nueva `BEGIN IMMEDIATE … COMMIT` que escribe el evento.
4. **SQL de los repositorios (`ADR-035`):** cada repositorio de raíz de agregado contiene su SQL de inserción, actualización y lectura en constantes propias y usa los manejadores de tipo de `ManejadoresDeTipo` (`Guid` en minúsculas, `DateOnly` como `yyyy-MM-dd`, marcas de tiempo como `yyyy-MM-ddTHH:mm:ss.fffZ` en UTC, montos y tasas como `long`). Los parámetros usan el prefijo `@`. Una prueba `Categoria=Arquitectura` prepara cada constante SQL contra una copia de `caja-inicial.db`.
5. **Respaldos cifrados y rotación de clave seguros (`ADR-031`):** todo respaldo se genera mediante la API oficial de respaldo en línea **`SqliteConnection.BackupDatabase`** hacia una conexión de destino cifrada (`cipher=sqlcipher&legacy=4`, sin archivos intermedios en texto plano; se descarta `VACUUM INTO` por incompatibilidad verificada con `auto_vacuum=INCREMENTAL` en SQLite3MC), seguido de **verificación obligatoria de cabecera no-plaintext** (los primeros 16 bytes no pueden coincidir con `"SQLite format 3"`). Toda rotación con `PRAGMA cipher='sqlcipher'; PRAGMA legacy=4; PRAGMA rekey='…';` (piso mínimo obligatorio `SQLite3MC >= 2.7.1`) se ejecuta con respaldo cifrado verificado previo, verificación de apertura con clave nueva, rechazo de clave anterior y registro en bitácora.
6. **La base garantiza integridad y el dominio decide (`ADR-034`):** toda decisión de negocio (umbrales, porcentajes y plazos de `reg_parametro_normativo`, tasas máximas, base de días, días hábiles y transiciones sujetas a política) reside en el dominio y devuelve `Error.Funcional` con código estable. Los disparadores de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado; la regla de clase II se expresa también en el dominio. Todo `RAISE` comienza con su código `E-…` y `ITraductorErrores` (`SCRUM-81`) lo traduce por código.
7. **Parámetros normativos y fechas:** todo umbral, porcentaje o plazo se consulta mediante `IParametrosVigentes` (`reg_parametro_normativo`) a la fecha operativa de la caja (`ADR-036`) y se entrega al dominio como dato. `FECHA` usa `DateOnly` (`AAAA-MM-DD`) y `FECHAHORA` usa UTC (`Z`). El código obtiene el tiempo exclusivamente de `TimeProvider`; ninguna vista ni consulta de corte usa `'now'`.
8. **Idempotencia, sesión y transporte seguro (`U-01`, `ADR-032`):** `IUnidadDeTrabajo.YaProcesado(cmd.ComandoId)` evita duplicación ante reintentos **exclusivamente en comandos de escritura** (las consultas de solo lectura no registran ni consultan `YaProcesado`); el autor de toda operación proviene de `ISesion` (`sicafin-sesion`, `ADR-032`), jamás del cuerpo del comando. El certificado TLS incluye **SAN DNS + IP de la LAN** con *pinning* SPKI de la CA en cliente, límites gRPC explícitos (`>= 32 MB`) o *streaming* para reportes y *rate limiting* en servidor.
9. **Idioma y nomenclatura técnica (`DEC-05`, `DEC-06`):** todo identificador de código C#, archivo fuente, contrato `.proto`, tabla y columna SQLite emplea nombres claros en español siguiendo el Lenguaje Ubicuo (`socio`, `organo de control`, `devengamiento`) sin tildes ni letra `ñ` (por ejemplo: `Anio`, `Contrasenia`, `Senal`, `Calificacion`). Los textos visibles de interfaz, mensajes de error, comprobantes y documentación técnica emplean español ecuatoriano completo con tildes y `ñ`.

### Política de persistencia de tablas de detalle e hijas

Una tabla hija o de detalle (por ejemplo: `aho_movimiento_ahorro`, `cre_pago_credito`, `gob_resolucion_organo` o `per_persona_contacto`) se escribe y se lee desde el repositorio de su raíz de agregado (`ADR-035`). Cuando la ficha de una unidad lista un archivo `Repositorios/<Paquete>/<Clase>Repositorio.cs` para una tabla hija, ese archivo contiene las sentencias SQL de esa tabla y las usa el repositorio de la raíz; los registros de solo lectura se consultan con `ConsultaSql`.

## 6. Estrategia de pruebas

| Nivel | Ubicación | Cobertura | Base de datos |
|---|---|---|---|
| Dominio | `tests/SICAFIN.Pruebas/Dominio/` | Agregados, invariantes, reglas de negocio (`ADR-034`), redondeo `AwayFromZero`, máquinas de estados, ejemplos fijos de las fichas y propiedades FsCheck de las invariantes de dinero | Ninguna |
| Aplicación | `tests/SICAFIN.Pruebas/D#/` | Criterios `CA-n`, flujos alternos, idempotencia, rechazos de los disparadores que permanecen y vistas de cuadre (`v_aud_cadena_rota`, `v_tes_no_contabilizadas`, `v_aho_conciliacion_saldos`) | Copia temporal de `caja-inicial.db` |
| Arquitectura | `tests/SICAFIN.Pruebas/Arquitectura/` | Reglas de dependencia de Clean Architecture (`ADR-034`), licencias y preparación de cada SQL contra el esquema (`ADR-035`) | Copia temporal de `caja-inicial.db` solo para el SQL |
| Mutación | `dotnet stryker` sobre `SICAFIN.Dominio` | Ejecución nocturna sobre los módulos que calculan dinero; mide si las pruebas detectan errores introducidos | Ninguna |
| Carga | `tests/SICAFIN.Pruebas/Carga/` | 5 escritores simultáneos por 30 min (`SCRUM-26`), `p95 < 500 ms` | Copia temporal de `caja-inicial.db` |

Las pruebas de aplicación las redacta `QA Engineer` a partir de la especificación y los criterios `CA-n`, verificando explícitamente el código funcional esperado ante cada rechazo (`[Trait("Historia", "SCRUM-nn")]` y `[Trait("Criterio", "SCRUM-nn/CA-n")]`).

## 7. Límites operativos

**Siempre**

- Leer la ficha de la unidad, los diagramas de secuencia/clases citados y las reglas delegadas a la base antes de codificar.
- Redactar las pruebas de aceptación antes o en paralelo desde los criterios y verificar la falla esperada ante rechazos.
- Tocar exclusivamente los archivos permitidos para la unidad y su rol.
- Envolver toda escritura en `BEGIN IMMEDIATE … COMMIT` y verificar la cadena `v_aud_cadena_rota`.

**Preguntar antes**

- Modificar un archivo fuera de la lista permitida por la unidad.
- Incorporar un paquete NuGet no aprobado en la sección 2.
- Alterar la firma de una operación modelada en el diagrama de clases o resolver discrepancias entre secuencia y ficha.

**Nunca**

- Modificar las carpetas de diseño (`00_gobernanza`, `01_diagramas`, `02_planificacion`, `03_datos`, `07_especificaciones_ia`, `08_agentes`, `10_producto` y `Leyes`), el backlog oficial ni Jira desde unidades de código. Las excepciones controladas sobre `03_datos/modelo-fisico-sqlite/` siguen el orden `SCRUM-82` → `U-02` → unidades consumidoras. Cada PR exige pruebas antes y después, revisión independiente, aprobación del propietario y el control `proteccion-datos`. Usar `excepcion-scrum-82` o `excepcion-u-02` para sus PR respectivos. Para retirar después un disparador de clase III, la ficha propietaria debe declarar el cambio de esquema y aplicar los mismos controles con trazabilidad de su unidad.
- Implementar funcionalidad perteneciente a V2 o excluida normativamente (fondo solidario `DEC-70`, Anexo CRS `DEC-78`, cargos de crédito `DEC-49`).
- Conectar con servicios externos de SEPS, UAFE o SRI, ni habilitar respaldo en la nube en V1.
- Abrir `caja.db` desde un proceso distinto de `SICAFIN.Servicio` o sobre carpetas compartidas en red.
- Almacenar secretos, certificados privados o claves de SQLCipher en código o repositorio.
- Omitir pruebas fallidas, desactivar disparadores o delegar aprobaciones humanas al sistema.

## 8. Criterios de éxito de la V1

- Las **100 unidades V1** (`100` elementos Jira, incluidas `SCRUM-154`/`U-00` y `SCRUM-155`/`U-01`) implementadas y verificadas, junto con el arranque piloto `SCRUM-88` y paralelo asistido de dos cierres mensuales con saldos cuadrados frente a SAC2020.
- Suite completa `dotnet test` (excluida carga) y pruebas de arquitectura en verde, con `AnalysisLevel=10.0` y cero advertencias.
- Cero transacciones sin respaldo contable (`v_tes_no_contabilizadas` vacía) y cadena de auditoría íntegra (`v_aud_cadena_rota` vacía).
- Cierre diario de 5.000 socios completado en 5 minutos o menos (`SCRUM-86`).
- Con 5 sesiones simultáneas en ventanilla, espera de bloqueo `p95` inferior a 500 ms (`SCRUM-26`).

## 9. Gobernanza de aprobación y unidades técnicas

Las unidades `U-00` (`SCRUM-154`, `8` puntos) y `U-01` (`SCRUM-155`, `13` puntos) forman parte del alcance aprobado de la V1 en Jira (`DEC-80`, `DEC-81`, `DEC-82`) y se contabilizan dentro de la capacidad del Sprint 1. Las **17 unidades de V2 (52 puntos)** permanecen en `DRAFT` (`DEC-17`).

## 10. Roles, propiedad de archivos y flujo multi-agente agnóstico

El equipo humano responsable está conformado por **Pablo Criollo** y **Denis Ruiz**. Cada rol puede ser asistido mediante herramientas agnósticas de IA (**Claude Code**, **Antigravity** y **GitHub Copilot**) conforme a las definiciones operativas de `08_agentes/`.

| Rol | Responsable humano | Responsabilidad en la unidad | Alcance de archivos |
|---|---|---|---|
| Product Owner | Pablo Criollo | Aprobación previa y aceptación final; no escribe código | Ninguno en `src/` ni `tests/` |
| Software Architect | Pablo Criollo | Contratos `.proto`, estructura base, `Host/`, esquema y ADRs | `SICAFIN.Contratos`, `Directory.*.props`, `SICAFIN.sln`, `Program.cs`, `App.axaml(.cs)`, `Host/`, `tests/SICAFIN.Pruebas/Arquitectura/`, `tests/SICAFIN.Pruebas/Comun/BaseDePrueba.cs`, `docs/adr/` |
| Backend Developer | Pablo Criollo | Dominio, aplicación, infraestructura, módulos/sesión gRPC y pruebas de dominio | `SICAFIN.Dominio`, `SICAFIN.Aplicacion`, `SICAFIN.Infraestructura.*`, `src/SICAFIN.Servicio/Modulos/`, `src/SICAFIN.Servicio/Sesion/`, pruebas de dominio |
| Frontend Developer | Denis Ruiz | Pantallas Avalonia y ViewModels contra el contrato gRPC | `SICAFIN.Escritorio` |
| QA Engineer | Denis Ruiz | Pruebas de aceptación por criterio, pruebas de carga y verificación independiente | `tests/SICAFIN.Pruebas/` (`D#/`, `Humo/`, `Nucleo/`, `Carga/`, `Infraestructura/`, `Documentacion/` y pruebas `Comun/`; excluidas `Dominio/` y `Arquitectura/`) |

### Reglas de colaboración y revisión independiente

- **Propiedad de archivos compartidos (`DEC-81`):** todo archivo compartido lo **crea** la primera unidad del plan (`01_PLAN.md`) que lo lista; las unidades posteriores únicamente lo **extienden** agregando sus miembros sin alterar lo ya implementado.
- **Orden dentro de cada unidad:** se integra primero el contrato (`SICAFIN.Contratos`); a continuación trabajan en paralelo `Backend Developer`, `Frontend Developer` y `QA Engineer` sobre ramas aisladas.
- **Flujo multi-agente agnóstico con principio EGM:** las instrucciones de rol en `08_agentes/` operan indistintamente sobre **Claude Code**, **Antigravity** o **GitHub Copilot**, preservando obligatoriamente la **revisión independiente EGM**: ningún agente ni desarrollador aprueba su propia implementación; la verificación de calidad y pruebas de aceptación corresponde a un revisor independiente y a `QA Engineer`.
- **Maquetas visuales no bloqueantes (`DEC-78`):** `Frontend Developer` implementa las vistas contra el contrato gRPC empleando los controles, tipografía y tema estándar de `FluentAvalonia`. Cualquier ajuste estético posterior se aplica sin bloquear las unidades ni alterar su comportamiento funcional.
