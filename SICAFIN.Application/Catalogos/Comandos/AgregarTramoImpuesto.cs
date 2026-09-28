using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record AgregarTramoImpuesto(
    Guid GrupoId,
    string Nombre,
    decimal Porcentaje,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    string CuentaDebeCodigo,
    string CuentaHaberCodigo,
    string UsuarioId) : IComando<Guid>;
