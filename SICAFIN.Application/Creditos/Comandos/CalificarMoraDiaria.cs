using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record CalificarMoraDiaria(string UsuarioId) : IComando<int>;
