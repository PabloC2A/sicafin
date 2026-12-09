namespace SICAFIN.Escritorio.Servicios;

/// <summary>Administra la preferencia visual local del escritorio sin afectar la sesión ni los datos.</summary>
public interface IServicioApariencia : IDisposable
{
    /// <summary>Modo de apariencia activo actualmente.</summary>
    ModoApariencia Modo { get; }

    /// <summary>Aplica el tema correspondiente al modo activo y actualiza la escucha del sistema.</summary>
    void Aplicar();

    /// <summary>Cambia el modo de apariencia, lo aplica de inmediato y guarda la preferencia local.</summary>
    /// <returns>Una advertencia legible si el tema se aplicó pero falló su guardado en disco; en caso contrario <c>null</c>.</returns>
    string? EstablecerModo(ModoApariencia modo);
}
