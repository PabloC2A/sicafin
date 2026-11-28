---
name: preparar-release-pr
description: Verifica rama, CODEOWNERS, etiquetas excepcion-scrum-*, higiene de commits y estado CI antes de abrir o fusionar un PR (Fase 7).
argument-hint: "[RAMA o PR]"
agent: devops-release
---

# Preparar release / PR (Fase 7)

Rama o PR objetivo: `${input:objetivo:Nombre de rama o número de PR}`

Ejecuta la verificación previa a integración siguiendo `.agents/skills/sicafin-devops-operacion/SKILL.md` y `AGENTS.md`:

1. **Rama e identidad:** confirma rama distinta de `master` y cuenta/token de PR distinto de `@PabloC2A` para preservar la aprobación obligatoria del PO.
2. **Protección y `CODEOWNERS`:** revisa `git diff --name-only origin/master...HEAD` contra `.github/CODEOWNERS`. Ante cambios en `database/**`, confirma orden `SCRUM-82` → `U-02` → unidad consumidora, pruebas antes/después y etiqueta `excepcion-scrum-82`, `excepcion-u-02` o `excepcion-scrum-<n>`.
3. **Commits y dependencias:** verifica Conventional Commits sin `Co-Authored-By` ni atribución IA, y coherencia entre `Directory.Packages.props`, `packages.lock.json` y `docs/LICENCIAS_TERCEROS.md` (`DEC-88`).
4. **Compuerta y CI:** confirma dictamen `APROBADO` de `revisor-critico`, revisión cruzada **Pablo Criollo ↔ Denis Ruiz** y checks `proteccion-datos` y `validacion` en `.github/workflows/ci.yml`.
5. **Vinculación y cierre de issues:** comprueba si existen issues abiertos en GitHub asociados a la historia o a observaciones previas de revisión (`gh issue list --state open`) y exige `Closes #<n>` en la descripción del PR (siguiendo `.github/PULL_REQUEST_TEMPLATE.md`) para que se cierren automáticamente al fusionar en `master`; antes de borrar ramas ya fusionadas, confirma que ningún PR abierto las use como base.
6. **Sincronización con Jira (`SCRUM`):** vía Atlassian MCP (`getJiraIssue`, `addOrEditJiraIssueComment`, `transitionJiraIssue`), comenta el enlace del PR, commit, alcance por rol y verificación, y actualiza el estado a revisión o cerrado **solo si la historia queda completa en `master`** (si falta frontend/QA, comenta avance sin cerrar). Si el entorno no dispone de Atlassian MCP, reporta explícitamente la actualización pendiente al usuario.
