namespace SICAFIN.Aplicacion.Puertos.Socios;

public sealed record FiltroPadronSocios(string Busqueda, string Estado, int Pagina, int TamanoPagina);

public sealed record FilaPadronSocios(
    string SocioId,
    string PersonaId,
    string NumeroSocio,
    string TipoIdentificacion,
    string Identificacion,
    string NombreCompleto,
    string Estado,
    string FechaIngreso,
    string CorreoPrincipal,
    string TelefonoPrincipal);

public sealed record ConteoPadronSocios
{
    public int TotalRegistros { get; init; }
    public int TotalPadron { get; init; }
    public int TotalActivos { get; init; }
    public int TotalInactivosOBaja { get; init; }
    public int TotalFallecidos { get; init; }
}

public sealed record PaginaPadronSocios(IReadOnlyList<FilaPadronSocios> Socios, ConteoPadronSocios Conteo);

/// <summary>Proyección de solo lectura del padrón; no hidrata agregados ni modifica datos.</summary>
public interface IPadronSociosRepositorio
{
    Task<PaginaPadronSocios> ListarAsync(ITransaccionUnidadDeTrabajo transaccion, FiltroPadronSocios filtro, CancellationToken ct);
}
