using SICAFIN.Application.Common;

namespace SICAFIN.Application.Ahorros.Comandos;

public sealed record EjecutarInteresMensual(int Dias, string UsuarioId) : IComando<int>;
