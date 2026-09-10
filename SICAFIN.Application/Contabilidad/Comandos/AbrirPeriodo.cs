using SICAFIN.Application.Common;

namespace SICAFIN.Application.Contabilidad.Comandos;

public sealed record AbrirPeriodo(int Anio, int Mes, string UsuarioId) : IComando<Guid>;
