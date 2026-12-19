using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Aportaciones;

/// <summary>
/// Versión inmutable de condiciones de un producto de aportación patrimonial (<c>apo_version_producto</c>).
/// Separa la naturaleza patrimonial (capital social / certificados nominativos) del pasivo de ahorro.
/// </summary>
public sealed class CondicionesAportacion
{
    public const int LongitudMaximaCodigo = 200;

    private CondicionesAportacion(
        Guid versionProductoId,
        Guid productoId,
        int numeroVersion,
        string codigo,
        bool activo,
        Dinero valorNominalCertificado,
        Dinero? aportePeriodico,
        string? periodicidad,
        bool permiteTransferencia,
        bool permiteAplicacionCredito,
        Guid? resolucionId)
    {
        VersionProductoId = versionProductoId;
        ProductoId = productoId;
        NumeroVersion = numeroVersion;
        Codigo = codigo;
        Activo = activo;
        ValorNominalCertificado = valorNominalCertificado;
        AportePeriodico = aportePeriodico;
        Periodicidad = periodicidad;
        PermiteTransferencia = permiteTransferencia;
        PermiteAplicacionCredito = permiteAplicacionCredito;
        ResolucionId = resolucionId;
    }

    public Guid VersionProductoId { get; }
    public Guid ProductoId { get; }
    public int NumeroVersion { get; }
    public string Codigo { get; }
    public bool Activo { get; }
    public Dinero ValorNominalCertificado { get; }
    public Dinero? AportePeriodico { get; }
    public string? Periodicidad { get; }
    public bool PermiteTransferencia { get; }
    public bool PermiteAplicacionCredito { get; }
    public Guid? ResolucionId { get; }

    public static Resultado<CondicionesAportacion> Crear(
        Guid versionProductoId,
        Guid productoId,
        int numeroVersion,
        string codigo,
        bool activo,
        Dinero valorNominalCertificado,
        Dinero? aportePeriodico = null,
        string? periodicidad = null,
        bool permiteTransferencia = true,
        bool permiteAplicacionCredito = false,
        Guid? resolucionId = null)
    {
        if (versionProductoId == Guid.Empty || productoId == Guid.Empty)
        {
            return Error.Funcional("E-APO-ID", "Las condiciones de aportación requieren identificadores válidos.");
        }

        if (numeroVersion < 1)
        {
            return Error.Funcional("E-APO-VERSION", "El número de versión debe ser mayor o igual a 1.");
        }

        if (string.IsNullOrWhiteSpace(codigo) || codigo.Trim().Length > LongitudMaximaCodigo)
        {
            return Error.Funcional("E-APO-CODIGO", "El código de las condiciones de aportación es obligatorio.");
        }

        if (valorNominalCertificado.Centavos is <= 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-APO-VALOR-NOMINAL", "El valor nominal del certificado debe ser mayor que cero.");
        }

        string? periodicidadLimpia = string.IsNullOrWhiteSpace(periodicidad) ? null : periodicidad.Trim().ToUpperInvariant();
        if ((aportePeriodico is null) != (periodicidadLimpia is null))
        {
            return Error.Funcional("E-APO-PERIODICIDAD", "El aporte periódico y su periodicidad deben definirse juntos.");
        }

        if (aportePeriodico is { } ap && ap.Centavos < 0)
        {
            return Error.Funcional("E-APO-PERIODICIDAD", "El aporte periódico no puede ser negativo.");
        }

        if (periodicidadLimpia is not null and not ("MENSUAL" or "QUINCENAL" or "POR_REUNION"))
        {
            return Error.Funcional("E-APO-PERIODICIDAD", "Periodicidad no reconocida para aportaciones.");
        }

        if (resolucionId is { } res && res == Guid.Empty)
        {
            return Error.Funcional("E-APO-RESOLUCION", "El identificador de resolución es inválido.");
        }

        return new CondicionesAportacion(
            versionProductoId,
            productoId,
            numeroVersion,
            codigo.Trim(),
            activo,
            valorNominalCertificado,
            aportePeriodico,
            periodicidadLimpia,
            permiteTransferencia,
            permiteAplicacionCredito,
            resolucionId);
    }

    /// <summary>
    /// Calcula en aritmética entera exacta cuántos certificados nominativos completos se emiten
    /// y cuál es el remanente acumulado sin crear certificados fraccionarios ni perder centavos.
    /// </summary>
    public (int CertificadosEmitir, Dinero NuevoRemanente) CalcularEmision(Dinero remanentePrevio, Dinero nuevoAporte)
    {
        if (remanentePrevio.Centavos < 0 || nuevoAporte.Centavos <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(nuevoAporte), "Los importes de aportación deben ser válidos.");
        }

        var acumulado = checked(remanentePrevio.Centavos + nuevoAporte.Centavos);
        var certificados = checked((int)(acumulado / ValorNominalCertificado.Centavos));
        var remanente = acumulado % ValorNominalCertificado.Centavos;
        return (certificados, Dinero.DeCentavos(remanente));
    }
}
