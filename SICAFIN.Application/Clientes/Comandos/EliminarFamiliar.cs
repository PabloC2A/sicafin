using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

[RequierePermiso(Permisos.ClientesEditar)]
public sealed record EliminarFamiliar(Guid ClienteId, Guid FamiliarId, string UsuarioId) : IComando<Guid>;
