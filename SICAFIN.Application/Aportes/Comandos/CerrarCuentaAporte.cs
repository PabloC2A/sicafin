using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Aportes.Comandos;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record CerrarCuentaAporte(
    Guid CuentaId,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null) : IComando<Guid>;
