using SICAFIN.Aplicacion.Puertos;

namespace SICAFIN.Aplicacion.Puertos.Reportes;

/// <summary>Un indicador institucional calculado en la base de datos.</summary>
public sealed record IndicadorTableroAgregado(string Clave, string Etiqueta, long Valor, string Unidad);
public sealed record PuntoTableroAgregado(string Etiqueta, long Valor, long ValorSecundario = 0, long ValorTerciario = 0, long Cantidad = 0, string Categoria = "");
public sealed record SerieTableroAgregada(string Clave, string Titulo, string Tipo, string Unidad, IReadOnlyList<PuntoTableroAgregado> Puntos);
public sealed record FilaRankingAgregada(int Posicion, string Nombre, long MontoCentavos)
{
    public FilaRankingAgregada() : this(0, string.Empty, 0)
    {
    }
}
public sealed record TramoMoraAgregado(string Rango, long Creditos, long MontoCentavos, int PorcentajeBps, string Severidad)
{
    public TramoMoraAgregado() : this(string.Empty, 0, 0, 0, string.Empty)
    {
    }
}

/// <summary>Proyección acotada de un bloque obtenida con agregados SQL.</summary>
public sealed record TableroBloqueAgregado(
    IReadOnlyList<IndicadorTableroAgregado> Indicadores,
    IReadOnlyList<SerieTableroAgregada> Series,
    IReadOnlyList<FilaRankingAgregada> Ranking,
    IReadOnlyList<TramoMoraAgregado> TramosMora);

/// <summary>Consulta agregada del tablero. No expone filas financieras individuales.</summary>
public interface ITableroIndicadoresRepositorio
{
    Task<bool> UsuarioActivo(ITransaccionUnidadDeTrabajo tx, Guid usuarioId, CancellationToken ct = default);

    Task<TableroBloqueAgregado> ConsultarBloque(
        ITransaccionUnidadDeTrabajo tx,
        string bloque,
        Guid usuarioId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);
}
