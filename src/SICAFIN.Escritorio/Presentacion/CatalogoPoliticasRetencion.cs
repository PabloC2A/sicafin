namespace SICAFIN.Escritorio.Presentacion;

/// <summary>Opción legible de política de retención documental para selectores en formularios.</summary>
public sealed record OpcionPoliticaRetencion(string PoliticaId, string Etiqueta) : IOpcionEtiqueta;

/// <summary>
/// Catálogo de políticas de retención documental institucionales precargadas para evitar
/// el ingreso manual de identificadores internos en actas, órdenes y respaldos.
/// </summary>
public static class CatalogoPoliticasRetencion
{
    /// <summary>Políticas institucionales disponibles en la semilla regulatoria.</summary>
    public static IReadOnlyList<OpcionPoliticaRetencion> Predeterminadas { get; } =
    [
        new("fb769658-1589-5c5f-bd83-02cc332c02f8", "Contable · Digital (15 años)"),
        new("40f2dc4f-3027-5501-aa63-c836d3ea9ccc", "Contable · Físico (10 años)"),
        new("f54e6ce5-69dd-5c12-a020-0f1a75f5e91e", "Prevención de lavado · Digital (15 años)"),
        new("0f7a8ad1-c392-5c61-8944-f63b9c58782d", "Prevención de lavado · Físico (10 años)"),
        new("01920000-0000-7000-8000-0000000000b1", "Bitácora · Digital (15 años)"),
    ];

    /// <summary>Política digital predeterminada para resguardo documental operativo.</summary>
    public static OpcionPoliticaRetencion PorDefectoDigital => Predeterminadas[0];

    /// <summary>Busca una política por identificador sin distinguir mayúsculas, o devuelve la predeterminada.</summary>
    public static OpcionPoliticaRetencion BuscarPorId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return PorDefectoDigital;
        }

        return Predeterminadas.FirstOrDefault(p => string.Equals(p.PoliticaId, id.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? new OpcionPoliticaRetencion(id.Trim(), "Política personalizada");
    }
}
