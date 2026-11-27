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
