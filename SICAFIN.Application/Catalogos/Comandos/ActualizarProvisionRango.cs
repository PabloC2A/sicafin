using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record ActualizarProvisionRango(Guid RangoId, decimal ProvisionPorcentaje, string UsuarioId) : IComando<Guid>;
