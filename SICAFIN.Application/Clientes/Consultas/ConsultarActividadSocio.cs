using SICAFIN.Application.Common;
using SICAFIN.Domain.Auditoria;
namespace SICAFIN.Application.Clientes.Consultas;
public sealed record ActividadSocioPagina(IReadOnlyList<ActividadSocioRegistro> Items, int Total);
public sealed record ConsultarActividadSocio(Guid ClienteId, DateTime? Desde=null, DateTime? Hasta=null, int Pagina=1, int? TamanoPagina=8) : IConsulta<ActividadSocioPagina>;
