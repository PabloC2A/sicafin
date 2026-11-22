using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Inicio;

/// <summary>Cuotas pendientes de créditos activos que vencen en los siete días desde la fecha operativa, inclusive.</summary>
[RequierePermiso(Permisos.CreditosConsultar)]
public sealed record ObtenerVencimientosCreditoInicio : IConsulta<VencimientosCreditoInicioDto>;

/// <summary>Saldo de capital e interés, neto de abonos; excluye mora y cargos.</summary>
public sealed record VencimientosCreditoInicioDto(
    DateOnly FechaDesde, DateOnly FechaHasta, int CantidadCuotas, int CantidadCreditos, decimal MontoPendiente,
    string? Agencia = null, bool Disponible = true);

public interface IVencimientosCreditoInicioConsulta
{
    Task<VencimientosCreditoInicioDto> ObtenerAsync(DateOnly desde, DateOnly hasta, AgenciaInicioDto? agencia, CancellationToken ct);
}

internal sealed class ObtenerVencimientosCreditoInicioHandler(
    IVencimientosCreditoInicioConsulta consulta, IFechaOperativa fecha, IUsuarioActual usuario, IAgenciaInicioConsulta agencias)
    : IManejadorConsulta<ObtenerVencimientosCreditoInicio, VencimientosCreditoInicioDto>
{
    public async Task<Resultado<VencimientosCreditoInicioDto>> Handle(ObtenerVencimientosCreditoInicio request, CancellationToken ct)
    {
        var desde = fecha.Hoy;
        var hasta = desde.AddDays(6);
        if (usuario.Tiene(Permisos.InicioInstitucional))
            return await consulta.ObtenerAsync(desde, hasta, null, ct);

        var agencia = await agencias.BuscarDelUsuarioAsync(usuario.Codigo, ct);
        if (agencia is null) return new VencimientosCreditoInicioDto(desde, hasta, 0, 0, 0m, Disponible: false);

        return await consulta.ObtenerAsync(desde, hasta, agencia, ct);
    }
}
