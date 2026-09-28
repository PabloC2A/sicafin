using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Caja.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record DesactivarCaja(Guid CajaId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
