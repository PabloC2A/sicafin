using SICAFIN.Application.Common;

namespace SICAFIN.Application.Caja.Comandos;

public sealed record DesactivarCaja(Guid CajaId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
