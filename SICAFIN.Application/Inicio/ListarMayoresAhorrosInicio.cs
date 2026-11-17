using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Inicio;

[RequierePermiso(Permisos.InicioMayoresAhorros)]
public sealed record ListarMayoresAhorrosInicio : IConsulta<IReadOnlyList<MayorAhorroInicioDto>>;

public sealed record MayorAhorroInicioDto(string Nombre, decimal Saldo);

internal sealed class ListarMayoresAhorrosInicioHandler(IResumenInicioConsulta consulta)
    : IManejadorConsulta<ListarMayoresAhorrosInicio, IReadOnlyList<MayorAhorroInicioDto>>
{
    public async Task<Resultado<IReadOnlyList<MayorAhorroInicioDto>>> Handle(
        ListarMayoresAhorrosInicio request, CancellationToken ct)
        => Resultado<IReadOnlyList<MayorAhorroInicioDto>>.Exitoso(await consulta.ListarMayoresAhorrosAsync(ct));
}
