using SICAFIN.Application.Common;

namespace SICAFIN.Application.Contabilidad.Comandos;

public sealed record CerrarPeriodo(int Anio, int Mes, string UsuarioId) : IComando<Guid>;
