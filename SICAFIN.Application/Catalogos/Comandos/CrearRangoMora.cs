using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record CrearRangoMora(
    string Codigo,
    string Nombre,
    int? DiasDesde,
    int? DiasHasta,
    decimal ProvisionPorcentaje,
    Guid CanastaId,
    string UsuarioId) : IComando<Guid>;
