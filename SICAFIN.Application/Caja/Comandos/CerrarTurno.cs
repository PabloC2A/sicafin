using SICAFIN.Application.Common;

namespace SICAFIN.Application.Caja.Comandos;

public sealed record CerrarTurno(Guid TurnoId, decimal SaldoConteo, string UsuarioId) : IComando<Guid>;
