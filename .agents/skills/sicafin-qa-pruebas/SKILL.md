---
name: sicafin-qa-pruebas
description: "Trigger: pruebas, QA, xunit, BaseDePrueba, SesionAvalonia, cobertura, stryker, compuerta. Verifica criterios CA-n, disparadores SQLite, UI Avalonia y mutacion."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Activar al crear pruebas de aceptación, verificar regresiones, medir cobertura/mutación o correr la compuerta en `tests/SICAFIN.Pruebas/`. Prohibido editar `src/**` o relajar aserciones.

## Hard Rules

- `Productor != Revisor`: redactar pruebas desde `CA-n` en `<PLAN>/07_especificaciones_ia/unidades/<UNIDAD>.md` sin mocks permisivos en reglas ni seguridad; validar `Error.Funcional` exacto.
- Etiquetar con `[Trait("Historia", "<UNIDAD>")]` y `[Trait("Criterio", "<UNIDAD>/CA-n")]`.
- Sintaxis MTP `xunit.v3`: `dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=<UNIDAD>"` o `--filter-not-trait "Categoria=Carga"`.
- BD en `BaseDePrueba` (copia temporal `caja-inicial.db`, `00_pragmas.sql`, `sha256()`, `ctx_sesion()`); UI en `SesionAvalonia.Ejecutar(...)` drenando `Dispatcher.UIThread.RunJobs()`.
- Cobertura con `dotnet-coverage 18.12.0` excluyendo `CompiledAvaloniaXaml`, `NamespaceInfo`, `[\x01-\x1F]`, `________________`, `*.axaml`, `*.g.cs`; mutación con `dotnet-stryker` (`.config/dotnet-tools.json`).

## Decision Gates

| Situación | Acción |
|---|---|
| Falla prueba fiel a `CA-n` | Reportar defecto; máximo `2` ciclos (`MAX_RETRIES = 2`), nunca relajar `Assert` |
| Validación local antes de auditoría | Ejecutar `scripts/compuerta.ps1` (`-SoloRapido` o `-ConCobertura` opcional) |
| Prueba asigna varios roles | Elegir roles compatibles en `aud_incompatibilidad_rol` |

## Execution Steps

1. Mapear cada `CA-n` a `BaseDePrueba` o `SesionAvalonia` con ambos `[Trait]`.

Good: `Assert.True(res.EsFallo); Assert.Equal("E-SEG-SESION", res.Error.Codigo);`
Bad: `mockRepo.Setup(...).ReturnsAsync(true); Assert.NotNull(res);`

2. Iterar con `pwsh -File .agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1 -SoloRapido -FiltroTrait "Historia=<UNIDAD>"`.
3. Correr `compuerta.ps1` completa (con Python SQLite) antes de `revisor-critico`.

## Output Contract

Devolver matriz `CA-n` -> prueba y código verificado, más salida resumida de `scripts/compuerta.ps1`.

## References

- `scripts/compuerta.ps1`
- `tests/SICAFIN.Pruebas/Comun/BaseDePrueba.cs`
- `tests/SICAFIN.Pruebas/Comun/SesionAvalonia.cs`
- `.config/dotnet-tools.json`

Para cambios de escritorio, instalación o integración Windows aplicar la [matriz Windows x64](../../../docs/agentes/QA-WINDOWS.md). Registrar los destinos pendientes sin inferir compatibilidad desde CI.
