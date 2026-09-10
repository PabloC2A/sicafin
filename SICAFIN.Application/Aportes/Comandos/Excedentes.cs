using SICAFIN.Application.Common;

namespace SICAFIN.Application.Aportes.Comandos;

public sealed record DistribuirExcedentes(int Ejercicio, decimal MontoTotal, string UsuarioId)
    : IComando<int>;

public sealed record PagarDividendo(
    Guid CuentaId, Guid MedioPagoId, string UsuarioId, Guid? TurnoId = null)
    : IComando<decimal>;
