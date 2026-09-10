using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Personal.Eventos;

public sealed record PersonalRegistrado(Guid PersonalId, string NombreCompleto, Guid SucursalId, bool EsOficialCredito)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
