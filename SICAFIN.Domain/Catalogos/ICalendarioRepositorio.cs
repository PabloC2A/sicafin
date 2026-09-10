namespace SICAFIN.Domain.Catalogos;

public interface ICalendarioRepositorio
{
    Task<CalendarioLaboral?> ObtenerUnicoAsync(CancellationToken ct = default);
    Task AgregarAsync(CalendarioLaboral calendario, CancellationToken ct = default);
    void Actualizar(CalendarioLaboral calendario);
}
