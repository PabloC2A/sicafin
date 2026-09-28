using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record RechazarCredito(Guid CreditoId, string Motivo, string UsuarioId) : IComando<Guid>;
