using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearMedioPago(string Nombre, bool EsEfectivo, string UsuarioId, int Orden = 0, string? Descripcion = null) : IComando<Guid>;
