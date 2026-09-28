using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record DepositarAhorro(
    Guid CuentaId,
    decimal Monto,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null,
    string? Referencia = null,
    string? Banco = null) : IComando<Guid>;
