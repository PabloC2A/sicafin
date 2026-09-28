using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record DefinirPropiedadServicio(
    Guid ServicioId,
    string Clave,
    string Valor,
    bool EsSecreto,
    string UsuarioId) : IComando<Guid>;
