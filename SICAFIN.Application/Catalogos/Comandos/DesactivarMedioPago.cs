using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record DesactivarMedioPago(Guid MedioPagoId, string UsuarioId) : IComando<Guid>;
