using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record RegistrarPausaMora(Guid CreditoId, DateOnly Desde, DateOnly Hasta, string Motivo, string UsuarioId) : IComando<Guid>;
