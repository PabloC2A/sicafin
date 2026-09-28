using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Marca un cliente activo o suspendido como retirado (baja a su solicitud).
/// </summary>
[RequierePermiso(Permisos.ClientesCerrar)]
public sealed record RetirarCliente(Guid ClienteId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
