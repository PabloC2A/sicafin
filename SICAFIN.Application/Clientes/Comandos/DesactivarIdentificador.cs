using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

[RequierePermiso(Permisos.ClientesEditar)]
public sealed record DesactivarIdentificador(Guid ClienteId, Guid IdentificadorId, string UsuarioId) : IComando<Guid>;
