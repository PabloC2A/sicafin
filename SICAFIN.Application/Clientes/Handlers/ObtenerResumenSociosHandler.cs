using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ObtenerResumenSociosHandler(IClienteRepositorio clientes)
    : IManejadorConsulta<ObtenerResumenSocios, ResumenSociosDto>
{
    public async Task<Resultado<ResumenSociosDto>> Handle(ObtenerResumenSocios consulta, CancellationToken ct)
    {
        var cantidades = await clientes.ContarPorEstadoAsync(ct);
        return new ResumenSociosDto(
            cantidades.Values.Sum(),
            cantidades.GetValueOrDefault(EstadoCliente.Activo),
            cantidades.GetValueOrDefault(EstadoCliente.Pendiente),
            cantidades.GetValueOrDefault(EstadoCliente.Suspendido),
            cantidades.GetValueOrDefault(EstadoCliente.Rechazado),
            cantidades.GetValueOrDefault(EstadoCliente.Cerrado),
            cantidades.GetValueOrDefault(EstadoCliente.Retirado));
    }
}
