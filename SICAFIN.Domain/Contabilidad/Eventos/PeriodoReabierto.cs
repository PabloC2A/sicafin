using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad.Eventos;

public sealed record PeriodoReabierto(Guid PeriodoId, int Anio, int Mes, string ReabiertoPor) : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
