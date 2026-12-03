using Avalonia;
using Avalonia.Headless;
using SICAFIN.Escritorio;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Sesión única de Avalonia sin pantalla para probar las vistas del escritorio. Avalonia admite
/// una sola aplicación por proceso: todas las pruebas de vistas comparten esta sesión.
/// </summary>
public static class SesionAvalonia
{
    private static readonly Lazy<HeadlessUnitTestSession> _sesion =
        new(() => HeadlessUnitTestSession.StartNew(typeof(SesionAvalonia), AvaloniaTestIsolationLevel.PerAssembly), LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Ejecuta <paramref name="accion"/> en el hilo de interfaz de la sesión.</summary>
    public static Task<T> Ejecutar<T>(Func<T> accion) =>
        _sesion.Value.Dispatch(accion, TestContext.Current.CancellationToken);

    /// <summary>Ejecuta y espera <paramref name="accion"/> en el hilo de interfaz de la sesión.</summary>
    public static Task EjecutarAsync(Func<Task> accion) =>
        _sesion.Value.Dispatch<bool>(async () =>
        {
            await accion();
            return true;
        }, TestContext.Current.CancellationToken);

    /// <summary>Configuración que usa <see cref="HeadlessUnitTestSession"/>: la aplicación real con plataforma sin pantalla.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
