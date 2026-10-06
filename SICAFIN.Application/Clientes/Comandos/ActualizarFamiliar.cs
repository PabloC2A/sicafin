using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Actualiza los datos existentes de un familiar / referencia.
/// </summary>
[RequierePermiso(Permisos.ClientesEditar)]
public sealed record ActualizarFamiliar(
    Guid ClienteId,
    Guid FamiliarId,
    string Nombres,
    string Parentesco,
    string UsuarioId,
    string? Apellidos = null,
    string? Telefono = null,
    DateOnly? FechaNacimiento = null,
    string? Genero = null,
    bool EsDependiente = false,
    string? Ocupacion = null,
    string? Observacion = null
) : IComando<Guid>;
