using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record SubordinarSucursal(Guid SucursalId, Guid? PadreId, string UsuarioId) : IComando<Guid>;
