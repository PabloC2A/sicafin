using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record QuitarPropiedadServicio(Guid ServicioId, string Clave, string UsuarioId) : IComando<Guid>;
