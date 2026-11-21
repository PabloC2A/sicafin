using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Clientes.Consultas;

[RequierePermiso(Permisos.ClientesConsultar)]
public sealed record ListarClientes(
    string? Busqueda = null,
    string? Estado = null,
    int Pagina = 1,
    int TamanoPagina = 20
) : IConsulta<ListaPaginada<ClienteDto>>;
