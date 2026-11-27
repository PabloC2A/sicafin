---
name: verificar-compuerta
description: Ejecuta la compuerta oficial de calidad local (Fase 5) mediante compuerta.ps1 y valida arquitectura, formato y pruebas.
argument-hint: "[UNIDAD opcional, ej. SCRUM-37]"
agent: qa
---

# Verificar compuerta oficial (Fase 5)

Unidad opcional: `${input:unidad:Código de unidad o vacío para suite completa}`

Sigue `.agents/skills/sicafin-qa-pruebas/SKILL.md` y `AGENTS.md`:

1. Ejecuta desde la raíz del repositorio:
   ```powershell
   pwsh -File .agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1
   ```
   Si se indicó una unidad, verifica adicionalmente `[Trait("Historia", "<UNIDAD>")]`.
2. Comprueba resultado en verde para:
   - `dotnet restore SICAFIN.slnx --locked-mode`
   - `dotnet format SICAFIN.slnx --verify-no-changes`
   - `dotnet build SICAFIN.slnx -warnaserror`
   - Pruebas de arquitectura, humo y criterios funcionales (excluyendo `Categoria=Carga` en la ejecución cotidiana).
   - Pruebas Python de esquema (`verificar_entrega.py`, `probar_esquema.py`) si aplica.
3. Si falla dos veces seguidas la misma causa (`MAX_RETRIES = 2`), detén reintentos y escala con comando, error exacto y causa raíz sin relajar aserciones.
