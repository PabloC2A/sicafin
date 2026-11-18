using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Clientes.Consultas;

[RequierePermiso(Permisos.ClientesConsultar)]
public sealed record ListarCargosCliente(Guid ClienteId)
    : IConsulta<IReadOnlyList<Dtos.CargoClienteDto>>;
