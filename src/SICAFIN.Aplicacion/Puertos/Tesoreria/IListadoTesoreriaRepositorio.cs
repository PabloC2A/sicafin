namespace SICAFIN.Aplicacion.Puertos.Tesoreria;

public enum RecursoListadoTesoreria
{
    Entidades,
    Cuentas,
    Ordenes,
    Conciliaciones,
    Inversiones,
}

public sealed record FiltroListadoTesoreria(
    string Busqueda, string Estado, int Pagina, int TamanoPagina, string Tipo, string EntidadSfnId,
    string CuentaInstId, string Periodo);

public sealed record AccesoListadoTesoreria(bool Identificacion, bool OrdenIngreso, bool OrdenPago);

public sealed record FilaListadoTesoreria(
    string Id, string Referencia, string Nombre, string Tipo, string Estado, string Periodo,
    string Fecha, long MontoCentavos, string EntidadSfnId, string CuentaInstId, string PersonaId);

public sealed record PaginaListadoTesoreria(
    IReadOnlyList<FilaListadoTesoreria> Filas, int TotalRegistros, int Pagina);

public interface IListadoTesoreriaRepositorio
{
    Task<PaginaListadoTesoreria> ListarAsync(
        ITransaccionUnidadDeTrabajo transaccion, RecursoListadoTesoreria recurso,
        FiltroListadoTesoreria filtro, AccesoListadoTesoreria acceso, CancellationToken cancellationToken);
}
