using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Dtos;

public sealed record CajaDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    Guid SucursalId,
    bool Activa,
    DateOnly? VigenteDesde,
    DateOnly? VigenteHasta);

public sealed record MovimientoCajaDto(
    string Tipo,
    decimal Monto,
    decimal Efecto,
    DateTime Fecha,
    string? Descripcion,
    string UsuarioId)
{
    public DateOnly FechaValor { get; init; } = DateOnly.FromDateTime(Fecha);
}

public sealed record TurnoCajaDto(
    Guid Id,
    Guid CajaId,
    Guid PersonalId,
    DateTime AperturaEn,
    string AbiertoPor,
    decimal SaldoInicial,
    decimal SaldoSistema,
    string Estado,
    DateTime? CierreEn,
    string? CerradoPor,
    decimal? SaldoConteo,
    decimal? Diferencia,
    IReadOnlyList<MovimientoCajaDto> Movimientos)
{
    public string OperadorUsuario { get; init; } = AbiertoPor;
    public bool EstaAbierto => Estado == nameof(EstadoTurno.Abierto);
}
