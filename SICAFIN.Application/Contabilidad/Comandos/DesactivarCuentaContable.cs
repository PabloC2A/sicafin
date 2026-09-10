using SICAFIN.Application.Common;

namespace SICAFIN.Application.Contabilidad.Comandos;

public sealed record DesactivarCuentaContable(string Codigo, string EjecutadoPor) : IComando<Guid>;
