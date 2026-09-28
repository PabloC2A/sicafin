using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record ExonerarCargoCredito(Guid CreditoId, int Indice, string UsuarioId, string? Motivo = null) : IComando<Guid>;
