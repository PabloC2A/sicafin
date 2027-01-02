namespace SICAFIN.Aplicacion.Puertos.Ahorro;

public sealed record FiltroListadoCuentasAhorro(string Busqueda, string Estado, int Pagina, int TamanoPagina, bool BuscarIdentificacion = false);

public sealed record ResumenCuentaAhorroListado(
    string CuentaAhorroId, string SocioId, string NumeroCuenta, string TitularNombre,
    string TipoIdentificacion, string IdentificacionEnmascarada, string ProductoCodigo, string ProductoNombre,
    long SaldoContableCentavos, long SaldoBloqueadoCentavos, long SaldoDisponibleCentavos,
    string Estado, string FechaApertura);

public sealed record PaginaCuentasAhorro(IReadOnlyList<ResumenCuentaAhorroListado> Cuentas,
    long TotalRegistros, int Pagina, int TamanoPagina);

/// <summary>Consulta de solo lectura del padrón de cuentas de ahorro.</summary>
public interface IListadoCuentasAhorroRepositorio
{
    Task<PaginaCuentasAhorro> ListarAsync(ITransaccionUnidadDeTrabajo tx, FiltroListadoCuentasAhorro filtro, CancellationToken ct);
}
