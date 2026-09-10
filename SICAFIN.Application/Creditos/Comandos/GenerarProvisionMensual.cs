using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Comandos;

public sealed record GenerarProvisionMensual(int Anio, int Mes, string UsuarioId) : IComando<int>;
