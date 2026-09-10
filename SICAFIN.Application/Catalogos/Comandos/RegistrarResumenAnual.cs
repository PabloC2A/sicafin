using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record RegistrarResumenAnual(
    int Anio,
    string CuentaCodigo,
    string OficinaCodigo,
    string MonedaCodigo,
    decimal Debe,
    decimal Haber,
    string UsuarioId) : IComando<Guid>;
