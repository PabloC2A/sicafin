using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record AprobarCredito(Guid CreditoId, string UsuarioId) : IComando<Guid>;
