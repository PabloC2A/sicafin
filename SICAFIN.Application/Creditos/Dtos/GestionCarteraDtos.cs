namespace SICAFIN.Application.Creditos.Dtos;

public sealed record CargoCreditoDto(
    int Indice,
    string Nombre,
    string Tipo,
    string Momento,
    decimal Monto,
    decimal MontoPagado,
    decimal Saldo,
    int? CuotaNumero,
    string Estado);

public sealed record PausaMoraDto(
    Guid Id,
    DateOnly Desde,
    DateOnly Hasta,
    string Motivo);

public sealed record VerificacionBuroDto(
    Guid Id,
    string Fuente,
    int? Score,
    DateOnly Fecha,
    bool ExigeGaranteAdicional);

public sealed record HistorialOficialDto(
    Guid? OficialAnteriorId,
    string? NombreAnterior,
    Guid? OficialNuevoId,
    string? NombreNuevo,
    DateOnly Fecha,
    string Motivo);

public sealed record GestionCarteraDto(
    Guid CreditoId,
    Guid? OficialId,
    string? NombreOficial,
    IReadOnlyList<CargoCreditoDto> Cargos,
    IReadOnlyList<PausaMoraDto> PausasVigentes,
    IReadOnlyList<VerificacionBuroDto> VerificacionesBuro,
    IReadOnlyList<HistorialOficialDto> HistorialOficial);
