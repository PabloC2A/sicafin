namespace SICAFIN.Application.Contabilidad.Dtos;

public sealed record BalanceLineaDto(
    string CuentaCodigo,
    string CuentaNombre,
    decimal Debe,
    decimal Haber,
    decimal SaldoDeudor,
    decimal SaldoAcreedor);
