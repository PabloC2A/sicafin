using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record CrearMapeoMedioPago(
    Guid MedioPagoId,
    string CuentaCodigo,
    string UsuarioId) : IComando<Guid>;
