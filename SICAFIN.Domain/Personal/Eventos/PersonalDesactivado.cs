using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Personal.Eventos;

public sealed record PersonalDesactivado(Guid PersonalId, string NombreCompleto, string? Motivo)
    : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
