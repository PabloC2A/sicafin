using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Dtos;

namespace SICAFIN.Application.Contabilidad.Comandos;

public sealed record RegistrarAsientoManual(
    string Tipo,
    DateOnly Fecha,
    string Detalle,
    string? Beneficiario,
    string UsuarioId,
    IReadOnlyList<PartidaDto> Partidas
) : IComando<int>;
