# U-00 · Esqueleto de la solución y pruebas de arquitectura

| | |
|---|---|
| Clave Jira | **SCRUM-154** (épica `SCRUM-6`, Sprint 1, `V1`) |
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica habilitante de la V1 (va antes de cualquier otra unidad) |
| Puntos | 8 (en Jira `SCRUM-154`, Sprint 1; DEC-82) |

## Objetivo

Crear la solución vacía con los 9 proyectos de la vista de desarrollo (PQ-01 y CP-01), sus dependencias permitidas y las pruebas que las vigilan, para que cada unidad posterior tenga dónde ir y la validación automática de arquitectura, compilación y pruebas en CI.

| Proyecto | Capa | Puede depender de |
|---|---|---|
| `SICAFIN.Escritorio` | Presentación | SICAFIN.Contratos |
| `SICAFIN.Contratos` | Contratos | — |
| `SICAFIN.Servicio` | Host | SICAFIN.Contratos, SICAFIN.Aplicacion, SICAFIN.Infraestructura.Datos, SICAFIN.Infraestructura.Reportes, SICAFIN.Infraestructura.Operacion |
| `SICAFIN.Aplicacion` | Aplicación | SICAFIN.Dominio |
| `SICAFIN.Dominio` | Dominio | — |
| `SICAFIN.Infraestructura.Datos` | Infraestructura | SICAFIN.Aplicacion, SICAFIN.Dominio |
| `SICAFIN.Infraestructura.Reportes` | Infraestructura | SICAFIN.Aplicacion, SICAFIN.Dominio |
| `SICAFIN.Infraestructura.Operacion` | Infraestructura | SICAFIN.Aplicacion, SICAFIN.Dominio, SICAFIN.Infraestructura.Datos |
| `SICAFIN.Pruebas` | Pruebas | SICAFIN.Escritorio, SICAFIN.Servicio, SICAFIN.Aplicacion, SICAFIN.Dominio, SICAFIN.Infraestructura.Datos, SICAFIN.Infraestructura.Reportes, SICAFIN.Infraestructura.Operacion |

Las dependencias siguen la regla de Clean Architecture (`ADR-034`): el dominio en el centro sin dependencias, la aplicación sobre el dominio con sus puertos, la infraestructura implementa los puertos de aplicación y `SICAFIN.Servicio` es la raíz de composición.

## Requisito previo: los insumos de datos y licencias en `master`

El paquete de planificación vive fuera del repositorio de código (carpeta hermana `Planificacion`, sin vínculo de compilación). Dentro del repositorio `SICAFIN` viven solo los insumos que la compilación, las pruebas y GitHub Actions leen: `03_datos/` (diccionario de datos y `modelo-fisico-sqlite/` con `00_pragmas.sql` a `06_consultas_reportes_basicos.sql`, `schema_completo.sql`, `caja-inicial.db` y su `LEEME.md`) y `00_gobernanza/LICENCIAS_TERCEROS.md`, con esas mismas rutas y sin copia en `Planificacion` (decisión del Product Owner del 25/11/2026).

Esos insumos se incorporan a `master` **en el mismo commit en que se reemplaza el `.gitignore` legado** por el `.gitignore` vigente del proyecto (que no excluye `src/`, `tests/` ni `*.db`). El legado ignora `*.db`; si se incorporan sin reemplazarlo, `caja-inicial.db` queda fuera de `master` y de los worktrees. Antes de abrir U-00 se comprueba que `git check-ignore -v 03_datos/modelo-fisico-sqlite/caja-inicial.db` no imprime nada y que `git ls-files 03_datos/modelo-fisico-sqlite/caja-inicial.db` y `git ls-files 00_gobernanza/LICENCIAS_TERCEROS.md` los listan. En U-00, el `.gitignore` de la raíz (CA-8) coincide con el de `master` y se valida nuevamente con `git check-ignore`. Las demás carpetas del paquete (diagramas, fichas, planificación, producto y leyes) no se copian al repositorio; los agentes las leen desde `Planificacion`.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general).

**Software Architect**

- `SICAFIN.sln` · **crea**
- `README.md` (nuevo; reemplaza al legado) · **crea**
- `Directory.Build.props` · **crea**
- `Directory.Packages.props` · **crea**
- `.editorconfig` · **crea**
- `global.json` · **crea**
- `.gitignore` · **crea**
- `src/*/*.csproj`
- `src/SICAFIN.Escritorio/Program.cs` · **crea**
- `src/SICAFIN.Escritorio/App.axaml(.cs)` · **crea**
- `src/SICAFIN.Servicio/Program.cs` · **crea**
- `src/*/packages.lock.json`
- `tests/SICAFIN.Pruebas/packages.lock.json` · **crea**
- `tests/SICAFIN.Pruebas/SICAFIN.Pruebas.csproj` · **crea**
- `tests/SICAFIN.Pruebas/Arquitectura/DependenciasPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Comun/BaseDePrueba.cs` · **crea**
- `sqlite/` (artefacto derivado de empaquetado con migraciones incrementales generadas desde la fuente única canónica `03_datos/modelo-fisico-sqlite/`, sin edición manual independiente) · **crea**
- `docs/adr/` · **crea**
- `docs/adr/ADR-001_base-en-equipo-principal.md` · **crea**
- `.github/CODEOWNERS` · **crea**
- `.github/workflows/ci.yml` · **crea**
- `AGENTS.md` (desplegado en la raíz desde `08_agentes/AGENTS.md`) · **crea**
- `CLAUDE.md` y `.claude/` (`settings.json` y `agents/*.md`, desplegados en la raíz desde `08_agentes/claude/`) · **crea**
- `.agents/` (`rules/*.md` y `skills/sicafin-implementacion/SKILL.md`, desplegados en la raíz desde `08_agentes/antigravity/`) · **crea**
- `.github/copilot-instructions.md`, `.github/instructions/` y `.github/agents/` (desplegados en la raíz desde `08_agentes/copilot/.github/`) · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/MainWindow.axaml(.cs)` · **crea**
- `src/SICAFIN.Escritorio/MainWindowViewModel.cs` · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/Humo/` · **crea**

## Paquetes desde el principio

U-00 deja en `Directory.Packages.props`, con versión fija, todos los paquetes de la sección 2 de la especificación general salvo los tres de ADR-033, y cada `.csproj` referencia los suyos. Así las unidades del sprint 1 (SCRUM-80 y U-01) no tocan ni `.csproj` ni `packages.lock.json`. Toda unidad posterior que agrega un paquete lista `Directory.Packages.props`, el `.csproj` que lo usa y los `packages.lock.json` de ese proyecto y de los que lo heredan.

| Proyecto | Paquetes |
|---|---|
| `SICAFIN.Contratos` | `Google.Protobuf`, `Grpc.Core.Api`, `Grpc.Tools` (solo en compilación); el `.csproj` compila todos los `.proto` con un comodín (`<Protobuf Include="**/*.proto" GrpcServices="Both" />`), así que una unidad que agrega un `.proto` no toca el `.csproj` |
| `SICAFIN.Infraestructura.Datos` | `Microsoft.Data.Sqlite.Core` (`10.0.15`), `SQLite3MC.PCLRaw.bundle` (`2.7.1`, `>= 2.7.1`, MIT; nunca `Microsoft.Data.Sqlite`), `Dapper` (`2.1.100`, Apache-2.0; `ADR-035`), `System.Security.Cryptography.ProtectedData` (`10.0.15`) |
| `SICAFIN.Servicio` | `Grpc.AspNetCore` (`2.85.0`, proyecto `Microsoft.NET.Sdk.Web`, con `Microsoft.AspNetCore.RateLimiting` del framework compartido), `Microsoft.Extensions.Hosting.WindowsServices` (`10.0.15`), `System.Security.Cryptography.ProtectedData` (`10.0.15`), `Riok.Mapperly` (`4.3.1`, Apache-2.0, generador de código; `ADR-037`) |
| `SICAFIN.Escritorio` | `Avalonia` (`12.2.0`, `>= 12.1.0`), `Avalonia.Desktop` (`12.2.0`), `FluentAvaloniaUI` (`3.1.0`), `CommunityToolkit.Mvvm` (`8.4.2`, MIT; `ADR-037`), `Grpc.Net.Client` (`2.85.0`) — solo marco MIT gratuito, prohibidas herramientas de pago o comunitarias de Avalonia Accelerate |
| `SICAFIN.Pruebas` | `xunit.v3`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `FsCheck` y `FsCheck.Xunit.v3` (`3.6.0`, BSD-3-Clause), `Microsoft.Extensions.TimeProvider.Testing` (`10.11.1`, MIT); `dotnet-stryker` (`5.1.0`, Apache-2.0) como herramienta local en `.config/dotnet-tools.json` (`ADR-037`) |
| `SICAFIN.Aplicacion` | `Riok.Mapperly` (`4.3.1`, generador de código para los DTO de aplicación) |
| `SICAFIN.Dominio, SICAFIN.Infraestructura.Reportes, SICAFIN.Infraestructura.Operacion` | ninguno (Reportes recibe `QuestPDF` y `ClosedXML` en SCRUM-147) |

## Criterios de aceptación

- **CA-1.** `dotnet build SICAFIN.sln -warnaserror` compila los 9 proyectos sin advertencias, con `Nullable` y `TreatWarningsAsErrors` activados en `Directory.Build.props`.
- **CA-2.** Una prueba de arquitectura (`Categoria=Arquitectura`) falla si un proyecto referencia otro que no está en su columna «Puede depender de». En particular, `SICAFIN.Dominio` no referencia nada, `SICAFIN.Aplicacion` solo referencia `SICAFIN.Dominio` (no referencia `SICAFIN.Contratos` ni la infraestructura), las infraestructuras no referencian `SICAFIN.Servicio` ni `SICAFIN.Contratos` y `SICAFIN.Escritorio` solo referencia `SICAFIN.Contratos` (no referencia `SICAFIN.Infraestructura.Datos`, `SICAFIN.Infraestructura.Reportes`, `SICAFIN.Dominio` ni paquetes de SQLite o `ClosedXML`).
- **CA-3.** Fuente canónica única del esquema: `03_datos/modelo-fisico-sqlite/` (`00_pragmas.sql`..`06_consultas_reportes_basicos.sql` y `caja-inicial.db`) es la única fuente de verdad del esquema SQLite y datos semilla. La carpeta `sqlite/` de despliegue contiene exclusivamente copias/migraciones incrementales empaquetadas desde dicha fuente (nunca editadas manualmente por separado). `BaseDePrueba` copia `03_datos/modelo-fisico-sqlite/caja-inicial.db` a una carpeta temporal por prueba y la abre con `00_pragmas.sql`; ninguna prueba escribe en la base entregada.
- **CA-4.** Las versiones de los paquetes están centralizadas en `Directory.Packages.props` con `<CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>` para fijar transitivas verificadas (`SQLitePCLRaw.core 3.0.5` y, cuando entre `SCRUM-147`, `SixLabors.Fonts 2.1.3` sin `<PackageReference>` directo en ningún `.csproj`), y solo incluyen los de la lista permitida de la especificación general; están todos los de la tabla «Paquetes desde el principio», referenciados en su proyecto.
- **CA-5.** `dotnet test tests/SICAFIN.Pruebas` pasa con una prueba de humo por cada uno de los 9 proyectos, en `tests/SICAFIN.Pruebas/Humo/<Proyecto>HumoPruebas.cs` (QA Engineer). `dotnet restore --locked-mode` pasa con los `packages.lock.json` versionados de cada proyecto.
- **CA-6.** Los dos ejecutables arrancan desde su `Program.cs`: `SICAFIN.Servicio` levanta el host sin abrir puertos fuera de la configuración y `SICAFIN.Escritorio` abre, desde `App.axaml`, la ventana principal vacía `MainWindow.axaml` enlazada a `MainWindowViewModel` (Frontend Developer). El repositorio incorpora `.github/CODEOWNERS`, `.github/workflows/ci.yml`, `.gitignore`, `docs/adr/`, la configuración multi-agente desplegada en la raíz del repositorio (`./AGENTS.md`, `./CLAUDE.md`, `./.claude/settings.json` activo en raíz con reglas `Edit(**/<carpeta>/**)`, `./.claude/agents/`, `./.agents/`, `./.github/copilot-instructions.md`, `./.github/instructions/`, `./.github/agents/`) tomando `08_agentes/` como fuente de solo lectura sin modificarla, `global.json` y un `README.md` nuevo (qué es SICAFIN, cómo compilar y probar, y referencia a `AGENTS.md` y `07_especificaciones_ia/`). Se exige protección de la rama principal (**PR obligatorio, revisión de Code Owners, check `proteccion-datos` obligatorio, sin *force push***), `.github/CODEOWNERS` asignando `03_datos/**` (y rutas protegidas) a `@PabloC2A` (Pablo Criollo) y el trabajo bloqueante `proteccion-datos` en `.github/workflows/ci.yml` (donde `excepcion-scrum-82`, `excepcion-u-02` y la referencia de la unidad propietaria para un traslado posterior de clase III aportan trazabilidad auxiliar y nunca sustituyen la aprobación de `@PabloC2A`). Los agentes abren siempre sus Pull Requests con **identidad propia** (cuenta de máquina o token separado, nunca con `@PabloC2A`) porque GitHub no permite aprobar un PR propio y la aprobación del PO quedaría anulada. Completa el criterio la ejecución en CI de la compilación estricta, pruebas de arquitectura y suite de pruebas.
- **CA-7.** U-00 reestructura el repositorio existente: retira del árbol de trabajo los proyectos legados (`SICAFIN.Domain/`, `SICAFIN.Application/`, `SICAFIN.Infrastructure/`, `SICAFIN.Desktop/`, `SICAFIN.Api/`, `SICAFIN.Tests/`) y el resto del código y la documentación anteriores: `docs/`, `scripts/`, `tools/Sicafin.DevelopmentData/`, `.run/`, `.vscode/`, `.github/workflows/release.yml`, `.env.example`, `.env.development.example`, `.env.qa.example`, `.env.staging.example`, `.env.production.example`, `coverlet.runsettings`, `nuget.config`, `README.md` (todas son rutas versionadas en el repositorio anterior; `docs/adr/` y `README.md` los crea U-00 de nuevo). `SICAFIN.sln`, `.editorconfig`, `Directory.Build.props`, `global.json`, `.gitignore` y `.github/workflows/ci.yml` no se retiran: U-00 los reemplaza. Lo retirado sigue consultable en la etiqueta `legado` (creada antes de empezar U-00), no se edita en su sitio y no se porta en U-00: cada unidad porta lo suyo desde `legado`. Después de U-00, `git ls-files` no lista ningún archivo bajo esas rutas salvo los que U-00 vuelve a crear con contenido nuevo (`docs/adr/` y `README.md`), y `git rev-parse legado` resuelve sin error. Solo en U-00 (rol arquitecto o integración) se permite retirar o mover archivos desde esas rutas legadas; en cualquier otra unidad permanecen prohibidos. Se verifica directamente con `git ls-files` y `git rev-parse legado`.
- **CA-8.** El nuevo `.gitignore` reemplaza al legado, que ignoraba `src/` y `*.db`; no se edita el anterior. `git check-ignore` no ignora `src/SICAFIN.Dominio/SICAFIN.Dominio.csproj`, `tests/SICAFIN.Pruebas/SICAFIN.Pruebas.csproj` ni `03_datos/modelo-fisico-sqlite/caja-inicial.db`, y `caja-inicial.db` queda versionada. Se verifica con `git check-ignore`.
- **CA-9 (Puerta de calidad de licencias · `DEC-88`, `ADR-033`, propuesta para Sprint 1).** Una prueba automatizada de arquitectura (`[Trait("Categoria", "Arquitectura")]` en `tests/SICAFIN.Pruebas/Arquitectura/DependenciasPruebas.cs`) lee el **grafo resuelto de dependencias** (`packages.lock.json` / `project.assets.json` además de `Directory.Packages.props` y los `.csproj`) y falla automáticamente si: (a) algún paquete directo o transitivo resuelto no consta como aprobado en `00_gobernanza/LICENCIAS_TERCEROS.md`; (b) algún proyecto `.csproj` declara `<PackageReference Include="SixLabors.*" />`, algún `.cs` importa `using SixLabors.*;` o algún proyecto referencia componentes de pago/comunitarios de Avalonia Accelerate (se permite únicamente el pin transitivo `<PackageVersion Include="SixLabors.Fonts" ... />` en `Directory.Packages.props` con `CentralPackageTransitivePinningEnabled=true`); o (c) aparece una dependencia con licencia `AGPL`, `GPL` o comercial.
- **CA-10 (Avisos de terceros · `DEC-88`, `ADR-033`).** La compilación de publicación genera el archivo `AVISOS_TERCEROS.txt` a partir de `00_gobernanza/LICENCIAS_TERCEROS.md` (incluyendo avisos MIT, Apache-2.0, BSD-3-Clause, OFL-1.1 de fuentes embebidas y los avisos nativos empaquetados por `QuestPDF` y `SQLite3MC` listados en §4.1) en la salida de `SICAFIN.Escritorio`, `SICAFIN.Servicio` y del instalador, y `SICAFIN.Escritorio` expone dicho texto en el diálogo «Acerca de SICAFIN».

Los criterios CA-1, CA-4, CA-7 y CA-8 se verifican mediante comandos CLI/CI y no llevan prueba xUnit: CA-1, `dotnet build SICAFIN.sln -warnaserror`; CA-4, `dotnet restore --locked-mode`; CA-7, `git ls-files` sin rutas retiradas y `git rev-parse legado`; CA-8, `git check-ignore` sin exclusión de `src/`, `tests/` ni `caja-inicial.db`. Los demás llevan `[Trait("Criterio", "U-00/CA-n")]`.

## Trabajo por rol

1. **Software Architect.** Solución, proyectos, referencias permitidas, `Directory.*.props` con los paquetes de la tabla, arranque de los dos ejecutables (`Program.cs` y `App.axaml(.cs)`), `packages.lock.json`, CI, `BaseDePrueba`, retiro del código anterior, `README.md` y `.gitignore` nuevos (CA-1, CA-4, CA-7 y CA-8, que verifica un comando, y la prueba de dependencias de CA-2).
2. **Frontend Developer.** `MainWindow.axaml(.cs)` y `MainWindowViewModel.cs`, sin lógica de negocio (la parte del escritorio de CA-6).
3. **QA Engineer.** Las pruebas de humo de `tests/SICAFIN.Pruebas/Humo/`: una por proyecto (CA-5), la copia temporal de `BaseDePrueba` (CA-3) y el arranque de los dos ejecutables (CA-6).

## Prueba de cada criterio

Cada criterio tiene un rol responsable y su archivo de prueba. Cada rol implementa y verifica los criterios asignados en su archivo de prueba; en integración deben pasar todos los criterios de la unidad.

| Criterio | Rol | Archivo de prueba |
|---|---|---|
| CA-2 | Software Architect | `tests/SICAFIN.Pruebas/Arquitectura/DependenciasPruebas.cs` |
| CA-3 | QA Engineer | `tests/SICAFIN.Pruebas/Humo/` |
| CA-5 | QA Engineer | `tests/SICAFIN.Pruebas/Humo/` |
| CA-6 | QA Engineer | `tests/SICAFIN.Pruebas/Humo/` |
| CA-1 | — | Lo verifica un comando: dotnet build SICAFIN.sln -warnaserror |
| CA-4 | — | Lo verifica un comando: dotnet restore --locked-mode |
| CA-7 | — | Lo verifica un comando: git ls-files sin rutas retiradas y git rev-parse legado |
| CA-8 | — | Lo verifica un comando: git check-ignore src/SICAFIN.Dominio/SICAFIN.Dominio.csproj tests/SICAFIN.Pruebas/SICAFIN.Pruebas.csproj 03_datos/modelo-fisico-sqlite/caja-inicial.db |

## Retiro del código anterior (CA-7)

Decisión del Product Owner: U-00 reestructura el repositorio existente en lugar de partir de uno vacío. La persona crea antes la etiqueta `legado` sobre el último commit del código anterior; el rol arquitecto retira en U-00 las rutas legadas y consulta lo retirado en la etiqueta (`git worktree add ../sicafin-legado legado`).

```
git rev-parse legado                       # debe existir antes de retirar nada
git rm -r -q --ignore-unmatch SICAFIN.Domain SICAFIN.Application SICAFIN.Infrastructure SICAFIN.Desktop SICAFIN.Api SICAFIN.Tests docs scripts tools/Sicafin.DevelopmentData .run .vscode .github/workflows/release.yml .env.example .env.development.example .env.qa.example .env.staging.example .env.production.example coverlet.runsettings nuget.config README.md
# verificar que el .gitignore vigente reemplaza al legado sin ignorar src/ ni *.db (CA-8)
```

`README.md` y `docs/adr/` figuran tanto en la lista de retiro como en la de creación: se retira el contenido legado y U-00 crea el contenido nuevo en el mismo commit (CA-6).

En U-00 se autoriza retirar o mover archivos desde esas rutas legadas únicamente cuando el destino corresponde a la lista de archivos permitidos; en cualquier unidad posterior, modificar o eliminar archivos legados queda prohibido.

## Restricciones técnicas y normativas

- **S-01 · DECIDIDO:** Avalonia UI con FluentAvalonia, en Windows. `SICAFIN.Escritorio` se crea como proyecto Avalonia, y nada fuera de él depende de Avalonia.
- **S-02 · DECIDIDO:** gRPC/TLS 5443 (`ADR-032`). Puerto y certificado en configuración, no en el código.
- **S-07 · DECIDIDO:** cifrado en reposo con **SQLite3 Multiple Ciphers** (`SQLite3MC.PCLRaw.bundle` `2.7.1`, `>= 2.7.1`, MIT, compatible SQLCipher v4; `ADR-031`). La fábrica de conexiones (SCRUM-80) abre la base cifrada; la clave no va en el código ni en el repositorio.
