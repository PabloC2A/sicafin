# SICAFIN

Sistema financiero-contable para cajas de ahorro y cajas comunales del Ecuador: ahorro, crédito, ventanilla y bóveda, contabilidad, prevención de lavado, protección de datos y reportes a la SEPS, en una sola oficina con red local. Opera mediante un servicio de Windows (`SICAFIN.Servicio`, el único proceso que abre la base SQLite cifrada) y una aplicación de escritorio (`SICAFIN.Escritorio`) que se conecta por gRPC sobre TLS en el puerto `5443`.

El código anterior a la replanificación reside en la etiqueta git `legado` (`git worktree add ../sicafin-legado legado`). Cada unidad porta desde allí lo que le sirve.

## Estructura

| Ruta / Proyecto | Rol / Capa | Puede depender de |
|---|---|---|
| `SICAFIN.slnx` | Solución XML estándar de .NET 10 | — |
| `SICAFIN.slnx.DotSettings` | Configuración compartida de equipo para JetBrains Rider 2026.3 | — |
| `src/SICAFIN.Dominio` | Dominio | — |
| `src/SICAFIN.Aplicacion` | Aplicación (casos de uso y puertos) | Dominio |
| `src/SICAFIN.Contratos` | Contratos gRPC (`.proto`) | — |
| `src/SICAFIN.Infraestructura.Datos` | Persistencia (SQLite3 Multiple Ciphers + Dapper) | Aplicación, Dominio |
| `src/SICAFIN.Infraestructura.Reportes` | PDF y Excel (`QuestPDF` y `ClosedXML`) | Aplicación, Dominio |
| `src/SICAFIN.Infraestructura.Operacion` | Procesos programados y respaldo | Aplicación, Dominio, Datos |
| `src/SICAFIN.Servicio` | Host y raíz de composición | Contratos, Aplicación, las tres infraestructuras |
| `src/SICAFIN.Escritorio` | Interfaz Avalonia | Contratos |
| `tests/SICAFIN.Pruebas` | Pruebas (`xunit.v3` + `Microsoft.Testing.Platform`) | todos menos Contratos |
| `database/` | Diccionario de datos, modelo físico SQLite (`database/sqlite/`) y `caja-inicial.db` | — |
| `build/` | Targets de MSBuild (`AvisosTerceros.targets`) y textos SPDX de licencias | — |
| `docs/` | ADRs (`docs/adr/`), guías (`docs/agentes/`, `docs/operacion/`) e inventario `docs/LICENCIAS_TERCEROS.md` | — |
| `sqlite/` | Artefactos de despliegue generados desde `database/sqlite/` (`U-02`) | — |

Las fronteras siguen Clean Architecture (`ADR-034`) y las vigila `tests/SICAFIN.Pruebas/Arquitectura/DependenciasPruebas.cs`.

## Compilar y probar

Requiere el SDK de `.NET 10` (`C# 14`) fijado en `global.json`.

```powershell
dotnet restore SICAFIN.slnx --locked-mode
dotnet format SICAFIN.slnx --verify-no-changes
dotnet build SICAFIN.slnx -warnaserror
dotnet test --project tests/SICAFIN.Pruebas -- --filter-not-trait "Categoria=Carga"
```

`dotnet test` usa `Microsoft.Testing.Platform` (activado en `global.json` y `xunit.v3` 4.x). Para no enviar telemetría, define `DOTNET_CLI_TELEMETRY_OPTOUT=1`, `TESTINGPLATFORM_TELEMETRY_OPTOUT=1` y `AVALONIA_TELEMETRY_OPTOUT=1`.

### Separar pruebas por ámbito (UI headless vs backend)

```powershell
# Por historia o criterio
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=U-01"

# Solo pruebas de UI headless del núcleo (SesionAvalonia, Carcasa, Navegación, Controles)
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Categoria=Escritorio"

# Todas las pruebas que ejecutan SesionAvalonia (núcleo Categoria=Escritorio, *Escritorio* y pruebas mixtas de integración/navegación)
dotnet test --project tests/SICAFIN.Pruebas -- --filter-class "*Escritorio*" --filter-class "*CarcasaPrincipalPruebas" --filter-class "*ControlesBasePruebas" --filter-class "*SistemaVisualPruebas" --filter-class "*NavegacionPruebas" --filter-class "*ComposicionPruebas" --filter-class "*ServicioAdministrarUsuariosYRolesPruebas" --filter-class "*ServicioConfigurarInstitucionYOficinasPruebas" --filter-class "*ServicioIniciarSesionPruebas" --filter-class "*ServicioRegistrarPersonaPruebas" --filter-class "*ServicioMantenerPlanDeCuentasYMatrizContablePruebas"

# Solo pruebas de arquitectura y licencias (DEC-88 / Clean Architecture)
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Categoria=Arquitectura"

# Backend, dominio e integración pura sin pruebas de UI headless (SesionAvalonia) ni carga sostenida
dotnet test --project tests/SICAFIN.Pruebas -- --filter-not-trait "Categoria=Escritorio" --filter-not-trait "Categoria=Carga" --filter-not-class "*Escritorio*" --filter-not-class "*NavegacionPruebas" --filter-not-class "*ComposicionPruebas" --filter-not-class "*ServicioAdministrarUsuariosYRolesPruebas" --filter-not-class "*ServicioConfigurarInstitucionYOficinasPruebas" --filter-not-class "*ServicioIniciarSesionPruebas" --filter-not-class "*ServicioRegistrarPersonaPruebas" --filter-not-class "*ServicioMantenerPlanDeCuentasYMatrizContablePruebas"
```

Además de las clases con `[Trait("Categoria", "Escritorio")]` y las clases `*Escritorio*` (`NormativaEscritorioPruebas`, `CatalogosExternosEscritorioPruebas`, `ConsentimientoEscritorioPruebas`, `EscritorioHumoPruebas`), las siguientes siete clases usan `SesionAvalonia` fuera de `Categoria=Escritorio`: `ComposicionPruebas`, `NavegacionPruebas`, `ServicioAdministrarUsuariosYRolesPruebas`, `ServicioConfigurarInstitucionYOficinasPruebas`, `ServicioIniciarSesionPruebas`, `ServicioRegistrarPersonaPruebas` y `ServicioMantenerPlanDeCuentasYMatrizContablePruebas` (las cinco `Servicio*Pruebas` combinan pruebas de servicio y de pantalla). Para excluir toda ejecución UI headless, conviene mantener todas ellas en `--filter-not-class`.

Al agregar o actualizar un paquete, regenera los `packages.lock.json` (`dotnet restore --force-evaluate`) y regístralo en `docs/LICENCIAS_TERCEROS.md`; si no, fallan las pruebas de arquitectura.

### Transporte gRPC/TLS y configuración del servicio (`U-01`)

`U-01` implementa el host gRPC/HTTP2 sobre TLS en el puerto `5443` (`ServidorGrpc`), el canal cliente con *pinning* SPKI (`CanalServicio`) y el interceptor de sesión opaca `sicafin-sesion` (`ValidadorSesion`). `SICAFIN.Servicio` abre exclusivamente los puntos de conexión declarados en `Kestrel:Endpoints` dentro de `appsettings.json` o `appsettings.Development.json` (ubicados junto al ejecutable, `AppContext.BaseDirectory`), exige `https://` y `Servidor:Certificado` (`HuellaAlmacen` o `Ruta` con contraseña protegida por DPAPI) cuando `Datos:RutaBase` está configurado, y rechaza `--urls`, `ASPNETCORE_URLS`, `Kestrel:Certificates` y `Kestrel:Endpoints:*:Certificate`.

## Ejecución local en desarrollo

Nunca versiones contraseñas, certificados (`.pfx`, `.pem`, `.key`) ni copias de `caja.db` dentro del repositorio. Coloca los archivos locales de desarrollo en `%LOCALAPPDATA%\SICAFIN\dev\` y los JSON de ejecución en la carpeta de salida `bin\Debug\net10.0\` (ignorada en `.gitignore`).

### 1. Generar CA interna de desarrollo, certificado TLS con SAN y `escritorio.json`

Ejecuta en **PowerShell 7 (`pwsh`)** (requiere APIs .NET de `ExportSubjectPublicKeyInfo` y `SHA256`):

```powershell
$dirDev = Join-Path $env:LOCALAPPDATA 'SICAFIN\dev'
New-Item -ItemType Directory -Force -Path $dirDev | Out-Null

# 1) CA interna privada y certificado de servidor con SAN DNS + IP LAN (ADR-032)
$ca = New-SelfSignedCertificate `
  -Subject 'CN=SICAFIN CA Interna Desarrollo' `
  -CertStoreLocation 'Cert:\CurrentUser\My' `
  -KeyUsage CertSign,CRLSign `
  -KeyExportPolicy Exportable `
  -NotAfter (Get-Date).AddYears(1) `
  -TextExtension @('2.5.29.19={critical}{text}CA=true&pathlength=0')

$srv = New-SelfSignedCertificate `
  -Subject 'CN=localhost' `
  -Signer $ca `
  -CertStoreLocation 'Cert:\CurrentUser\My' `
  -KeyUsage DigitalSignature,KeyEncipherment `
  -NotAfter (Get-Date).AddMonths(6) `
  -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.1', '2.5.29.17={text}DNS=localhost&IPAddress=127.0.0.1')

# 2) Exportar parte pública de la CA y calcular HuellaSpkiCaSha256 (64 hex minúsculos)
$rutaCaCer = Join-Path $dirDev 'ca-interna.cer'
Export-Certificate -Cert $ca -FilePath $rutaCaCer | Out-Null
$huellaSpki = [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($ca.PublicKey.ExportSubjectPublicKeyInfo())).ToLowerInvariant()

# 3) Generar escritorio.json junto al ejecutable de SICAFIN.Escritorio
$dirEscOut = 'src/SICAFIN.Escritorio/bin/Debug/net10.0'
New-Item -ItemType Directory -Force -Path $dirEscOut | Out-Null
@{
  DireccionServidor = 'https://localhost:5443'
  RutaCertificadoCaInterna = $rutaCaCer
  HuellaSpkiCaSha256 = $huellaSpki
} | ConvertTo-Json | Set-Content -Path (Join-Path $dirEscOut 'escritorio.json') -Encoding utf8NoBOM

Write-Host "HuellaAlmacen servidor: $($srv.Thumbprint)"
Write-Host "HuellaSpkiCaSha256 CA: $huellaSpki"
```

### 2. Inicializar `caja.db` local cifrada desde `database/sqlite/`

`database/sqlite/caja-inicial.db` se entrega **sin cifrar** (`application_id = 1129463873`, `user_version = 4`) y nunca se modifica directamente. Para ejecutar la suite automatizada (`dotnet test`) no hace falta inicializar nada manualmente: `BaseDePrueba` copia `caja-inicial.db` a una carpeta temporal por cada prueba y la abre con `FabricaConexiones` en modo de prueba sin cifrado.

Para ejecutar `SICAFIN.Servicio` en local sí necesitas una base cifrada con **SQLite3MC** (`cipher=sqlcipher&legacy=4`): `VerificacionArranque` rechaza bases sin cifrar y `SqliteConnection.BackupDatabase` / `RespaldoBase.GenerarCopia` solo respaldan desde una base operativa ya cifrada hacia un destino cifrado (`ADR-039`, porque SQLCipher v4 reserva bytes por página). Tampoco sirve un binario genérico `sqlite3`, ya que carece de `SQLite3MC` y de las funciones escalares `sha256()` y `ctx_sesion()`.

Para crear `%LOCALAPPDATA%\SICAFIN\dev\caja.db` con una clave de desarrollo de 256 bits (por ejemplo, `"x'<64 caracteres hexadecimales>'"`), ejecuta un flujo C# sobre `SICAFIN.Infraestructura.Datos` (`FabricaConexiones` + `FuncionesSql`):

- **Opción A (cifrar una copia de `database/sqlite/caja-inicial.db`):** copia `database/sqlite/caja-inicial.db` a `%LOCALAPPDATA%\SICAFIN\dev\caja.db`, ábrela en C# con `SQLite3MC` sin clave (`Mode = SqliteOpenMode.ReadWrite`), ejecuta `PRAGMA journal_mode = DELETE; PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4; PRAGMA rekey = '<clave>';`, cierra y valida con `FabricaConexiones.VerificarArranque()`. Una vez operativa, puedes generar copias cifradas adicionales con `RespaldoBase.GenerarCopia`.
- **Opción B (reconstruir desde SQL sobre una base cifrada vacía, equivalente a `FabricaConexionesPruebas.CrearCopiaCifrada`):**

```csharp
using Microsoft.Data.Sqlite;
using SICAFIN.Infraestructura.Datos.Conexion;

var ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SICAFIN", "dev", "caja.db");
var clave = "<CLAVE_DESARROLLO_256_BITS>";
var sesionInstalacion = Guid.Parse("01920000-0000-7000-8000-000000000001");
Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);

var cadena = new SqliteConnectionStringBuilder
{
    DataSource = $"{new Uri(Path.GetFullPath(ruta)).AbsoluteUri}?cipher=sqlcipher&legacy=4",
    Mode = SqliteOpenMode.ReadWriteCreate,
    Password = clave,
    Pooling = false,
}.ToString();

using (var cn = new SqliteConnection(cadena))
{
    cn.Open();
    FuncionesSql.Registrar(cn, () => sesionInstalacion); // Registra sha256() y ctx_sesion()
    using var cmd = cn.CreateCommand();
    cmd.CommandText = "PRAGMA application_id = 1129463873; PRAGMA foreign_keys = ON; PRAGMA user_version = 4;";
    cmd.ExecuteNonQuery();

    using (var tx = cn.BeginTransaction(deferred: false))
    {
        cmd.Transaction = tx;
        cmd.CommandText = File.ReadAllText("database/sqlite/schema_completo.sql");
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    cmd.Transaction = null;
    cmd.CommandText = File.ReadAllText("database/sqlite/05_semilla.sql");
    cmd.ExecuteNonQuery();
    cmd.CommandText = "PRAGMA auto_vacuum = INCREMENTAL; VACUUM; PRAGMA journal_mode = WAL;";
    cmd.ExecuteNonQuery();
}

var fabrica = new FabricaConexiones(
    new OpcionesConexion { RutaBase = ruta, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna },
    () => null);
var arranque = fabrica.VerificarArranque(); // Debe devolver EstadoArranque.Operativo
```

> **Advertencia:** si se omiten `PRAGMA user_version = 4;` o `PRAGMA application_id = 1129463873;` (por ejemplo, si `user_version` queda menor a `4`), `VerificacionArranque` clasifica la base en `EstadoArranque.Restringido` y bloquea la operación normal del servicio. Verifica siempre que `arranque.Estado == EstadoArranque.Operativo`, que `PRAGMA integrity_check;` devuelve `ok` y que el archivo no inicia con `SQLite format 3`.

### 3. Configurar `appsettings.Development.json` y arrancar

Crea `src/SICAFIN.Servicio/bin/Debug/net10.0/appsettings.Development.json` (solo se lee con `ASPNETCORE_ENVIRONMENT=Development`; `Datos:Proteccion="Ninguna"` lanza error en cualquier otro entorno y `Servidor:Certificado:ProteccionContrasenia="Ninguna"` está prohibido siempre que `Datos:RutaBase` esté configurado):

```json
{
  "Kestrel": {
    "EndpointDefaults": {
      "Protocols": "Http2"
    },
    "Endpoints": {
      "GrpcTls": {
        "Url": "https://localhost:5443"
      }
    }
  },
  "Servidor": {
    "Certificado": {
      "HuellaAlmacen": "<HUELLA_THUMBPRINT_DEL_CERTIFICADO_SERVIDOR>",
      "UbicacionAlmacen": "CurrentUser"
    }
  },
  "Datos": {
    "RutaBase": "C:\\Users\\<Usuario>\\AppData\\Local\\SICAFIN\\dev\\caja.db",
    "ClaveBase": "<CLAVE_DESARROLLO_256_BITS>",
    "Proteccion": "Ninguna"
  }
}
```

> **Primer usuario humano para iniciar sesión:** `database/sqlite/05_semilla.sql` solo siembra el usuario técnico `sistema` (persona jurídica `tipo_persona = 'J'`), y el inicio de sesión interactivo (`ServicioIniciarSesion`) lo rechaza con `E-SEG-CUENTA-TECNICA`. Como `ServicioAdministrarUsuariosYRoles.CrearUsuario` exige una sesión humana autenticada con rol `ADMINISTRADOR_SISTEMA`, antes de entrar en `SICAFIN.Escritorio` siembra un primer usuario humano (`tipo_persona = 'N'`) con hash Argon2id (`DerivadorClaves.Derivar(...)`) y rol `ADMINISTRADOR_SISTEMA` (`a07564e0-6d4c-5561-9aa2-8530b9132c29`) usando `ctx_sesion() = '01920000-0000-7000-8000-000000000001'`, tal como hacen las pruebas de arranque (`ServicioAdministrarUsuariosYRolesPruebas.CrearBaseCifradaConUsuario` / `SembrarUsuarioEnConexion`). Con ese administrador autenticado ya puedes crear los demás usuarios mediante `ServicioAdministrarUsuariosYRoles` o desde la pantalla de usuarios.

Compila una vez y ejecuta servicio y escritorio en dos consolas:

```powershell
dotnet build SICAFIN.slnx -warnaserror

# Consola 1: servicio gRPC/TLS
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project src/SICAFIN.Servicio --no-build

# Consola 2: aplicación de escritorio Avalonia
dotnet run --project src/SICAFIN.Escritorio --no-build
```

### 4. Verificar el canal local sin configurar una estación

En Windows, estas pruebas levantan el servicio en loopback con una copia cifrada y un certificado de prueba. Comprueban el cliente de escritorio con pinning SPKI y validan las llamadas con y sin sesión. No requieren una base de la caja.

```powershell
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Criterio=SCRUM-38/CA-8"
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Criterio=SCRUM-43/CA-11"
```

Esta comprobación no sustituye el arranque manual en una estación limpia ni valida el instalador, la LAN o el certificado de producción.

## Unidades fundacionales (`U-00..U-02 <-> SCRUM-154..156`)

| Unidad | Clave Jira | Alcance principal | Sprint |
|---|---|---|---|
| `U-00` | `SCRUM-154` | Esqueleto de la solución `.NET 10`, fronteras Clean Architecture, lockfiles, inventario de licencias y pruebas de arquitectura | Sprint 1 |
| `U-01` | `SCRUM-155` | Núcleo compartido: puertos, `Resultado<T>`, `Dinero`/`Tasa`, contratos `.proto`, sesión `sicafin-sesion`, idempotencia, persistencia y composición | Sprint 1 |
| `U-02` | `SCRUM-156` | Generador reproducible del esquema SQLite (`generar.py`), clasificación de disparadores (`I`/`II`/`III`) y fecha operativa (`reg_fecha_operativa`) | Sprint 2 |

## JetBrains Rider 2026.3

- Abrir directamente `SICAFIN.slnx`.
- El estilo y los analizadores de `C# 14` / `.NET 10` se rigen por `.editorconfig` (prioridad sobre capas del IDE) junto con la capa compartida `SICAFIN.slnx.DotSettings` (analizadores Roslyn y lectura de `.editorconfig` habilitados).
- Las preferencias personales (`*.DotSettings.user` y `.idea/`) permanecen fuera del control de versiones.
- En Rider, las pruebas de `xunit.v3` sobre `Microsoft.Testing.Platform` se descubren tras compilar el proyecto de pruebas (`Settings | Build, Execution, Deployment | Unit Testing | Testing Platform`).

## Datos y licencias

- `database/` es la fuente única del esquema SQLite y de la base entregada `database/sqlite/caja-inicial.db`. Solo se cambia por PR con la aprobación de `@PabloC2A` (`.github/CODEOWNERS`) y el check `proteccion-datos`.
- `docs/LICENCIAS_TERCEROS.md` registra toda dependencia directa y transitiva. Un paquete que no conste allí hace fallar las pruebas de arquitectura (`DEC-88`).

## Para agentes y desarrolladores

Las reglas comunes están en [`AGENTS.md`](AGENTS.md) (y en `CLAUDE.md`, `.agents/` y `.github/copilot-instructions.md` para cada herramienta), y el flujo de entrega SCRUM en [`docs/agentes/FLUJO-ENTREGA-SCRUM.md`](docs/agentes/FLUJO-ENTREGA-SCRUM.md). La especificación de cada unidad, el plan de sprints, los diagramas y la gobernanza viven en la copia local de planificación (`<PLAN>/`, indicada por `SICAFIN_PLAN_ROOT`), empezando por `07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md` y `07_especificaciones_ia/01_PLAN.md`.

## Glosario breve

| Sigla / Término | Significado en SICAFIN |
|---|---|
| `DEC-*` | Decisiones vigentes de producto, alcance, gobierno y cumplimiento normativo (`<PLAN>/00_gobernanza/DECISIONES.md`). |
| `SD-C1..C5` | Secuencias transversales compartidas: `SD-C1` contabilizar transacción (`SCRUM-83`), `SD-C2` control PLA en efectivo (`SCRUM-84`), `SD-C3` límites normativos (`SCRUM-85`), `SD-C4` presentar/exportar reporte (`SCRUM-147`) y `SD-C5` compensar reverso (`SCRUM-153`). |
| `EGM` | Principio de segregación independiente en revisión (`Productor ≠ Revisor`), validado por agente auditor en solo lectura. |
| `CUC` | Catálogo Único de Cuentas expedido por la SEPS (`SEPS-2022-0194`, adoptado por diseño en `DEC-45`). |
| `SEPS` | Superintendencia de Economía Popular y Solidaria. |
| `JPRF` | Junta de Política y Regulación Financiera (actual `JPRFM`, emisora del Libro I / Norma de cajas). |
| `UAFE` | Unidad de Análisis Financiero y Económico. |
| `LOEPS` | Ley Orgánica de Economía Popular y Solidaria. |
| `COMYF` | Código Orgánico Monetario y Financiero. |
| `LOPDP` | Ley Orgánica de Protección de Datos Personales. |
| `RESU` | Reporte de Operaciones y Transacciones Económicas que Igualen o Superen el Umbral legal (`USD 10.000`, mensual, UAFE). |
| `ROS` | Reporte de Operaciones Inusuales e Injustificadas o Sospechosas ante la UAFE (diferido a V2). |
| `SPKI` | *Subject Public Key Info*: huella SHA-256 de la clave pública usada en el *pinning* TLS (`ADR-032`). |
| `PEN-*` | Registro de riesgos operativos, dependencias externas y validaciones pendientes (`<PLAN>/00_gobernanza/PENDIENTES.md`). |
| `Órgano de Control` | Órgano interno de vigilancia y control de la caja (`SEPS-2025-0148`); término único del dominio (`DEC-05`). |
| `§26 / §29` | Secciones de `<PLAN>/00_gobernanza/SICAFIN_SEGS.md`: edición directa en el lugar sin marcas históricas (`§26`) y redacción activa en presente e identificadores sin tildes ni `ñ` (`§29`). |
