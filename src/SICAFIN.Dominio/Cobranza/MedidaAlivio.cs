using System.Globalization;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Cobranza;

/// <summary>
/// Delimitación geográfica de una medida de alivio financiero (<c>cre_medida_alivio_territorio</c>).
/// </summary>
public sealed class TerritorioAlivio
{
    public const int LongitudMaximaTerritorio = 30;

    private TerritorioAlivio(
        Guid medidaId,
        string provinciaId,
        string? cantonId,
        string? parroquiaId)
    {
        MedidaId = medidaId;
        ProvinciaId = provinciaId;
        CantonId = cantonId;
        ParroquiaId = parroquiaId;
    }

    public Guid MedidaId { get; }
    public string ProvinciaId { get; }
    public string? CantonId { get; }
    public string? ParroquiaId { get; }

    /// <summary>Crea una cobertura territorial para la medida de alivio.</summary>
    public static Resultado<TerritorioAlivio> Crear(
        Guid medidaId,
        string provinciaId,
        string? cantonId = null,
        string? parroquiaId = null)
    {
        if (medidaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-IDENTIFICADOR",
                "El territorio de alivio requiere el identificador de su medida.");
        }

        if (string.IsNullOrWhiteSpace(provinciaId))
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-TERRITORIO",
                "La provincia del territorio de alivio es obligatoria.");
        }

        var provinciaLimpia = provinciaId.Trim();
        var cantonLimpio = string.IsNullOrWhiteSpace(cantonId) ? null : cantonId.Trim();
        var parroquiaLimpia = string.IsNullOrWhiteSpace(parroquiaId) ? null : parroquiaId.Trim();

        if (provinciaLimpia.Length > LongitudMaximaTerritorio ||
            cantonLimpio?.Length > LongitudMaximaTerritorio ||
            parroquiaLimpia?.Length > LongitudMaximaTerritorio)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-TERRITORIO",
                $"Los códigos territoriales no superan {LongitudMaximaTerritorio} caracteres.");
        }

        if (parroquiaLimpia is not null && cantonLimpio is null)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-TERRITORIO",
                "Para delimitar una parroquia en la medida de alivio debe indicar también su cantón.");
        }

        return new TerritorioAlivio(medidaId, provinciaLimpia, cantonLimpio, parroquiaLimpia);
    }

    /// <summary>Rehidrata un territorio de medida de alivio desde persistencia.</summary>
    public static TerritorioAlivio Rehidratar(
        Guid medidaId,
        string provinciaId,
        string? cantonId,
        string? parroquiaId) =>
        new(medidaId, provinciaId, cantonId, parroquiaId);

    /// <summary>Determina si la ubicación consultada cae dentro de este territorio.</summary>
    public bool Cubre(string provinciaId, string? cantonId, string? parroquiaId)
    {
        if (string.IsNullOrWhiteSpace(provinciaId) || !string.Equals(ProvinciaId, provinciaId.Trim(), StringComparison.Ordinal))
        {
            return false;
        }

        if (CantonId is not null && !string.Equals(CantonId, cantonId?.Trim(), StringComparison.Ordinal))
        {
            return false;
        }

        if (ParroquiaId is not null && !string.Equals(ParroquiaId, parroquiaId?.Trim(), StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    /// <summary>Indica si dos ámbitos territoriales son idénticos o uno subsume al otro.</summary>
    public bool SeSolapaCon(TerritorioAlivio otro)
    {
        ArgumentNullException.ThrowIfNull(otro);
        return Cubre(otro.ProvinciaId, otro.CantonId, otro.ParroquiaId)
            || otro.Cubre(ProvinciaId, CantonId, ParroquiaId);
    }
}

/// <summary>
/// Medida de alivio financiero emitida bajo una norma reguladora (<c>cre_medida_alivio</c>,
/// <c>cre_medida_alivio_territorio</c>).
/// </summary>
public sealed class MedidaAlivio
{
    public const int LongitudMaximaCodigoReporte = 200;

    private readonly System.Collections.ObjectModel.ReadOnlyCollection<TerritorioAlivio> _territorios;

    private MedidaAlivio(
        Guid medidaId,
        Guid normaId,
        string codigoReporte,
        DateOnly aplicableDesde,
        DateOnly? aplicableHasta,
        DateOnly? reportarHasta,
        IReadOnlyList<TerritorioAlivio> territorios)
    {
        MedidaId = medidaId;
        NormaId = normaId;
        CodigoReporte = codigoReporte;
        AplicableDesde = aplicableDesde;
        AplicableHasta = aplicableHasta;
        ReportarHasta = reportarHasta;
        _territorios = Array.AsReadOnly([.. territorios]);
    }

    public Guid MedidaId { get; }
    public Guid NormaId { get; }
    public string CodigoReporte { get; }
    public DateOnly AplicableDesde { get; }
    public DateOnly? AplicableHasta { get; }
    public DateOnly? ReportarHasta { get; }
    public IReadOnlyList<TerritorioAlivio> Territorios => _territorios;

    /// <summary>Crea una medida de alivio con su vigencia de aplicación, reporte y territorios cubiertos.</summary>
    public static Resultado<MedidaAlivio> Crear(
        Guid medidaId,
        Guid normaId,
        string codigoReporte,
        DateOnly aplicableDesde,
        DateOnly? aplicableHasta,
        DateOnly? reportarHasta,
        IEnumerable<TerritorioAlivio>? territorios = null,
        DateOnly? normaVigenteDesde = null)
    {
        if (medidaId == Guid.Empty || normaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-IDENTIFICADOR",
                "La medida de alivio y su norma de respaldo requieren identificadores válidos.");
        }

        if (string.IsNullOrWhiteSpace(codigoReporte))
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-CODIGO",
                "El código de reporte de la medida de alivio es obligatorio.");
        }

        var codigoLimpio = codigoReporte.Trim().ToUpper(CultureInfo.InvariantCulture);
        if (codigoLimpio.Length > LongitudMaximaCodigoReporte)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-CODIGO",
                $"El código de reporte no supera {LongitudMaximaCodigoReporte} caracteres.");
        }

        if (aplicableDesde == default)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-VIGENCIA",
                "La fecha de inicio de aplicación de la medida de alivio es obligatoria.");
        }

        if (normaVigenteDesde is { } inicioNorma && aplicableDesde < inicioNorma)
        {
            return Error.Funcional(
                CodigosError.Reg010,
                "La medida de alivio no puede regir antes que su norma. Ajuste la fecha de inicio.");
        }

        if (aplicableHasta is { } hasta && hasta < aplicableDesde)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-VIGENCIA",
                "La fecha fin de aplicación no puede preceder a la fecha de inicio.");
        }

        if (reportarHasta is { } finReporte && finReporte < aplicableDesde)
        {
            return Error.Funcional(
                "E-CRE-ALIVIO-VIGENCIA",
                "La fecha límite de reporte no puede preceder al inicio de la medida de alivio.");
        }

        var listaTerritorios = (territorios ?? []).ToArray();
        for (var i = 0; i < listaTerritorios.Length; i++)
        {
            var territorio = listaTerritorios[i];
            if (territorio.MedidaId != medidaId)
            {
                return Error.Funcional(
                    "E-CRE-ALIVIO-TERRITORIO",
                    "Cada territorio debe pertenecer a la medida de alivio creada.");
            }

            for (var j = 0; j < i; j++)
            {
                if (listaTerritorios[j].SeSolapaCon(territorio))
                {
                    return Error.Funcional(
                        CodigosError.PersistenciaDuplicado,
                        "No se pueden repetir ni solapar ámbitos territoriales dentro de una misma medida de alivio.");
                }
            }
        }

        return new MedidaAlivio(
            medidaId,
            normaId,
            codigoLimpio,
            aplicableDesde,
            aplicableHasta,
            reportarHasta,
            listaTerritorios);
    }

    /// <summary>Rehidrata una medida de alivio con sus territorios desde persistencia.</summary>
    public static MedidaAlivio Rehidratar(
        Guid medidaId,
        Guid normaId,
        string codigoReporte,
        DateOnly aplicableDesde,
        DateOnly? aplicableHasta,
        DateOnly? reportarHasta,
        IReadOnlyList<TerritorioAlivio> territorios) =>
        new(medidaId, normaId, codigoReporte, aplicableDesde, aplicableHasta, reportarHasta, territorios);

    /// <summary>Indica si la medida aplica en la ubicación y fecha indicadas.</summary>
    public bool AplicaA(string provinciaId, string? cantonId, string? parroquiaId, DateOnly fecha)
    {
        if (fecha < AplicableDesde || (AplicableHasta is { } hasta && fecha > hasta))
        {
            return false;
        }

        if (_territorios.Count == 0)
        {
            return true;
        }

        return _territorios.Any(t => t.Cubre(provinciaId, cantonId, parroquiaId));
    }
}
