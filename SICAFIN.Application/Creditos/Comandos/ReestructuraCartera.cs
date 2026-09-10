using SICAFIN.Application.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record SolicitarReestructura(
    Guid CreditoId,
    TipoReestructura Tipo,
    int MesesExtra,
    int MesesGracia,
    decimal? NuevaTasaAnual,
    string Motivo,
    string UsuarioId) : IComando<Guid>;

public sealed record AprobarReestructura(Guid SolicitudId, string UsuarioId) : IComando<Guid>;

public sealed record RechazarReestructura(Guid SolicitudId, string Motivo, string UsuarioId) : IComando<Guid>;

public sealed record AplicarReestructura(Guid SolicitudId, string UsuarioId) : IComando<Guid>;

public sealed record EjecutarGarante(
    Guid CreditoId, int IndiceGarante, decimal Monto, Guid MedioPagoId, string UsuarioId, Guid? TurnoId = null)
    : IComando<Guid>;

public sealed record ReasignarOficial(Guid CreditoId, Guid? NuevoOficialId, string Motivo, string UsuarioId)
    : IComando<Guid>;

public sealed record ReasignarCartera(Guid OficialOrigenId, Guid OficialDestinoId, string Motivo, string UsuarioId)
    : IComando<int>;

public sealed record RegistrarVerificacionBuro(
    Guid CreditoId, string Fuente, int? Score, string? RespuestaJson, int ScoreMinimo, string UsuarioId)
    : IComando<Guid>;
