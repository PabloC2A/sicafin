using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Inicio;

[RequierePermiso(Permisos.InicioSupervisionCaja)]
public sealed record ObtenerSupervisionCajaInicio : IConsulta<SupervisionCajaInicioDto>;

public sealed record SupervisionCajaInicioDto(string? Agencia, int TurnosAbiertos, int TurnosAnteriores);

public sealed record AgenciaInicioDto(Guid Id, string Nombre);

public interface IAgenciaInicioConsulta
{
    Task<AgenciaInicioDto?> BuscarDelUsuarioAsync(string codigo, CancellationToken ct);
}

public interface ISupervisionCajaInicioConsulta
{
    Task<SupervisionCajaInicioDto> ObtenerAsync(AgenciaInicioDto agencia, DateTime inicioDiaUtc, CancellationToken ct);
}

internal sealed class ObtenerSupervisionCajaInicioHandler(
    IUsuarioActual usuario, IAgenciaInicioConsulta agencias,
    ISupervisionCajaInicioConsulta consulta, IFechaOperativa fecha)
    : IManejadorConsulta<ObtenerSupervisionCajaInicio, SupervisionCajaInicioDto>
{
    public async Task<Resultado<SupervisionCajaInicioDto>> Handle(ObtenerSupervisionCajaInicio request, CancellationToken ct)
    {
        var agencia = await agencias.BuscarDelUsuarioAsync(usuario.Codigo, ct);
        if (agencia is null) return new SupervisionCajaInicioDto(null, 0, 0);

        var inicioDiaUtc = fecha.Hoy.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
        return await consulta.ObtenerAsync(agencia, inicioDiaUtc, ct);
    }
}
