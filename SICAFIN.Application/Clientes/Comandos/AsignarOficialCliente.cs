using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Asigna o reasigna el encargado del cliente (OficialId null = sin encargado).
/// </summary>
[RequierePermiso(Permisos.ClientesEditar)]
public sealed record AsignarOficialCliente(Guid ClienteId, Guid? OficialId, string UsuarioId) : IComando<Guid>;
