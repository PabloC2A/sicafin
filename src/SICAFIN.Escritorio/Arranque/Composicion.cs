using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

[assembly: InternalsVisibleTo("SICAFIN.Pruebas")]

namespace SICAFIN.Escritorio;

/// <summary>
/// Composición manual del cliente de escritorio sin contenedor de dependencias
/// (U-01 CA-12, ADR-037).
/// </summary>
public sealed class Composicion : IDisposable
{
    private bool _liberada;

    /// <summary>Inicializa el canal gRPC con opciones TLS verificadas, el catálogo de pantallas y el modelo principal.</summary>
    public Composicion(
        OpcionesCanalServicio opcionesCanal,
        params Assembly[] ensambladosAdicionales)
    {
        ArgumentNullException.ThrowIfNull(opcionesCanal);
        Apariencia = new ServicioApariencia();
        Canal = new CanalServicio(opcionesCanal);
        Catalogo = new CatalogoPantallas(Canal, ensambladosAdicionales);
        ModeloPrincipal = new MainWindowViewModel(Catalogo, Canal, Apariencia);
    }

    internal Composicion(
        HttpMessageHandler manejadorHttp,
        OpcionesCanalServicio? opcionesCanal = null,
        params Assembly[] ensambladosAdicionales)
        : this(manejadorHttp, opcionesCanal, null, ensambladosAdicionales)
    {
    }

    internal Composicion(
        HttpMessageHandler manejadorHttp,
        OpcionesCanalServicio? opcionesCanal,
        IServicioApariencia? apariencia,
        params Assembly[] ensambladosAdicionales)
    {
        Apariencia = apariencia ?? new ServicioApariencia(rutaArchivo: null);
        Canal = new CanalServicio(manejadorHttp, opcionesCanal);
        Catalogo = new CatalogoPantallas(Canal, ensambladosAdicionales);
        ModeloPrincipal = new MainWindowViewModel(Catalogo, Canal, Apariencia);
    }

    /// <summary>Carga la configuración desde <c>escritorio.json</c> y construye la composición del escritorio.</summary>
    public static Composicion CrearDesdeConfiguracion(
        string? rutaArchivo = null,
        params Assembly[] ensambladosAdicionales) =>
        new(OpcionesCanalServicio.CargarDesdeArchivo(rutaArchivo), ensambladosAdicionales);

    /// <summary>Preferencia local de apariencia (claro, oscuro o del sistema).</summary>
    public IServicioApariencia Apariencia { get; }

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

        ModeloPrincipal.Dispose();
        Canal.Dispose();
        Apariencia.Dispose();
        _liberada = true;
    }
}
