# Configuración Portable y Precedencia de Herramientas MCP

SICAFIN mantiene una plantilla agnóstica en [`.mcp.example.json`](../../.mcp.example.json) sin rutas personales, puertos fijos locales (`127.0.0.1` / `localhost`), transporte legacy `/sse` ni credenciales reales. El antiguo `.agents/mcp_config.json` fue retirado por acoplar el repositorio a un puerto local específico.

## 1. Configuración local por plataforma

### Antigravity (`~/.gemini/config/mcp_config.json`)
1. Copiar las entradas necesarias desde `.mcp.example.json` al archivo global del usuario `~/.gemini/config/mcp_config.json` (nunca versionar secretos dentro del repositorio).
2. Sustituir los marcadores con valores locales:
   - `RIDER_BIN_PATH`: ruta al ejecutable de JetBrains Rider (`2026.3`), por ejemplo `C:\Users\<usuario>\AppData\Local\Programs\Rider\bin\rider64.exe`.
   - `RIDER_MCP_PORT`: puerto asignado por Rider para el puente MCP (cuando aplique).
   - `SICAFIN_REPO_PATH`: ruta absoluta al clon local de `SICAFIN`.
   - `SONAR_TOKEN` y `SONAR_URL`: token personal y URL del servidor SonarQube local o corporativo.
3. `context7` y `atlassian` emplean Streamable HTTP con autenticación OAuth administrada por el cliente.
4. `codegraph` requiere el binario `codegraph` en `PATH`; si existe `.codegraph/` en la raíz, se inicia por `stdio`.

### Claude Code (`.mcp.json` local no versionado o `~/.claude.json`)
1. Para habilitar servidores por proyecto sin subir credenciales, crear `.mcp.json` en la raíz a partir de `.mcp.example.json` (o definir los servidores en el perfil de usuario `~/.claude.json`) y asegurar que permanezca fuera de Git si contiene rutas o tokens locales.
2. En Windows, declarar variables de entorno en la sesión o perfil de usuario antes de lanzar Claude Code para que `${SONAR_TOKEN}`, `${SONAR_URL}` y rutas locales se resuelvan correctamente.

## 2. Qué herramienta usar primero (orden de precedencia)

| Necesidad | 1.ª opción | 2.ª opción | Criterio anti-obsolescencia |
|---|---|---|---|
| Explorar símbolos, jerarquías, llamadas o diagnósticos C# | `CodeGraph` (`codegraph_explore` si existe `.codegraph/`) | `Rider MCP` (`search_symbol`, `find_usages`, `get_file_problems`) → `rg` / lectura acotada | Verificar en código vivo y `SICAFIN.slnx` antes de citar |
| Refactorizar tipos, renombrar o correr pruebas desde IDE | `Rider MCP` (`rename_refactoring`, `test_run_start`) | CLI `dotnet test --project ...` / `dotnet build` | Confirmar compilación `-warnaserror` en terminal |
| Consultar APIs (.NET 10, C# 14, Avalonia 12, FluentAvalonia, Dapper, xunit.v3) | `Context7` (`resolve-library-id` → `query-docs`) | Microsoft Learn / JetBrains Docs | Prohibido asumir APIs obsoletas o de versiones previas |
| Consultar, comentar y transicionar historias Jira (`SCRUM`) | `Atlassian` (`getJiraIssue`, `searchJiraIssuesUsingJql`, `transitionJiraIssue`, `addOrEditJiraIssueComment`, `editJiraIssue`) | `../Planificacion/07_especificaciones_ia/` y `02_planificacion/` | Jira (`SCRUM`) es la fuente viva (`DEC-04`); no cerrar historias con entregas parciales y reportar pendiente si falta MCP |
| Inspeccionar deuda técnica, cobertura o hotspots | `SonarQube` (`list_branches`, `get_system_info`, `search_sonar_issues_in_projects`) | Salida de cobertura CI (`ci.yml`) | Verificar siempre rama y fecha del análisis antes de reportar |
| Revisar PRs, issues, etiquetas de excepción y checks (`proteccion-datos`) | `gh` CLI (`gh pr view`, `gh pr checks`, `gh run view`, `gh issue list`) | `git log` / `git diff` local | No reportar un check como vigente sin confirmar el commit ni borrar ramas base con PRs dependientes |
