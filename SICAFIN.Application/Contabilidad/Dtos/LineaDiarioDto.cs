namespace SICAFIN.Application.Contabilidad.Dtos;

/// <summary>
/// Una partida del libro diario. <paramref name="EsManual"/> y <paramref name="EsReversado"/> dicen si el asiento admite
/// reverso (solo los manuales sin reversar); el de una operación se corrige deshaciendo la operación.
/// </summary>
public sealed record LineaDiarioDto(
    DateOnly Fecha,
    int Numero,
    string Tipo,
    string Detalle,
    string CuentaCodigo,
    string CuentaNombre,
    decimal Debe,
    decimal Haber,
    Guid? AsientoId = null,
    bool EsManual = true,
    bool EsReversado = false);
