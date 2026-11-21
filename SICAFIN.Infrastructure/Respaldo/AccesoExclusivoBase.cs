namespace SICAFIN.Infrastructure.Respaldo;

/// <summary>Conserva la exclusión de la base desde antes de recuperar hasta el cierre de Desktop.</summary>
public sealed class AccesoExclusivoBase : IDisposable
{
    private readonly FileStream _archivo;
    private readonly string _ruta;

    private AccesoExclusivoBase(string ruta, FileStream archivo)
    {
        _ruta = ruta;
        _archivo = archivo;
    }

    public static AccesoExclusivoBase Adquirir(string rutaBase)
    {
        var ruta = Path.GetFullPath(rutaBase);
        var archivo = new FileStream(ruta + ".instancia.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        return new AccesoExclusivoBase(ruta, archivo);
    }

    internal bool Protege(string rutaBase) => !_archivo.SafeFileHandle.IsClosed &&
        string.Equals(_ruta, Path.GetFullPath(rutaBase),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    public void Dispose() => _archivo.Dispose();
}
