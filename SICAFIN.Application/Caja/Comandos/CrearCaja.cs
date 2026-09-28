using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Caja.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearCaja(
    string Nombre,
    Guid SucursalId,
    string UsuarioId,
    string? Descripcion = null,
    DateOnly? VigenteDesde = null,
    DateOnly? VigenteHasta = null) : IComando<Guid>;
