using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Clientes.Consultas;

public sealed record ActividadSocioPagina(IReadOnlyList<ActividadSocioRegistro> Items, int Total);

[RequierePermiso(Permisos.ClientesConsultar)]
public sealed record ConsultarActividadSocio(Guid ClienteId, DateTime? Desde=null, DateTime? Hasta=null, int Pagina=1, int? TamanoPagina=8) : IConsulta<ActividadSocioPagina>;
