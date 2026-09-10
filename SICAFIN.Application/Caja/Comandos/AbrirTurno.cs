using SICAFIN.Application.Common;

namespace SICAFIN.Application.Caja.Comandos;

public sealed record AbrirTurno(Guid CajaId, Guid PersonalId, decimal SaldoInicial, string UsuarioId) : IComando<Guid>;
