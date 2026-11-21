using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Clientes.Consultas;

[AccesoAutenticado]
public sealed record BuscarSociosOperativos(string? Busqueda = null, int Pagina = 1, int TamanoPagina = 6)
    : IConsulta<ListaPaginada<SocioOperativoDto>>;

[AccesoAutenticado]
public sealed record ConsultarSocioOperativo(Guid ClienteId) : IConsulta<SocioOperativoDto>;
