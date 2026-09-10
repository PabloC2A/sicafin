using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record ActualizarCargo(Guid CargoId, decimal Monto, string UsuarioId, string? Descripcion = null) : IComando<Guid>;
