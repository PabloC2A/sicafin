---
applyTo: "src/SICAFIN.Escritorio/**"
---

# Estándares Frontend Avalonia / FluentAvalonia — SICAFIN

Complementa `AGENTS.md` y sigue `.agents/skills/sicafin-frontend-avalonia/SKILL.md` (y `.agents/skills/sicafin-implementacion/SKILL.md`) para todo archivo bajo `src/SICAFIN.Escritorio/`.

## Desacoplamiento y contratos (`DEC-78`)
- **Referencias permitidas:** solo `SICAFIN.Contratos`, `Avalonia`, `Avalonia.Desktop`, `Avalonia.Fonts.Inter`, `Avalonia.Controls.DataGrid`, `Material.Icons.Avalonia`, `FluentAvaloniaUI`, `CommunityToolkit.Mvvm` y `Grpc.Net.Client`.
- **Prohibido:** referenciar `SICAFIN.Infraestructura.Reportes`, `SICAFIN.Infraestructura.Datos`, `SICAFIN.Dominio`, `SICAFIN.Aplicacion`, `Dapper`, `Microsoft.Data.Sqlite`, `QuestPDF` o `ClosedXML`.
- **Sin bloqueo por maquetas:** implementar pantallas directamente desde `<PLAN>/07_especificaciones_ia/unidades/` con el tema y controles estándar de `FluentAvaloniaUI`.

## MVVM, gRPC y presentación
- **Separación estricta (`ADR-037`):** `.axaml` solo declara `Binding` y comandos; `.axaml.cs` solo `InitializeComponent()` y enlace mínimo de vista; ViewModels (`Pantalla<Modulo>ViewModel`) heredan de `ObservableObject` e implementan `IPantalla`.
- **Canal único (`ADR-032`):** invocar el servidor mediante `CanalServicio` (gRPC/TLS puerto `5443`, pinning CA interna y encabezado `sicafin-sesion`). Ante `E-SEG-SESION` o `E-SEG-SESION-VENCIDA`, redirigir al inicio de sesión.
- **Reportes y dinero:** solicitar PDFs y Excel al servidor por gRPC; transportar centavos y tasas en `long` sin cálculos de redondeo ni aritmética `float`/`double` en UI. Preservar `DEC-43` (la persona confirma cada acción).
