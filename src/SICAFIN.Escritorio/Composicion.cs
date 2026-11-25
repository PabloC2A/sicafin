using System.Reflection;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

/// <summary>
/// Composición manual del cliente de escritorio sin contenedor de dependencias
/// (U-01 CA-12, ADR-037).
/// </summary>
public sealed class Composicion : IDisposable
{
    private bool _liberada;

    /// <summary>Inicializa el canal gRPC, el catálogo de pantallas y el modelo principal.</summary>
    public Composicion(
        OpcionesCanalServicio? opcionesCanal = null,
        HttpMessageHandler? manejadorHttp = null,
        params Assembly[] ensambladosAdicionales)
    {
        Canal = new CanalServicio(opcionesCanal, manejadorHttp: manejadorHttp);
        Catalogo = new CatalogoPantallas(Canal, ensambladosAdicionales);
        ModeloPrincipal = new MainWindowViewModel(Catalogo, Canal);
    }

    /// <summary>Canal gRPC único hacia <c>SICAFIN.Servicio</c>.</summary>
    public CanalServicio Canal { get; }

    /// <summary>Catálogo de pantallas descubiertas por reflexión.</summary>
    public CatalogoPantallas Catalogo { get; }

    /// <summary>Modelo de vista de la ventana principal.</summary>
    public MainWindowViewModel ModeloPrincipal { get; }

    /// <summary>Crea la ventana principal conectada al modelo compuesto.</summary>
    public MainWindow CrearVentanaPrincipal()
    {
        ObjectDisposedException.ThrowIf(_liberada, this);
        return new MainWindow { DataContext = ModeloPrincipal };
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_liberada)
        {
            return;
        }

        Canal.Dispose();
        _liberada = true;
    }
}
