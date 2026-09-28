using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record PagarCuota(
    Guid CreditoId,
    decimal Monto,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null,
    string? Referencia = null,
    string? Banco = null,
    bool PermitirExcedente = false) : IComando<Guid>;
