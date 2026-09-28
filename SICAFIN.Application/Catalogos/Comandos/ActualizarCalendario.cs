using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ActualizarCalendario(
    bool Lunes,
    bool Martes,
    bool Miercoles,
    bool Jueves,
    bool Viernes,
    bool Sabado,
    bool Domingo,
    bool TrasladaVencimiento,
    string UsuarioId) : IComando<Guid>;
