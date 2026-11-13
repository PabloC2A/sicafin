using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Inicio;

/// <summary>Foto institucional actual, en USD, de todas las agencias. No es un cierre histórico.</summary>
[RequierePermiso(Permisos.ReportesVer)]
public sealed record ObtenerResumenInicio : IConsulta<ResumenInicioDto>;

public sealed record SegmentoInicioDto(string Etiqueta, int Cantidad, decimal Monto);
public sealed record DesembolsoMesInicioDto(int Anio, int Mes, decimal Monto);
public sealed record MayorAhorroInicioDto(Guid ClienteId, string Nombre, decimal Saldo);
public sealed record ResumenInicioDto(
    DateOnly FechaConsulta, decimal AhorroTotal, int CuentasActivas,
    decimal CapitalPendiente, decimal CapitalPagadoCronograma,
    IReadOnlyList<SegmentoInicioDto> EstadosCredito,
    IReadOnlyList<SegmentoInicioDto> CalidadCapital,
    IReadOnlyList<SegmentoInicioDto> CapitalPorProducto,
    IReadOnlyList<DesembolsoMesInicioDto> Desembolsos,
    IReadOnlyList<MayorAhorroInicioDto> MayoresAhorros);

public interface IResumenInicioConsulta
{
    Task<ResumenInicioDto> ObtenerAsync(DateOnly hoy, CancellationToken ct);
}

internal sealed class ObtenerResumenInicioHandler(IResumenInicioConsulta consulta, IFechaOperativa fecha)
    : IManejadorConsulta<ObtenerResumenInicio, ResumenInicioDto>
{
    public async Task<Resultado<ResumenInicioDto>> Handle(ObtenerResumenInicio request, CancellationToken ct) =>
        await consulta.ObtenerAsync(fecha.Hoy, ct);
}
