using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

/// <summary>
/// Rechaza un cliente en estado Pendiente. El motivo es obligatorio y queda
/// registrado en la auditoría.
/// </summary>
[RequierePermiso(Permisos.ClientesAprobar)]
public sealed record RechazarCliente(Guid ClienteId, string UsuarioId, string Motivo) : IComando<Guid>;
