using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

[RequierePermiso(Permisos.ClientesEditar)]
public sealed record DesactivarDireccion(Guid ClienteId, Guid DireccionId, string UsuarioId) : IComando<Guid>;
