using SICAFIN.Application.Common;

namespace SICAFIN.Application.Aportes.Comandos;

public sealed record AbrirCuentaAporte(Guid ClienteId, Guid ProductoAporteId, string UsuarioId) : IComando<Guid>;
