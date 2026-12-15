namespace SICAFIN.Dominio.Comun;

/// <summary>Intervalo inclusivo de fechas. La ausencia de fin representa vigencia abierta.</summary>
internal readonly record struct RangoVigencia(DateOnly Desde, DateOnly? Hasta)
{
    public bool EsValido => Desde != default && (Hasta is null || Hasta >= Desde);

    public bool Contiene(DateOnly fecha) => Desde <= fecha && (Hasta is null || fecha <= Hasta);

    public bool Contiene(RangoVigencia otro) =>
        Desde <= otro.Desde && (Hasta is null || otro.Hasta <= Hasta);

    public bool SeSolapaCon(RangoVigencia otro) =>
        Desde <= (otro.Hasta ?? DateOnly.MaxValue) && otro.Desde <= (Hasta ?? DateOnly.MaxValue);
}
