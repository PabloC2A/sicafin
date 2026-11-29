---
name: sicafin-qa-pruebas
description: "Trigger: pruebas, QA, xunit, BaseDePrueba, SesionAvalonia, cobertura, stryker, compuerta. Verifica criterios CA-n, disparadores SQLite, UI Avalonia y mutacion."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Activar al crear pruebas de aceptación, verificar regresiones, medir cobertura/mutación, ejecutar la matriz Windows x64 o correr la compuerta en `tests/SICAFIN.Pruebas/`. Prohibido editar `src/**` o relajar aserciones.

## Hard Rules

- `Productor != Revisor`: derivar pruebas desde `CA-n` en `<PLAN>/07_especificaciones_ia/unidades/<UNIDAD>.md` y diagramas citados (no del resumen del implementador), sin mocks permisivos en reglas ni seguridad; validar `Error.Funcional` exacto.
- **Trazabilidad obligatoria `CA-n` -> `Trait`:** etiquetar toda prueba de aceptación con `[Trait("Historia", "<UNIDAD>")]` y `[Trait("Criterio", "<UNIDAD>/CA-n")]`, documentando precondición, acción, resultado esperado y efecto observable vinculados al SHA verificado.
- Sintaxis MTP `xunit.v3`: `dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=<UNIDAD>"` o `--filter-not-trait "Categoria=Carga"`.
- BD en `BaseDePrueba` (copia temporal `caja-inicial.db`, `00_pragmas.sql`, `sha256()`, `ctx_sesion()`); UI en `SesionAvalonia.Ejecutar(...)` drenando `Dispatcher.UIThread.RunJobs()`.
- **Compuerta diaria/PR vs release:** en cada PR correr `scripts/compuerta.ps1` (restauración `--locked-mode`, formato, build `-warnaserror`, pruebas excluyendo `Categoria=Carga` o por `Historia=<UNIDAD>` y verificación SQLite). Reservar para **release** (no por cada PR): matriz Windows x64 con el mismo hash, pruebas de carga (`Categoria=Carga`, `p95 < 0,5 s` con 5 estaciones concurrentes), mutación con `dotnet-stryker` (`.config/dotnet-tools.json`), sesión exploratoria y revisión de accesibilidad de ventanilla (teclado/Tab, foco visible y legibilidad en FluentAvalonia).
- **Destinos Windows x64 (D1):** `Windows 11 x64` es el destino oficial; `Windows 10 Pro x64` se valida como destino funcional sin soporte oficial de Microsoft/.NET 10 sujeto a riesgo firmado por el PO. Registrar cliente y servidor por separado sin inferir compatibilidad desde CI.

## Decision Gates

| Situación | Acción |
|---|---|
| Falla prueba fiel a `CA-n` | Abrir/reportar defecto (`defecto`); máximo `2` ciclos (`MAX_RETRIES = 2`), nunca relajar `Assert` |
| Validación diaria / antes de auditoría | Ejecutar `scripts/compuerta.ps1` (`-SoloRapido` o `-ConCobertura` opcional) |
| Cambio de escritorio, instalador o release | Aplicar matriz Windows 11/10 x64 (`D1`), carga `p95 < 0,5 s`, `stryker`, exploratoria y accesibilidad ventanilla |
| Prueba asigna varios roles | Elegir roles compatibles en `aud_incompatibilidad_rol` |

## Execution Steps

1. Mapear cada `CA-n` a `BaseDePrueba` o `SesionAvalonia` con ambos `[Trait]`.

Good: `Assert.True(res.EsFallo); Assert.Equal("E-SEG-SESION", res.Error.Codigo);`
Bad: `mockRepo.Setup(...).ReturnsAsync(true); Assert.NotNull(res);`

2. Iterar por historia con `pwsh -File .agents/skills/sicafin-qa-pruebas/scripts/compuerta.ps1 -SoloRapido -FiltroTrait "Historia=<UNIDAD>"`.
3. Correr `compuerta.ps1` completa antes de `revisor-critico`; en release, ejecutar y documentar la matriz D1 en [QA Windows](../../../docs/agentes/QA-WINDOWS.md).

## Output Contract

Devolver matriz `CA-n` -> `[Trait]`, código/efecto verificado, SHA, salida de `scripts/compuerta.ps1` y, cuando aplique, estado por destino Windows 11/10 x64 (`D1`).

## References

- `scripts/compuerta.ps1`
- `tests/SICAFIN.Pruebas/Comun/BaseDePrueba.cs`
- `tests/SICAFIN.Pruebas/Comun/SesionAvalonia.cs`
- `.config/dotnet-tools.json`
- [QA Windows](../../../docs/agentes/QA-WINDOWS.md)
- [Contrato operativo de entrega SCRUM](../../references/entrega-scrum.md)
