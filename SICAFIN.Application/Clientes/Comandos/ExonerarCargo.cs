using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Clientes.Comandos;

[RequierePermiso(Permisos.ClientesAprobar)]
public sealed record ExonerarCargo(
    Guid CargoClienteId,
    decimal Monto,
    string Motivo,
    Guid MedioPagoId,
    string UsuarioId) : IComando<Guid>;
