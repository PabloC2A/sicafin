using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Seguridad.Eventos;

public sealed record UsuarioRegistrado(Guid UsuarioId, string Codigo) : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
