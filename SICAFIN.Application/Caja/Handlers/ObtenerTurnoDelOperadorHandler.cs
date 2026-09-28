using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class ObtenerTurnoDelOperadorHandler(ITurnoCajaRepositorio turnos, IUsuarioActual usuarioActual)
    : IManejadorConsulta<ObtenerTurnoDelOperador, Dtos.TurnoCajaDto?>
{
    public async Task<Resultado<Dtos.TurnoCajaDto?>> Handle(ObtenerTurnoDelOperador consulta, CancellationToken ct)
    {
        var abiertos = await turnos.ListarAsync(soloAbiertos: true, ct: ct);
        var propio = abiertos.FirstOrDefault(t => t.PerteneceA(usuarioActual.Codigo));
        return Resultado<Dtos.TurnoCajaDto?>.Exitoso(propio is null ? null : CajaMapper.ADto(propio));
    }
}
