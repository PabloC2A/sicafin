using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Common;
namespace SICAFIN.Application.Clientes.Handlers;
internal sealed class ConsultarActividadSocioHandler(IAuditoriaRepositorio auditoria) : IManejadorConsulta<ConsultarActividadSocio, ActividadSocioPagina>
{
    public async Task<Resultado<ActividadSocioPagina>> Handle(ConsultarActividadSocio q, CancellationToken ct)
    {
        if(q.ClienteId==Guid.Empty || q.Pagina<1 || q.TamanoPagina is <= 0 or > 100 || (q.Desde.HasValue && q.Hasta.HasValue && q.Desde>=q.Hasta)) return DomainError.Invalid("Revise el socio y el rango de fechas.");
        var r=await auditoria.ListarSocioAsync(q.ClienteId,q.Desde,q.Hasta,q.Pagina,q.TamanoPagina,ct);
        return Resultado<ActividadSocioPagina>.Exitoso(new(r.Items,r.Total));
    }
}
