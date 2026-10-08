using SICAFIN.Application.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.CreditosSolicitar)]
public sealed record SolicitarReestructura(
    Guid CreditoId,
    TipoReestructura Tipo,
    int MesesExtra,
    int MesesGracia,
    decimal? NuevaTasaAnual,
    string Motivo,
    string UsuarioId,
    DateOnly? Desde = null,
    bool RecalcularInteres = true) : IComando<Guid>;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record AprobarReestructura(Guid SolicitudId, string UsuarioId) : IComando<Guid>;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record RechazarReestructura(Guid SolicitudId, string Motivo, string UsuarioId) : IComando<Guid>;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record AplicarReestructura(Guid SolicitudId, string UsuarioId) : IComando<Guid>;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record EjecutarGarante(
    Guid CreditoId, int IndiceGarante, decimal Monto, Guid MedioPagoId, string UsuarioId, Guid? TurnoId = null)
    : IComando<Guid>;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record ReasignarOficial(Guid CreditoId, Guid? NuevoOficialId, string Motivo, string UsuarioId)
    : IComando<Guid>;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record ReasignarCartera(Guid OficialOrigenId, Guid OficialDestinoId, string Motivo, string UsuarioId)
    : IComando<int>;

[RequierePermiso(Permisos.CreditosSolicitar)]
public sealed record RegistrarVerificacionBuro(
    Guid CreditoId, string Fuente, int? Score, string? RespuestaJson, int ScoreMinimo, string UsuarioId)
    : IComando<Guid>;
