using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record CapitalizarInteres(Guid CuentaId, string UsuarioId) : IComando<Guid>;
