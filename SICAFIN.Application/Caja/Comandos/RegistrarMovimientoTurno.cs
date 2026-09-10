using SICAFIN.Application.Common;

namespace SICAFIN.Application.Caja.Comandos;

public sealed record RegistrarMovimientoTurno(
    Guid TurnoId,
    string Tipo,
    decimal Monto,
    string UsuarioId,
    string? Descripcion = null) : IComando<Guid>;
