---
name: sicafin-frontend-avalonia
description: "Trigger: Avalonia, FluentAvalonia, axaml, ViewModel, IPantalla, CanalServicio, escritorio, UI. Construye pantallas MVVM desacopladas en SICAFIN.Escritorio."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Activar al crear pantallas o ViewModels en `src/SICAFIN.Escritorio/` (`Avalonia 12` / `FluentAvalonia` / `CommunityToolkit.Mvvm`). Excluir dominio, datos y generación de reportes.

## Hard Rules

- Desacoplamiento (`DEC-78`): referenciar solo `SICAFIN.Contratos` y paquetes UI/gRPC; prohibido `Dominio`, `Datos`, `Reportes`, `Dapper`, `Sqlite`, `QuestPDF` o `ClosedXML`.
- Sin bloqueo por maquetas (`DEC-78`): implementar directo desde la ficha con tema estándar `FluentAvaloniaUI`, cuidando accesibilidad de ventanilla (orden lógico de tabulación/teclado, foco visible, contraste y mensajes claros).
- `.axaml` declarativas (`x:DataType`, enlaces compilados); `.axaml.cs` solo `InitializeComponent()`. ViewModels: `ObservableObject` (`[ObservableProperty]` partial, `[RelayCommand]`) + `IPantalla`.
- Consumir gRPC vía `CanalServicio` (TLS `5443`, pinning SPKI, `sicafin-sesion`), `EjecutarComandoEscritura` (`Guid.CreateVersion7()`) y bloqueo en `VerificacionPendiente`; redirigir ante `E-SEG-SESION`.
- Despachar cambios UI en `Dispatcher.UIThread.CheckAccess()` / `Post` sin bloquear ni partir estado; liberar vía `Composicion.Dispose()` -> `MainWindowViewModel.Dispose()`.
- Dinero/tasas en `long` sin redondeo ni `float`/`double`; PDFs/Excel desde servidor; textos en español ecuatoriano activo (`§29`, `DEC-43`).

## Decision Gates

| Situación | Acción |
|---|---|
| Falta mensaje `.proto` | Pedir extensión al `arquitecto` en `SICAFIN.Contratos` |
| Vacío o contradicción en ficha UI | Reportar mediante `ajuste-diseno` sin inventar reglas |
| Evento desde hilo secundario | Comprobar no liberado y usar `Dispatcher.UIThread.Post` |
| Estado `VerificacionPendiente` | Bloquear captura hasta `VerificarComandoPendiente` |

## Execution Steps

1. Leer `CA-n` en `<PLAN>/07_especificaciones_ia/unidades/<UNIDAD>.md` y `SICAFIN.Contratos`.
2. Crear `Pantalla<Modulo>.axaml(.cs)` y `ViewModel` (`IPantalla`) respetando `crea`/`extiende` y accesibilidad de ventanilla.

Good: `Dispatcher.UIThread.Post(() => { if (Volatile.Read(ref _liberado) == 0) Estado = x; });`
Bad: `var r = _canal.Cliente<Srv>().EnviarAsync(...).Result;`

3. Probar con `SesionAvalonia`, `dotnet build -warnaserror`, `Categoria=Arquitectura` y revisar matriz `D1` en [QA Windows](../../../docs/agentes/QA-WINDOWS.md) cuando aplique.

## Output Contract

Devolver `.axaml`/ViewModels integrados, verificación de referencias, `Dispose()`, accesibilidad comprobada y salida `SesionAvalonia`.

## References

- `src/SICAFIN.Escritorio/Servicios/CanalServicio.cs`
- `src/SICAFIN.Escritorio/Composicion.cs`
- `src/SICAFIN.Escritorio/MainWindowViewModel.cs`
- `.github/instructions/frontend-avalonia.instructions.md`
- [QA Windows](../../../docs/agentes/QA-WINDOWS.md)
- [Contrato operativo de entrega SCRUM](../../references/entrega-scrum.md)
