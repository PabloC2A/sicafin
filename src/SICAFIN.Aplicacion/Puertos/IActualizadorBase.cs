using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>
/// Puerto para consultar la versión física y aplicar migraciones incrementales de <c>sqlite/</c>
/// fijando <c>PRAGMA user_version</c>.
/// </summary>
public interface IActualizadorBase
{
    /// <summary>Lee <c>PRAGMA user_version</c> de la base activa.</summary>
    Task<int> ObtenerVersionActual(CancellationToken ct = default);

    /// <summary>Aplica en orden las migraciones pendientes hasta <paramref name="versionObjetivo"/>.</summary>
    Task<Resultado<bool>> AplicarMigraciones(int versionObjetivo, CancellationToken ct = default);
}
