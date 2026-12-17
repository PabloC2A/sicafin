# Ciclo de Vida, Avalonia.Headless 12.2.0, Diagnóstico y Antipatrones

Namespaces principales: `Avalonia`, `Avalonia.Controls.ApplicationLifetimes`, `Avalonia.Headless`, `Avalonia.Logging`, `Avalonia.Win32.Interoperability`.

---

## 1. Arranque (`AppBuilder`) y Ciclo de Vida (`Avalonia.Controls.ApplicationLifetimes`)

### Configuración de `Program.cs` (Windows escritorio)

```csharp
using Avalonia;

public static class Program
{
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
```

- Mantener `BuildAvaloniaApp()` público y estático: es requerido por el previsualizador de IDE y facilita pruebas.

### Jerarquía de `Avalonia.Controls.ApplicationLifetimes`

| Tipo / Interfaz | Rol y eventos clave |
|---|---|
| `IApplicationLifetime` | Contrato raíz expuesto en `Application.ApplicationLifetime`. |
| `IControlledApplicationLifetime` | Extiende `IApplicationLifetime` con `Startup` (`ControlledApplicationLifetimeStartupEventArgs`, con `Args`), `Exit` (`ControlledApplicationLifetimeExitEventArgs`, con `ApplicationExitCode`) y `Shutdown(int exitCode)`. |
| `IClassicDesktopStyleApplicationLifetime` / `ClassicDesktopStyleApplicationLifetime` | Ciclo de vida estándar de escritorio Windows: `MainWindow`, `Windows`, `Args`, `ShutdownMode` (`OnMainWindowClose`, `OnLastWindowClose`, `OnExplicitShutdown`), `ShutdownRequested` (`ShutdownRequestedEventArgs` cancelable vía `e.Cancel = true`) y `TryShutdown(int)`. |
| `IActivatableLifetime` / `ActivatableLifetimeBase` | Accesible vía `TryGetFeature<IActivatableLifetime>()`: eventos `Activated` y `Deactivated` (`ActivatedEventArgs`, `ActivationKind`, `FileActivatedEventArgs`, `ProtocolActivatedEventArgs`) para reaccionar a activación/desactivación de la app o apertura de archivos/protocolos sin acoplarse a Win32. |
| `ISingleViewApplicationLifetime` / `IActivityApplicationLifetime` / `ISingleTopLevelApplicationLifetime` | Móvil/WebAssembly/interno; no aplican en SICAFIN escritorio Windows. |

### Patrón seguro de inicio y cierre ordenado en `App.axaml.cs`

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

public override void OnFrameworkInitializationCompleted()
{
    if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
    {
        desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

        desktop.ShutdownRequested += (_, e) =>
        {
            // Permite cancelar el cierre si hay una operación crítica pendiente
            if (_composicion.TieneOperacionCriticaPendiente)
                e.Cancel = true;
        };

        desktop.Exit += (_, _) =>
        {
            // Limpieza garantizada de canales gRPC, timers y ViewModels
            _composicion.Dispose();
        };

        desktop.MainWindow = new MainWindow { DataContext = _composicion.MainWindowViewModel };
    }

    base.OnFrameworkInitializationCompleted();
}
```

- Preferir `desktop.TryShutdown()` en cierres iniciados por código cuando deba respetarse `ShutdownRequested` y `Window.Closing`; reservar `desktop.Shutdown(exitCode)` para salidas inmediatas ya validadas.

---

## 2. Pruebas sin Pantalla con `Avalonia.Headless` 12.2.0 en xUnit v3

En SICAFIN usamos **`xunit.v3` 4.x** + **`Avalonia.Headless` 12.2.0** mediante `HeadlessUnitTestSession` (no `Avalonia.Headless.XUnit` — `[AvaloniaFact]`, `[AvaloniaTheory]`, `[AvaloniaTestFramework]` — que apunta a xUnit v2).

### Tipos verificados en `Avalonia.Headless 12.2.0`
`AvaloniaHeadlessPlatformOptions`, `AvaloniaTestApplicationAttribute`, `AvaloniaTestIsolationAttribute`, `AvaloniaTestIsolationLevel`, `HeadlessUnitTestSession`, `HeadlessWindowExtensions`, `HeadlessRenderTimer`, `IHeadlessTouchPointer`.

### Sesión compartida por ensamblado (patrón obligatorio)

```csharp
using Avalonia;
using Avalonia.Headless;

public sealed class AppPrueba : Application
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<AppPrueba>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = true,
            });
}

public static class SesionUiPrueba
{
    private static readonly HeadlessUnitTestSession Sesion =
        HeadlessUnitTestSession.StartNew(typeof(AppPrueba));

    public static Task EjecutarAsync(Func<Task> accion, CancellationToken ct) =>
        Sesion.Dispatch(accion, ct);
}
```

### Interacción de teclado, ratón y cola de despacho en pruebas

`HeadlessWindowExtensions` permite simular entrada real sin abrir ventanas del SO:

```csharp
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;

await SesionUiPrueba.EjecutarAsync(async () =>
{
    var ventana = new Window { Width = 900, Height = 600, Content = new MovimientosView { DataContext = vm } };
    ventana.Show();
    try
    {
        // Forzar procesamiento pendiente de layout y bindings
        Dispatcher.UIThread.RunJobs();

        // Simular atajo F5 en la ventana
        ventana.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        ventana.KeyReleaseQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        await vm.CargarCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.NotEmpty(vm.Filas);
    }
    finally
    {
        ventana.Close();
        Dispatcher.UIThread.RunJobs();
    }
}, TestContext.Current.CancellationToken);
```

Métodos clave de `HeadlessWindowExtensions`:
- Teclado: `KeyPressQwerty`, `KeyReleaseQwerty`, `KeyTextInput`.
- Puntero: `MouseDown`, `MouseMove`, `MouseUp`, `MouseWheel`.
- Renderizado (si `UseHeadlessDrawing = false` con Skia): `CaptureRenderedFrame()`.

---

## 3. Diagnóstico, Opciones de Plataforma y Registro (`Avalonia` / `Avalonia.Logging`)

- En desarrollo, `.LogToTrace(LogEventLevel.Warning, LogArea.Binding, LogArea.Layout)` (o `LoggingExtensions.LogToTraceAreaVerbosity` para filtrar verbosidad por área) expone rápidamente errores de enlace o ciclos de layout; `Avalonia.Controls.Diagnostics.ToolTipDiagnostics` permite inspeccionar información diagnóstica de `ToolTip`.
- Opciones configurables en `AppBuilder`: `.With(new SkiaOptions { ... })`, `.With(new Win32PlatformOptions { ... })`, `SystemFontAppBuilderExtension` y `IOptionalFeatureProvider` / `OptionalFeatureProviderExtensions` para consultar capacidades opcionales de plataforma sin acoplarse a tipos internos.
- Excepciones de renderizado a conocer en escenarios de pérdida de GPU/RDP en Windows: `RenderTargetCorruptedException` y `RenderTargetNotReadyException` (namespace `Avalonia`).
- Evitar dejar `AvaloniaUI.DiagnosticsSupport` / `DeveloperToolsExtensions` / `HotReload` habilitados en compilaciones `Release` de producción.
- Revisar advertencias `AVLN*` del compilador XAML como errores (`dotnet build -warnaserror`): detectan `x:DataType` faltantes, propiedades inexistentes y rutas de binding rotas antes de ejecutar.

---

## 4. Antipatrones Críticos a Evitar

1. **Meter `DataGrid` o `ListBox` dentro de `<ScrollViewer>` o fila `Auto` de `Grid`**: le da altura infinita, destruye la virtualización y congela la UI con listas grandes.
2. **Olvidar `x:DataType` en `DataTemplate`**: el binding dentro de la plantilla cae a reflexión o falla con `AvaloniaUseCompiledBindingsByDefault=true`.
3. **Usar APIs eliminadas o inactivas de Avalonia 11**: `OpenFileDialog`/`SaveFileDialog` (`Avalonia.Dialogs` — usar `TopLevel.StorageProvider`), `DataFormats`/`DataObject` (`Avalonia.Input` — ya no hacen nada en Avalonia 12; usar `DataFormat<T>` + `DataTransfer`/`DataTransferItem`) y `new Binding(...)` en C# (preferir `CompiledBinding` o `ReflectionBinding`).
4. **Importar paquetes comerciales de Avalonia Accelerate sin aprobación (`DEC-88`)**: `Avalonia.Controls.PdfViewer`, `Avalonia.Controls.TreeDataGrid`, `Avalonia.Controls.RichTextEditor`, `Avalonia.Controls.Documents` (FlowDocument/Serializers), `Avalonia.Controls.MediaPlayer`, `Avalonia.Controls.WebView`, `Avalonia.Controls.Markdown`, `Avalonia.Controls.VirtualKeyboard` y `Avalonia.Controls.OAuth2*` no se usan en SICAFIN. En el caso de `Avalonia.Controls.Charts`, registrar licencia y versión en `docs/LICENCIAS_TERCEROS.md` y `Directory.Packages.props` antes de referenciarlo.
5. **Bloquear el hilo UI con `.Result` / `.Wait()`**: provoca *deadlocks* en llamadas gRPC o `StorageProvider`.
6. **Usar `SetValue` dentro de un control personalizado donde corresponde `SetCurrentValue`**: sobrescribe el `{Binding}` o `Style` configurado por quien consume el control.
7. **No limpiar suscripciones en `OnDetachedFromVisualTree`**: causa fugas de memoria al navegar entre pantallas.
8. **Crear una nueva `HeadlessUnitTestSession` por cada `[Fact]`**: inestabiliza el hilo UI y multiplica el tiempo de ejecución; compartir una sola sesión por proceso/ensamblado.
