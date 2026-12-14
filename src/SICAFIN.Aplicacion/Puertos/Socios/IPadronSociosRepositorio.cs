using SICAFIN.Aplicacion.Puertos;

namespace SICAFIN.Aplicacion.Puertos.Socios;

/// <summary>Datos mínimos de un socio que se muestran en el padrón.</summary>
public sealed record FilaPadronSocios(string NumeroSocio, string Nombre, string Estado, string FechaIngreso, string Canton, string Celular);

/// <summary>Consulta paginada del padrón sin cargar el agregado ni la ficha de la persona.</summary>
public interface IPadronSociosRepositorio
{
    /// <summary>Lee los siguientes registros en orden por número de socio.</summary>
    Task<IReadOnlyList<FilaPadronSocios>> Consultar(
        ITransaccionUnidadDeTrabajo transaccion,
        string cursor,
        int limite,
        DateOnly fecha,
        CancellationToken ct = default);
}
