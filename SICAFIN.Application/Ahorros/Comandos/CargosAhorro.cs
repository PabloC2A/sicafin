using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record AplicarCargoAhorro(Guid CuentaId, decimal Monto, string UsuarioId, string? Concepto = null)
    : IComando<Guid>;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record CapitalizarInteresConRetencion(Guid CuentaId, int Dias, string UsuarioId)
    : IComando<decimal>;
