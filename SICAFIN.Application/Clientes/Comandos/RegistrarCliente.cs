using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

[RequierePermiso(Permisos.ClientesCrear)]
public sealed record RegistrarCliente(
    string NumeroDocumento,
    string TipoDocumento,
    string Nombres,
    string Apellidos,
    Guid SucursalId,
    string UsuarioId,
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
