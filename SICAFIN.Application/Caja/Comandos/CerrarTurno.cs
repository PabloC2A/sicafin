using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Caja.Comandos;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record CerrarTurno(Guid TurnoId, decimal SaldoConteo, string UsuarioId) : IComando<Guid>
{
    public decimal? SaldoSistemaRevisado { get; init; }
}
