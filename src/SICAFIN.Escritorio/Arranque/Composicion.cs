using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

[assembly: InternalsVisibleTo("SICAFIN.Pruebas")]

namespace SICAFIN.Escritorio;

/// <summary>
/// Raíz de composición manual del cliente de escritorio sin contenedor de dependencias.
///</summary>
public sealed class Composicion : IDisposable
{
    private readonly bool _aparienciaPropia;
    private int _liberada;

    /// <summary>Inicializa el canal gRPC con opciones TLS verificadas, el catálogo de pantallas y el modelo principal.</summary>
    public Composicion(
        OpcionesCanalServicio opcionesCanal,
        params Assembly[] ensambladosAdicionales)
    {
        ArgumentNullException.ThrowIfNull(opcionesCanal);
        _aparienciaPropia = true;
        ServicioApariencia? apariencia = null;
        CanalServicio? canal = null;
        try
        {
            apariencia = new ServicioApariencia();
            canal = new CanalServicio(opcionesCanal);
            var catalogo = new CatalogoPantallas(canal, ensambladosAdicionales);
            var modeloPrincipal = new MainWindowViewModel(catalogo, canal, apariencia);

            Apariencia = apariencia;
            Canal = canal;
            Catalogo = catalogo;
            ModeloPrincipal = modeloPrincipal;
        }
        catch
        {
            canal?.Dispose();
            apariencia?.Dispose();
            throw;
        }
    }

    internal Composicion(
        HttpMessageHandler manejadorHttp,
        OpcionesCanalServicio? opcionesCanal = null,
        params Assembly[] ensambladosAdicionales)
        : this(manejadorHttp, opcionesCanal, null, despachadorUi: null, reloj: null, ensambladosAdicionales)
    {
    }

    internal Composicion(
        HttpMessageHandler manejadorHttp,
        OpcionesCanalServicio? opcionesCanal,
        IServicioApariencia? apariencia,
        params Assembly[] ensambladosAdicionales)
        : this(manejadorHttp, opcionesCanal, apariencia, despachadorUi: null, reloj: null, ensambladosAdicionales)
    {
    }

    internal Composicion(
        HttpMessageHandler manejadorHttp,
        OpcionesCanalServicio? opcionesCanal,
        IServicioApariencia? apariencia,
        IDespachadorUi? despachadorUi,
        TimeProvider? reloj,
        params Assembly[] ensambladosAdicionales)
    {
        _aparienciaPropia = apariencia is null;
        IServicioApariencia? aparienciaLocal = null;
        CanalServicio? canal = null;
        try
        {
            aparienciaLocal = apariencia ?? new ServicioApariencia(rutaArchivo: null);
            canal = new CanalServicio(manejadorHttp, opcionesCanal, reloj, despachadorUi: despachadorUi);
            var catalogo = new CatalogoPantallas(canal, ensambladosAdicionales);
            var modeloPrincipal = new MainWindowViewModel(catalogo, canal, aparienciaLocal, despachadorUi, reloj);

            Apariencia = aparienciaLocal;
            Canal = canal;
            Catalogo = catalogo;
            ModeloPrincipal = modeloPrincipal;
        }
        catch
        {
            canal?.Dispose();
            if (_aparienciaPropia)
            {
                aparienciaLocal?.Dispose();
            }

            throw;
        }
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
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberada) != 0, this);
        return new MainWindow { DataContext = ModeloPrincipal };
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberada, 1) != 0)
        {
            return;
        }

        try
        {
            ModeloPrincipal.Dispose();
        }
        finally
        {
            try
            {
                Canal.Dispose();
            }
            finally
            {
                if (_aparienciaPropia)
                {
                    Apariencia.Dispose();
                }
            }
        }
    }
}
