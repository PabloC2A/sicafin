---
description: Ejecuta la compuerta oficial de calidad local (Fase 5) mediante compuerta.ps1.
argument-hint: "[UNIDAD opcional (ej. SCRUM-37)]"
---

# Verificar compuerta oficial `$ARGUMENTS` (Fase 5)

Ejecuta y evalúa la compuerta técnica de **SICAFIN** siguiendo `.agents/skills/sicafin-qa-pruebas/SKILL.md` y `AGENTS.md`.

1. Ejecuta el script oficial desde la raíz del repositorio:
   ```powershell
   pwsh -File .agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1
   ```
   Si se especificó unidad (`$ARGUMENTS`), incluye o filtra adicionalmente `[Trait("Historia", "$ARGUMENTS")]` conforme a los parámetros soportados por `compuerta.ps1`.
2. Verifica que pasen sin advertencias ni errores:
   - `dotnet restore SICAFIN.slnx --locked-mode`
   - `dotnet format SICAFIN.slnx --verify-no-changes`
   - `dotnet build SICAFIN.slnx -warnaserror`
   - Pruebas de arquitectura (`Categoria=Arquitectura`), humo (`Categoria=Humo`) y unidad `$ARGUMENTS` (excluyendo `Categoria=Carga` en la suite diaria).
   - Pruebas Python de esquema (`verificar_entrega.py` y `probar_esquema.py`) si hubo cambios o referencia a `database/sqlite/`.
3. Ante 2 fallos consecutivos sobre la misma causa (`MAX_RETRIES = 2`), detén los reintentos, documenta comando, salida exacta y causa raíz, y escala a `arquitecto`, `revisor-critico` o responsable humano.
