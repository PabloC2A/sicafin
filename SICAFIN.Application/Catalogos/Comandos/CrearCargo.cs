using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearCargo(
    string Nombre,
    decimal Monto,
    string AplicaA,
    string Momento,
    string UsuarioId,
    bool EsMulta = false,
    string? Descripcion = null) : IComando<Guid>;
