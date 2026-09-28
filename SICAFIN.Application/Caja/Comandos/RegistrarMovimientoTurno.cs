using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Caja.Comandos;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record RegistrarMovimientoTurno(
    Guid TurnoId,
    string Tipo,
    decimal Monto,
    string UsuarioId,
    string? Descripcion = null) : IComando<Guid>;
