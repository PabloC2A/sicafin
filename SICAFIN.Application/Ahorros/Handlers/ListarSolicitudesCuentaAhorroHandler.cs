using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class ListarSolicitudesCuentaAhorroHandler(ICuentaAhorroRepositorio cuentas)
    : IManejadorConsulta<ListarSolicitudesCuentaAhorro, IReadOnlyList<Dtos.CuentaAhorroDto>>
{
    private static readonly EstadoCuentaAhorro[] EnTramite =
        [EstadoCuentaAhorro.PendienteAprobacion, EstadoCuentaAhorro.Aprobada];

    public async Task<Resultado<IReadOnlyList<Dtos.CuentaAhorroDto>>> Handle(
        ListarSolicitudesCuentaAhorro consulta, CancellationToken ct)
    {
        EstadoCuentaAhorro[] estados = EnTramite;
        if (!string.IsNullOrWhiteSpace(consulta.Estado))
        {
            if (!Enum.TryParse<EstadoCuentaAhorro>(consulta.Estado.Trim(), ignoreCase: true, out var estado)
                || !Enum.IsDefined(estado))
                return DomainError.Invalid($"El estado '{consulta.Estado}' de la cuenta no es válido.");

            estados = [estado];
        }

        var items = await cuentas.ListarPorEstadosAsync(estados, ct);
        return items.Select(AhorrosMapper.ADto).ToList().AsReadOnly();
    }
}
