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
