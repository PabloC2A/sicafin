using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Clientes.Handlers;

internal static class AccesoSociosOperativos
{
    public static bool PuedeIdentificar(IUsuarioActual usuario) => usuario.Autenticado
        && (usuario.Tiene(Permisos.ClientesConsultar)
            || usuario.Tiene(Permisos.ClientesEditar)
            || usuario.Tiene(Permisos.AhorrosConsultar)
            || usuario.Tiene(Permisos.AhorrosOperar)
            || usuario.Tiene(Permisos.CreditosConsultar)
            || usuario.Tiene(Permisos.CreditosSolicitar));

    public static DomainError Denegado() => DomainError.Forbidden("Su perfil no tiene permiso para identificar socios en una operación.");
}

internal sealed class BuscarSociosOperativosHandler(ISociosOperativosConsulta socios, IUsuarioActual usuario)
    : IManejadorConsulta<BuscarSociosOperativos, ListaPaginada<SocioOperativoDto>>
{
    public async Task<Resultado<ListaPaginada<SocioOperativoDto>>> Handle(BuscarSociosOperativos consulta, CancellationToken ct)
    {
        if (!AccesoSociosOperativos.PuedeIdentificar(usuario)) return AccesoSociosOperativos.Denegado();
        return await socios.BuscarAsync(consulta.Busqueda, Math.Max(1, consulta.Pagina), Math.Clamp(consulta.TamanoPagina, 1, 20), ct);
    }
}

internal sealed class ConsultarSocioOperativoHandler(ISociosOperativosConsulta socios, IUsuarioActual usuario)
    : IManejadorConsulta<ConsultarSocioOperativo, SocioOperativoDto>
{
    public async Task<Resultado<SocioOperativoDto>> Handle(ConsultarSocioOperativo consulta, CancellationToken ct)
    {
        if (!AccesoSociosOperativos.PuedeIdentificar(usuario)) return AccesoSociosOperativos.Denegado();
        var socio = await socios.ObtenerAsync(consulta.ClienteId, ct);
        if (socio is null) return DomainError.NotFound("Socio", consulta.ClienteId);
        return socio;
    }
}
