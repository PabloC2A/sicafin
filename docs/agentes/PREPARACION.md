# Preparación de Pablo y Denis

Cada persona mantiene su clon, herramientas, credenciales y memoria. No se copia el directorio de configuración de otro equipo ni se instala software por historia.

## 1. Distinguir el equipo que construye del que ejecuta

| Equipo | Requisito que corresponde comprobar | No requiere por este flujo |
|---|---|---|
| Desarrollo | SO y arquitectura del sistema y del proceso, shell, SDK seleccionado desde el worktree y herramientas del rol. | Replicar versiones exactas de otro equipo ni instalar herramientas no usadas. |
| Cliente Windows x64 | Edición, versión y build reales, arquitectura, hash del paquete y modalidad de publicación. | SDK, Git, `gh`, Engram o CodeGraph. |
| Servidor LAN | Inventario propio de SO, servicio `SICAFIN`, cuenta `sicafin-srv`, runtime y artefacto. | Herramientas de desarrollo para operar. |

Registrar el inventario al incorporar cada equipo y actualizarlo solo cuando cambie el SO, la shell, una herramienta o los requisitos de la rama. Una ejecución bajo Linux o WSL no sustituye la evidencia de escritorio Windows x64.

**Selección de SDK:** desde la raíz de `SICAFIN.slnx`, la referencia es `global.json`. Para `10.0.404` con `latestPatch`, se selecciona el mayor parche instalado en la banda `10.0.4xx` igual o superior a `10.0.404`. Ante discrepancias, inspeccionar `dotnet --info` y `dotnet --list-sdks` antes de instalar o cambiar el proyecto ([reglas de `global.json`](https://learn.microsoft.com/en-us/dotnet/core/tools/global-json)).

## 2. Capacidades locales, compuerta y fuentes oficiales

| Capacidad | Comprobación local (solo lectura) | Fuente oficial si falta |
|---|---|---|
| Git y GitHub CLI | `git --version`, `gh --version` | [Git](https://git-scm.com/downloads/win), [GitHub CLI](https://cli.github.com/) |
| SDK y Python | `dotnet --version`, `python --version` | [SDK .NET](https://dotnet.microsoft.com/download), [Python](https://www.python.org/downloads/windows/) |
| Orquestación y memoria | `gentle-ai version`, `engram version` | [Gentle AI](https://github.com/Gentleman-Programming/gentle-ai), [Engram](https://github.com/Gentleman-Programming/engram) |
| Índice semántico | `codegraph --version` | [CodeGraph](https://github.com/colbymchenry/codegraph) |

Antes de instalar o actualizar herramientas, confirmar la versión requerida en `global.json` o en el inventario del equipo y obtener aprobación explícita de `@PabloC2A` o `@RDenis19`. El flujo coordinador completo vive en [FLUJO-ENTREGA-SCRUM.md](FLUJO-ENTREGA-SCRUM.md).

**Compuerta diaria (`compuerta.ps1`) y PowerShell 7 vs Windows PowerShell 5.1:** PowerShell 7 (`pwsh`) y Windows PowerShell 5.1 (`powershell.exe`) no son intercambiables por defecto. Al ejecutar `../../.agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1` o comandos de terminal en Windows, comprobar qué ejecutable corre: Windows PowerShell 5.1 no admite `&&`, `||`, `?:` ni `??`, por lo que las sentencias encadenadas usan `;` comprobando `$LASTEXITCODE` tras cada llamada nativa.

## 3. Configuración por sesión y por entrega

1. **`SICAFIN_PLAN_ROOT` (`<PLAN>`):** definir en PowerShell `$env:SICAFIN_PLAN_ROOT` con la ruta absoluta local de `Planificacion`. Comprobar que contiene la ficha de la historia y los diagramas referenciados; no buscar por todo el disco ni subir la carpeta a servicios externos.
2. **Worktrees por entrega:** ejecutar `git worktree list` antes de crear una rama. Mantener una rama y un worktree único por entrega independiente (`<tipo>/scrum-<n>-<slug>`). Si la entrega ya tiene worktree, reutilizarlo; no cambiar de rama en una carpeta ajena ni trabajar sobre `master` o `HEAD` desacoplado.
3. **GitHub CLI (`gh`):** usar `gh` únicamente con la sesión autenticada del usuario actual (`gh auth status`) dentro de una entrega asignada para consultar PRs abiertos (`gh pr list --state open`), issues duplicados (`gh issue list --state open`), checks y comentarios de revisión; no probar credenciales ajenas ni crear PRs, fusionar ramas o editar issues cuando el encargo sea solo de análisis o lectura.
4. **Engram por raíz absoluta:** resolver el proyecto Engram pasando la raíz absoluta del worktree activo (`cwd` exacto) sin ambigüedad entre clones o worktrees. Conservar la memoria local en cada máquina y publicar en el repo, PR o Jira todo contexto necesario para quien revisa.
5. **CodeGraph por `projectPath`:** consultar CodeGraph indicando explícitamente el `projectPath` del worktree activo. Si falta el índice `.codegraph/` en una entrega con permiso de escritura, ejecutar `gentle-ai codegraph init --cwd <raíz-del-worktree>`; en modo de solo lectura, informar que falta sin inicializarlo.
6. **Relevo entre equipos:** todo traspaso requiere historia, rama, SHA publicado, revisión de ficha, criterios pendientes y evidencia compartida; un worktree local o una nota de Engram no sustituyen el traspaso formal en [TRASPASO-JIRA.md](TRASPASO-JIRA.md).
