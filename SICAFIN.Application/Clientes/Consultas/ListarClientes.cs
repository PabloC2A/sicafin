using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Dtos;

namespace SICAFIN.Application.Clientes.Consultas;

public sealed record ListarClientes(
    string? Busqueda = null,
    string? Estado = null,
    int Pagina = 1,
    int TamanoPagina = 20
) : IConsulta<ListaPaginada<ClienteDto>>;
