using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Base de las pruebas que usan la base de la caja. Cada prueba recibe su propia
/// copia de una plantilla inicializada una vez por ejecución desde el esquema y semilla
/// embebidos (<c>schema.sql</c> + <c>semilla.sql</c>); ninguna prueba escribe en la plantilla.
/// xUnit crea una instancia por prueba, así que las conexiones nunca se comparten entre hilos.
/// </summary>
public abstract class BaseDePrueba : IDisposable
{
    private readonly List<SqliteConnection> _conexiones = [];
    private bool _liberada;

    /// <summary>Copia la base entregada a una carpeta temporal propia de la prueba.</summary>
    protected BaseDePrueba()
    {
        CarpetaTemporal = Path.Combine(Path.GetTempPath(), "sicafin-pruebas", Guid.CreateVersion7().ToString("N"));
        Directory.CreateDirectory(CarpetaTemporal);
        RutaBase = Path.Combine(CarpetaTemporal, "caja.db");
        File.Copy(RutasRepositorio.BaseEntregada, RutaBase);
    }

    /// <summary>Carpeta temporal exclusiva de esta prueba.</summary>
    protected string CarpetaTemporal { get; }

    /// <summary>Ruta de la copia de trabajo de la base.</summary>
    protected string RutaBase { get; }

    /// <summary>Sesión que devuelve <c>ctx_sesion()</c> en las conexiones de esta prueba.</summary>
    protected Guid? SesionDePrueba { get; set; }

    /// <summary>
    /// Abre una conexión a la copia sin cifrar mediante la opción interna de pruebas de
    /// <see cref="FabricaConexiones"/>: mismos pragmas de <c>00_pragmas.sql</c> y
    /// mismas funciones <c>sha256()</c> y <c>ctx_sesion()</c> que en producción. La conexión se
    /// cierra al terminar la prueba.
    /// </summary>
    protected SqliteConnection AbrirConexion()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => SesionDePrueba);
        var conexion = fabrica.AbrirSinVerificar();
        _conexiones.Add(conexion);
        return conexion;
    }

    /// <summary>Usa la sesión del servicio en la copia aislada y comprueba el arranque antes de operar.</summary>
    protected FabricaConexiones CrearFabricaOperativaConSesionActual()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    /// <summary>Huella SHA-256 de un archivo, para comprobar que la base entregada no cambia.</summary>
    protected static string Huella(string ruta)
    {
        using var flujo = File.OpenRead(ruta);
        return Convert.ToHexString(SHA256.HashData(flujo));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Cierra las conexiones y borra la carpeta temporal.</summary>
    protected virtual void Dispose(bool liberando)
    {
        if (_liberada)
        {
            return;
        }

        if (liberando)
        {
            foreach (var conexion in _conexiones)
            {
                conexion.Dispose();
            }

            try
            {
                Directory.Delete(CarpetaTemporal, recursive: true);
            }
            catch (IOException)
            {
                // Un archivo WAL aún retenido no debe tumbar la prueba; la carpeta es temporal.
            }
        }

        _liberada = true;
    }
}

/// <summary>Rutas del repositorio que usan las pruebas.</summary>
public static class RutasRepositorio
{
    private static readonly Lazy<string> _raiz = new(BuscarRaiz);
    private static readonly Lazy<string> _basePlantilla = new(CrearBasePlantilla);

    /// <summary>Raíz del repositorio (carpeta que contiene <c>SICAFIN.slnx</c>).</summary>
    public static string Raiz => _raiz.Value;

    /// <summary>Plantilla construida una vez por ejecución desde el único esquema y semilla embebidos.</summary>
    public static string BaseEntregada => _basePlantilla.Value;

    /// <summary>Inventario de licencias de terceros.</summary>
    public static string InventarioLicencias => Path.Combine(Raiz, "docs", "LICENCIAS_TERCEROS.md");

    /// <summary>Une segmentos a la raíz del repositorio.</summary>
    public static string Ruta(params string[] segmentos) => Path.Combine([Raiz, .. segmentos]);

    private static string CrearBasePlantilla()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "sicafin-pruebas", "plantilla");
        Directory.CreateDirectory(carpeta);
        var ruta = Path.Combine(carpeta, $"caja-v{FabricaConexiones.VersionEsquemaActual}-{Environment.ProcessId}.db");
        if (File.Exists(ruta))
        {
            File.Delete(ruta);
        }

        FabricaConexiones.CrearBaseSinCifrarParaPruebas(ruta);
        return ruta;
    }

    private static string BuscarRaiz()
    {
        for (var carpeta = new DirectoryInfo(AppContext.BaseDirectory); carpeta is not null; carpeta = carpeta.Parent)
        {
            if (File.Exists(Path.Combine(carpeta.FullName, "SICAFIN.slnx")))
            {
                return carpeta.FullName;
            }
        }

        throw new InvalidOperationException("No se encontró la raíz del repositorio (SICAFIN.slnx).");
    }
}
