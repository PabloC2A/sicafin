using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Suspende temporalmente un cliente activo.
/// </summary>
[RequierePermiso(Permisos.ClientesAprobar)]
public sealed record SuspenderCliente(Guid ClienteId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
