---
description: Verifica precondiciones de rama, CODEOWNERS, etiquetas de excepción, commits y CI antes de abrir o cerrar un PR (Fase 7).
argument-hint: "<RAMA o PR>"
---

# Preparar release / PR `$ARGUMENTS` (Fase 7)

Ejecuta la lista de verificación previa a Pull Request o release con el rol **`devops-release`** siguiendo `.agents/skills/sicafin-devops-operacion/SKILL.md` y `AGENTS.md`.

1. **Rama e identidad:** confirma que la rama actual de `$ARGUMENTS` no es `master` y que el PR se abrirá con identidad propia distinta de `@PabloC2A` (para no invalidar la aprobación obligatoria del PO).
2. **Carpetas protegidas y `CODEOWNERS`:**
   - Inspecciona `git diff --name-only origin/master...HEAD` contra `.github/CODEOWNERS`.
   - Si hay cambios en `database/**`, valida orden `SCRUM-82` → `U-02` → unidad consumidora, pruebas antes/después y etiqueta requerida (`excepcion-scrum-82`, `excepcion-u-02` o `excepcion-scrum-<n>`) para el trabajo `proteccion-datos`.
3. **Higiene de commits y dependencias:**
   - Comprueba formato Conventional Commits sin `Co-Authored-By` ni atribución IA.
   - Verifica `packages.lock.json` sincronizado con `Directory.Packages.props` y `docs/LICENCIAS_TERCEROS.md` (`DEC-88`).
4. **Estado CI:** confirma `proteccion-datos` y `validacion` (`.github/workflows/ci.yml`) listos o en verde, más dictamen `APROBADO` de `revisor-critico` y revisión cruzada **Pablo Criollo ↔ Denis Ruiz**.
5. **Vinculación y cierre de issues:** comprueba si existen issues abiertos en GitHub asociados a la historia o a observaciones previas de revisión (`gh issue list --state open`) y exige `Closes #<n>` en la descripción del PR (siguiendo `.github/PULL_REQUEST_TEMPLATE.md`) para que se cierren automáticamente al fusionar en `master`; antes de borrar ramas ya fusionadas, confirma que ningún PR abierto las use como base.
6. **Sincronización con Jira (`SCRUM`):** vía Atlassian MCP (`getJiraIssue`, `addOrEditJiraIssueComment`, `transitionJiraIssue`), comenta el enlace del PR, commit, alcance por rol y verificación, y actualiza el estado a revisión o cerrado **solo si la historia queda completa en `master`** (si falta frontend/QA, comenta avance sin cerrar). Si el entorno no dispone de Atlassian MCP, reporta explícitamente la actualización pendiente al usuario.
