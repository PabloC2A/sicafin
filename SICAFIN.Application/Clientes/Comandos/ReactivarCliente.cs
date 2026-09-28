using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Reactiva un cliente suspendido. Reemplaza al antiguo ActivarCliente genérico.
/// </summary>
[RequierePermiso(Permisos.ClientesAprobar)]
public sealed record ReactivarCliente(Guid ClienteId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
