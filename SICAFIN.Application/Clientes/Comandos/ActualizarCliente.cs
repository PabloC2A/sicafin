using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

[RequierePermiso(Permisos.ClientesEditar)]
public sealed record ActualizarCliente(
    Guid ClienteId,
    string UsuarioId,
    string Nombres,
    string Apellidos,
    string? Calle = null,
    string? NumeroCalle = null,
    string? Ciudad = null,
    string? Provincia = null,
    DateOnly? FechaNacimiento = null,
    string? Genero = null,
    string? Telefono = null,
    string? Email = null,
    string? Celular = null,
    string? Observaciones = null
) : IComando<Guid>;
