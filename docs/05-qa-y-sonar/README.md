# QA y SonarQube local — SICAFIN

Puerta de calidad del proyecto: **Roslyn en build + tests + SonarQube local**.
Nada se sube a `master` con el build en rojo, tests en rojo o el Quality Gate en rojo.

## 1. Roslyn (análisis en compilación, sin instalar nada)

Reglas estrictas vía [`Directory.Build.props`](../../Directory.Build.props) en la raíz:

- `LangVersion=14.0`, `AnalysisLevel=10.0`, `AnalysisMode=Recommended`.
- `TreatWarningsAsErrors=true` — cualquier warning rompe el build.
- `EnforceCodeStyleInBuild=true` — el estilo del `.editorconfig` también rompe el build.

Excepciones documentadas en [`.editorconfig`](../../.editorconfig):

- `**/Migrations/*.cs` = código generado por EF, fuera del análisis.
- `SICAFIN.Tests` = sin `CA1707` (nombres `Metodo_Escenario_Resultado`), `CA1848`, `xUnit1051` ni `S1313` (códigos jerárquicos SEPS usados en fixtures).
- Supresiones puntuales con `Justification`: LINQ traducido a SQL (EF) y fábricas `Resultado<T>`.
- `tools/Sicafin.DevelopmentData` lleva `<SonarQubeExclude>true</SonarQubeExclude>` (utilidad de desarrollo fuera de `SICAFIN.sln`).

Verificación: `dotnet build SICAFIN.sln` → 0 advertencias, 0 errores.

## 2. SonarQube local (Docker, C# 14 / .NET 10 y Quality Gate)

Servidor en Docker (dashboard en `http://localhost:9000`):

```powershell
docker run -d --name sonarqube -p 9000:9000 `
  -e SONAR_ES_BOOTSTRAP_CHECKS_DISABLE=true `
  -v sonarqube_data:/opt/sonarqube/data `
  -v sonarqube_extensions:/opt/sonarqube/extensions `
  -v sonarqube_logs:/opt/sonarqube/logs `
  sonarqube:community
```

Scanner .NET (una sola vez por máquina):

```powershell
dotnet tool install --global dotnet-sonarscanner
```

Token (una sola vez en el dashboard): `http://localhost:9000`
proyecto `SICAFIN` → **My Account → Security** → generar token → guardarlo **solo en sesión o en `.env`** (ignorado por git), nunca en código:

```powershell
$env:SONAR_TOKEN = "squ_xxxxx"
```

Perfil y ajustes recomendados en SonarQube para **.NET 10 / C# 14** sin falsos positivos:

- **Quality Profile (`C#`)**: perfil `SICAFIN - C# 14 (.NET 10)` heredando de `Sonar way extended` (activa reglas C# 14 como `S8367`, `S8368`, `S8380`, `S8381`), con `S927` desactivada (convención `ct` en MediatR) y `S3776` con umbral `35`.
- **Exclusiones de reglas puntuales (`sonar.issue.ignore.multicriteria`)**: `S1313` en `**/SICAFIN.Tests/**` (códigos SEPS), `S2365` en `PaginadorLista.cs` (propiedad bindeada en XAML) y `S2701` en tests de convertidores (`InicioTableroTests.cs`, `SociosEntityListTests.cs`).
- **`sonar.cs.roslyn.ignoreIssues=true`**: evita duplicar en Sonar ~1,200 sugerencias `INFO` locales de Roslyn/IDE (`MVVMTK0042`, `IDE0007`), ya gobernadas en compilación por `Directory.Build.props`.
- **`coverlet.runsettings`**: excluye `**/Migrations/**`, `**/obj/**`, `**/*.g.cs`, `**/*.Designer.cs`, atributos generados y auto-properties triviales (`SkipAutoProps=true`).
- **`sonar.exclusions` / `sonar.coverage.exclusions` / `sonar.cpd.exclusions`**: excluyen migraciones, `bin/`, `obj/`, `.claude/`, `.agents/`, `tools/`, `Program.cs` y `App.axaml.cs`.

Análisis completo (build `--no-incremental` en `Release` + 4 etapas de `pruebas.ps1` con cobertura OpenCover + envío + espera de Quality Gate):

```powershell
.\scripts\run-sonar-local.ps1
```

Resultado: `http://localhost:9000/dashboard?id=SICAFIN`
(artefactos `.sonarqube/` y `.scannerwork/` están en `.gitignore`, no se suben).

## 3. Tests y cobertura

```powershell
dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj --nologo -v q
dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory ./TestResults
```

[`coverlet.runsettings`](../../coverlet.runsettings) fija el formato OpenCover y las exclusiones de cobertura que consume Sonar.
`TestResults/` está en `.gitignore`, no se sube.

## 4. Variables de entorno para QA

### 4.1 Inventario completo

| Variable | Requerida | Uso |
|---|---|---|
| `SICAFIN_ENVIRONMENT` | Recomendada | Entorno de la app: `Development`, `QA`, `Staging`, `Production`. **Precedencia**: CLI `--environment` > esta > `DOTNET_ENVIRONMENT` > `Production` (`EnvironmentDetector`). |
| `DOTNET_ENVIRONMENT` | Alternativa | Fallback si no hay `SICAFIN_ENVIRONMENT` ni CLI. |
| `SICAFIN_DB_KEY` | **Fuera de Development** | Clave SQLCipher de la BD (≥8 chars). Sin fallback fuera de Development. CLI: `--Database:Key`. |
| `SICAFIN_ADMIN_KEY` | **Fuera de Development*** | Contraseña del usuario `admin` en el primer arranque (≥8 chars). CLI: `--Admin:Password`. *Solo si aún no existe el admin en la BD. |
| `SICAFIN_ADMIN_PASSWORD` | Alias | Compatibilidad de `SICAFIN_ADMIN_KEY` (se usa si la canónica está vacía). |
| `SICAFIN_*` (prefijo) | Opcional | Cualquier `SICAFIN_` mapea a `IConfiguration` (`:` → `__`). Ej. `SICAFIN_Database__Path`, `SICAFIN_Serilog__MinimumLevel__Default`. |
| `SONAR_TOKEN` | Sonar | Token del proyecto SICAFIN (secreto, solo local). |
| `SONAR_HOST_URL` | Sonar | Opcional, por defecto `http://localhost:9000`. |

Plantilla sin secretos: [`.env.example`](../../.env.example) (copia a `.env`, ignorado por git).

### 4.2 Cargar en la sesión de PowerShell

```powershell
# Development (default del script; sin claves; fallbacks locales)
.\scripts\set-env.ps1

# QA con claves explícitas
.\scripts\set-env.ps1 -Environment QA -DbKey 'clave-qa-local-2026' -AdminKey 'admin-qa-local-2026'

# Desde .env (tras copiar .env.example → .env)
.\scripts\set-env.ps1 -FromEnvFile
```

El script **solo afecta a la sesión actual** de PowerShell (no persiste en el SO).

### 4.3 Qué hace cada entorno en la práctica

`RutaBaseDatos` (usado por la app real en `App.axaml.cs`) lee `SICAFIN_ENVIRONMENT` /
`DOTNET_ENVIRONMENT` y separa la base de datos por entorno, siempre en
`%AppData%/Sicafin/`:

| Entorno | Archivo | Clave sin `SICAFIN_DB_KEY` | Admin sin `SICAFIN_ADMIN_KEY` |
|---|---|---|---|
| `Development` | `sicafin.db` | usa `ClaveRespaldoDesarrollo` | usa `admin123` (solo 1er arranque) |
| `QA` | `sicafin-qa.db` | **falla** — exige `SICAFIN_DB_KEY` | **falla** si falta el admin y la clave |
| `Staging` | `sicafin-staging.db` | **falla** — exige `SICAFIN_DB_KEY` | **falla** si falta el admin y la clave |
| `Production` (default del Bootstrapper) | `sicafin.db` | **falla** — exige `SICAFIN_DB_KEY` | **falla** si falta el admin y la clave |

Para desarrollo local (sin clave):

```powershell
.\scripts\set-env.ps1
# o: $env:SICAFIN_ENVIRONMENT = "Development"
# o: dotnet run --project SICAFIN.Desktop -- --environment Development
```

Para correr SICAFIN.Desktop en modo QA con su propia base de pruebas:

```powershell
.\scripts\set-env.ps1 -Environment QA -DbKey 'una-clave-de-al-menos-8-caracteres' -AdminKey 'admin-qa-de-al-menos-8'
# o manual:
$env:SICAFIN_ENVIRONMENT = "QA"
$env:SICAFIN_DB_KEY = "una-clave-de-al-menos-8-caracteres"
$env:SICAFIN_ADMIN_KEY = "admin-qa-de-al-menos-8"
```

**Nota de arquitectura (F8, unificado):** el Composition Root es único:
`Program.EjecutarArranque` → `Bootstrapper.Iniciar` (`EnvironmentDetector` +
`ConfigurationLoader` + `DatabaseSecretResolver` + `DependencyInjectionConfigurator`).
La app real (`App.axaml.cs`) **no** construye un `ServiceCollection` propio: es un
adaptador Avalonia que consume el puente temporal `App.Servicios` (asignado por
`Program` durante el lifetime y limpiado en `finally`) y arma la ventana +
`RootNavigator`. Ambos caminos reconocen `QA` como entorno válido y consumen
`appsettings.QA.json` a través de `Bootstrapper`. Las fitness functions
(`FitnessFunctionsFase8Tests`) validan continuousamente que no reaparezca un
segundo root ni Service Locator en ViewModels/Shell.
