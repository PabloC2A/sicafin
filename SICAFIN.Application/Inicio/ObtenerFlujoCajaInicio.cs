using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Inicio;

public sealed record ResumenCajaDiaInicioDto(DateOnly Fecha, decimal Ingresos, decimal Egresos);

[RequierePermiso(Permisos.InicioInstitucional)]
public sealed record ObtenerFlujoCajaInicio(DateOnly Desde, DateOnly Hasta)
    : IConsulta<IReadOnlyList<ResumenCajaDiaInicioDto>>;

public interface IFlujoCajaInicioConsulta
{
    Task<IReadOnlyList<ResumenCajaDiaInicioDto>> ResumirInstitucionalAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct);

    Task<IReadOnlyList<FlujoDiarioInicioDto>> ResumirOperacionesDeCajaAsync(
        Guid cajaId, DateOnly desde, DateOnly hasta, CancellationToken ct);
}

internal sealed class ObtenerFlujoCajaInicioHandler(IFlujoCajaInicioConsulta flujo)
    : IManejadorConsulta<ObtenerFlujoCajaInicio, IReadOnlyList<ResumenCajaDiaInicioDto>>
{
    public async Task<Resultado<IReadOnlyList<ResumenCajaDiaInicioDto>>> Handle(
        ObtenerFlujoCajaInicio consulta, CancellationToken ct)
        => Resultado<IReadOnlyList<ResumenCajaDiaInicioDto>>.Exitoso(
            await flujo.ResumirInstitucionalAsync(consulta.Desde, consulta.Hasta, ct));
}
