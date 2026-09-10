using SICAFIN.Application.Common;

namespace SICAFIN.Application.Contabilidad.Comandos;

public sealed record CrearMapeoMedioPago(
    Guid MedioPagoId,
    string CuentaCodigo,
    string UsuarioId) : IComando<Guid>;
