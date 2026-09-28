using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

[RequierePermiso(Permisos.ClientesAprobar)]
public sealed record AnularCargo(Guid CargoClienteId, string Motivo, string UsuarioId) : IComando<Guid>;
