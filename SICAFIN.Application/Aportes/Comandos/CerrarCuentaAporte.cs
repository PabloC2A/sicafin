using SICAFIN.Application.Common;

namespace SICAFIN.Application.Aportes.Comandos;

public sealed record CerrarCuentaAporte(
    Guid CuentaId,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null) : IComando<Guid>;
