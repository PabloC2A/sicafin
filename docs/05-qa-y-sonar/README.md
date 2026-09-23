# QA y SonarQube local — SICAFIN

Puerta de calidad del proyecto: **Roslyn en build + tests + SonarQube local**.
Nada se sube a `master` con el build en rojo, tests en rojo o el Quality Gate en rojo.

## 1. Roslyn (análisis en compilación, sin instalar nada)

Reglas estrictas para los 5 proyectos vía `Directory.Build.props` en la raíz:

- `TreatWarningsAsErrors=true` — cualquier warning rompe el build.
- `AnalysisMode=Recommended` — analizadores .NET/CA activos.
- `EnforceCodeStyleInBuild=true` — el estilo del `.editorconfig` también rompe el build.

Excepciones documentadas en `.editorconfig`:

- `**/Migrations/*.cs` = código generado por EF, fuera del análisis.
- `SICAFIN.Tests` = sin CA1707 (nombres `Metodo_Escenario_Resultado`) ni CA1848.
- Supresiones puntuales con `Justification`: LINQ traducido a SQL (EF),
  `Money.Moneda` como instancia (multi-moneda futuro) y fábricas `Resultado<T>`.

Verificación: `dotnet build SICAFIN.sln` → 0 advertencias, 0 errores.

## 2. SonarQube local (métricas y Quality Gate)

Servidor en Docker (dashboard en `http://localhost:9000`):

```powershell
docker run -d --name sonarqube -p 9000:9000 `
  -v sonarqube_data:/opt/sonarqube/data `
  -v sonarqube_extensions:/opt/sonarqube/extensions `
  -v sonarqube_logs:/opt/sonarqube/logs `
  sonarqube:community
```

Scanner .NET (una sola vez por máquina):

```powershell
dotnet tool install --global dotnet-sonarscanner
```

Token (una sola vez, manual en el dashboard): `http://localhost:9000`
proyecto `SICAFIN` → generar token → guardarlo **solo como variable de entorno**,
nunca en código:

```powershell
$env:SONAR_TOKEN = "sqp_xxxxx"
```

Análisis completo (build + tests con cobertura OpenCover + envío):

```powershell
.\scripts\run-sonar-local.ps1
```

Resultado: `http://localhost:9000/dashboard?id=SICAFIN`
(artefactos `.sonarqube/` y `.scannerwork/` están en `.gitignore`, no se suben).

## 3. Tests y cobertura

```powershell
dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj --nologo -v q
dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj --collect:"XPlat Code Coverage" --results-directory ./TestResults
```

`coverlet.runsettings` fija el formato OpenCover que consume Sonar.
`TestResults/` está en `.gitignore`, no se sube.

## 4. Variables de entorno para QA

| Variable | Uso |
|---|---|
| `SONAR_TOKEN` | Token del proyecto SICAFIN (secreto, solo local) |
| `SONAR_HOST_URL` | Opcional, por defecto `http://localhost:9000` |
| `SICAFIN_ENVIRONMENT` / `DOTNET_ENVIRONMENT` | Entorno: `Development`, `QA`, `Staging`, `Production`. Sin definir, **`EnvironmentDetector` (Bootstrapper) usa `Production`**. |
| `SICAFIN_DB_KEY` | Clave de la BD cifrada (secreto, solo local). Obligatoria fuera de `Development`, sin fallback |

### Qué hace `QA` en la práctica

`RutaBaseDatos` (usado por la app real en `App.axaml.cs`) lee `SICAFIN_ENVIRONMENT` /
`DOTNET_ENVIRONMENT` y separa la base de datos por entorno, siempre en
`%AppData%/Sicafin/`:

| Entorno | Archivo | Clave sin `SICAFIN_DB_KEY` |
|---|---|---|
| `Development` | `sicafin.db` | usa `ClaveRespaldoDesarrollo` |
| `QA` | `sicafin-qa.db` | **falla** — exige `SICAFIN_DB_KEY` |
| `Staging` | `sicafin-staging.db` | **falla** — exige `SICAFIN_DB_KEY` |
| `Production` (default del Bootstrapper) | `sicafin.db` | **falla** — exige `SICAFIN_DB_KEY` |

Para desarrollo local (sin clave):

```powershell
$env:SICAFIN_ENVIRONMENT = "Development"
# o: dotnet run --project SICAFIN.Desktop -- --environment Development
```

Para correr SICAFIN.Desktop en modo QA con su propia base de pruebas:

```powershell
$env:SICAFIN_ENVIRONMENT = "QA"
$env:SICAFIN_DB_KEY = "una-clave-de-al-menos-8-caracteres"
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
