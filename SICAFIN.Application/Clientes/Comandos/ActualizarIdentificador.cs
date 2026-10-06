using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>Actualiza un registro existente del socio conservando su identidad.</summary>
[RequierePermiso(Permisos.ClientesEditar)]
public sealed record ActualizarIdentificador(
    Guid ClienteId,
    Guid IdentificadorId,
    string TipoDocumento,
    string Numero,
    string UsuarioId,
    string? Descripcion = null,
    DateOnly? FechaEmision = null,
    DateOnly? FechaVencimiento = null
) : IComando<Guid>;
