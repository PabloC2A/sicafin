using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>Actualiza un registro existente del socio conservando su identidad.</summary>
[RequierePermiso(Permisos.ClientesEditar)]
public sealed record ActualizarDireccion(
    Guid ClienteId,
    Guid DireccionId,
    string Tipo,
    string Ciudad,
    string Provincia,
    string UsuarioId,
    string? Calle = null,
    string? Recinto = null,
    string? Pais = null,
    string? CodigoPostal = null,
    string? Observacion = null
) : IComando<Guid>;
