using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Seguridad.Eventos;

public sealed record UsuarioBloqueado(Guid UsuarioId, string Codigo, string Motivo) : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
