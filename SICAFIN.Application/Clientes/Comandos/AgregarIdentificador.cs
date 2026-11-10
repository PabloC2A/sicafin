using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Agrega un identificador adicional al cliente.
/// </summary>
[RequierePermiso(Permisos.ClientesEditar)]
public sealed record AgregarIdentificador(
    Guid ClienteId,
    string TipoDocumento,
    string Numero,
    string UsuarioId,
    string? Descripcion = null,
    DateOnly? FechaEmision = null,
    DateOnly? FechaVencimiento = null
) : IComando<Guid>;
