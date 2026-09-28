using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Cierra un cliente activo. Reemplaza al antiguo DesactivarCliente genérico.
/// </summary>
[RequierePermiso(Permisos.ClientesCerrar)]
public sealed record CerrarCliente(Guid ClienteId, string UsuarioId, string? Motivo = null) : IComando<Guid>;
