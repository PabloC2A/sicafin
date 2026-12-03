using SICAFIN.Pruebas.Comun;

[assembly: AssemblyFixture(typeof(SesionAvaloniaEnsamblado))]

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Inicia la sesión de Avalonia antes de cualquier prueba del ensamblado. Avalonia toma como hilo de
/// interfaz al primer hilo que crea un <c>Dispatcher</c>; con aislamiento por ensamblado ese vínculo no
/// se reinicia, así que la sesión debe crearlo antes de que un ViewModel lo consulte desde otro hilo.
/// </summary>
public sealed class SesionAvaloniaEnsamblado : IAsyncLifetime
{
    /// <inheritdoc />
    public async ValueTask InitializeAsync() => await SesionAvalonia.Ejecutar(() => true);

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
