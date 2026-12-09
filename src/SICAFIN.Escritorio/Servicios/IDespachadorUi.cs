using Avalonia.Threading;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>
/// Puerto de despacho al hilo de interfaz de usuario que permite desacoplar los ViewModels del
/// bucle gráfico de Avalonia y ejecutar pruebas de lógica en paralelo.
/// </summary>
internal interface IDespachadorUi
{
    /// <summary>Ejecuta la acción en el hilo de interfaz o de forma directa según la implementación.</summary>
    void Ejecutar(Action accion);
}

/// <summary>Implementación de producción que despacha hacia <see cref="Dispatcher.UIThread"/>.</summary>
internal sealed class DespachadorAvalonia : IDespachadorUi
{
    public static DespachadorAvalonia Instancia { get; } = new();

    private DespachadorAvalonia()
    {
    }

    public void Ejecutar(Action accion)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (Dispatcher.UIThread.CheckAccess())
        {
            accion();
            return;
        }

        Dispatcher.UIThread.Post(accion);
    }
}

/// <summary>Implementación síncrona inmediata para pruebas de ViewModels sin sesión gráfica.</summary>
internal sealed class DespachadorInmediato : IDespachadorUi
{
    public static DespachadorInmediato Instancia { get; } = new();

    private DespachadorInmediato()
    {
    }

    public void Ejecutar(Action accion)
    {
        ArgumentNullException.ThrowIfNull(accion);
        accion();
    }
}
