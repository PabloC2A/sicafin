using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Inicio;

public sealed record GrupoSociosInicioDto(DateOnly FechaIngreso, EstadoCliente Estado, int Cantidad);

[RequierePermiso(Permisos.ClientesConsultar)]
public sealed record ObtenerAltasSociosInicio : IConsulta<IReadOnlyList<GrupoSociosInicioDto>>;

public interface IAltasSociosInicioConsulta
{
    Task<IReadOnlyList<GrupoSociosInicioDto>> ContarAltasPorFechaYEstadoAsync(CancellationToken ct);
}

internal sealed class ObtenerAltasSociosInicioHandler(IAltasSociosInicioConsulta socios)
    : IManejadorConsulta<ObtenerAltasSociosInicio, IReadOnlyList<GrupoSociosInicioDto>>
{
    public async Task<Resultado<IReadOnlyList<GrupoSociosInicioDto>>> Handle(ObtenerAltasSociosInicio consulta, CancellationToken ct) =>
        Resultado<IReadOnlyList<GrupoSociosInicioDto>>.Exitoso(await socios.ContarAltasPorFechaYEstadoAsync(ct));
}
