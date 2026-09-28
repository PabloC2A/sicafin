using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.CreditosDesembolsar)]
public sealed record DesembolsarCredito(
    Guid CreditoId,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null) : IComando<Guid>;
