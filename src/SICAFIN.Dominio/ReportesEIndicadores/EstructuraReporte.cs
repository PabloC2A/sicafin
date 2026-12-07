using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.ReportesEIndicadores;

/// <summary>Formato de empaquetado de una estructura regulatoria (<c>rep_estructura_reporte.formato</c>).</summary>
public enum FormatoEstructuraReporte
{
    Zip,
    ZipXmlMd5,
    XmlUafe,
}

/// <summary>Aplicabilidad normativa de una estructura de reporte (<c>rep_estructura_reporte.aplicabilidad</c>, <c>N-05</c>).</summary>
public enum AplicabilidadEstructura
{
    Confirmada,
    Integracion,
    NoAplica,
}

/// <summary>Dominio de dato de un campo de estructura (<c>rep_campo_estructura.dominio</c>).</summary>
public enum DominioCampoEstructura
{
    Caracter,
    Numerico,
    Fecha,
}

/// <summary>Definición de un campo de estructura regulatoria (<c>rep_campo_estructura</c>).</summary>
public sealed class CampoEstructura
{
    public const int LongitudMaximaNombre = 200;
    public const int LongitudMaximaOrigen = 2000;

    private CampoEstructura(
        Guid campoId,
        Guid estructuraId,
        int orden,
        string nombre,
        DominioCampoEstructura dominio,
        int longitud,
        bool obligatorio,
        string origen,
        Guid? catalogoId)
    {
        CampoId = campoId;
        EstructuraId = estructuraId;
        Orden = orden;
        Nombre = nombre;
        Dominio = dominio;
        Longitud = longitud;
        Obligatorio = obligatorio;
        Origen = origen;
        CatalogoId = catalogoId;
    }

    public Guid CampoId { get; }

    public Guid EstructuraId { get; }

    public int Orden { get; }

    public string Nombre { get; }

    public DominioCampoEstructura Dominio { get; }

    public int Longitud { get; }

    public bool Obligatorio { get; }

    public string Origen { get; }

    public Guid? CatalogoId { get; }

    public static Resultado<CampoEstructura> Crear(
        Guid estructuraId,
        int orden,
        string nombre,
        DominioCampoEstructura dominio,
        int longitud,
        bool obligatorio,
        string origen,
        Guid? catalogoId = null,
        Guid? campoId = null)
    {
        var id = campoId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional("E-REP-CAMPO-ID", "El identificador del campo de estructura es obligatorio.");
        }

        if (estructuraId == Guid.Empty)
        {
            return Error.Funcional("E-REP-CAMPO-ESTRUCTURA", "La estructura asociada al campo es obligatoria.");
        }

        if (orden < 0)
        {
            return Error.Funcional("E-REP-CAMPO-ORDEN", "El orden del campo debe ser mayor o igual a cero.");
        }

        var nombreLimpio = nombre?.Trim() ?? string.Empty;
        if (nombreLimpio.Length == 0 || nombreLimpio.Length > LongitudMaximaNombre)
        {
            return Error.Funcional("E-REP-CAMPO-NOMBRE", $"El nombre del campo es obligatorio y admite hasta {LongitudMaximaNombre} caracteres.");
        }

        if (longitud < 0)
        {
            return Error.Funcional("E-REP-CAMPO-LONGITUD", "La longitud del campo debe ser mayor o igual a cero.");
        }

        var origenLimpio = origen?.Trim() ?? string.Empty;
        if (origenLimpio.Length == 0 || origenLimpio.Length > LongitudMaximaOrigen)
        {
            return Error.Funcional("E-REP-CAMPO-ORIGEN", $"El origen del campo es obligatorio y admite hasta {LongitudMaximaOrigen} caracteres.");
        }

        if (catalogoId is { } cat && cat == Guid.Empty)
        {
            return Error.Funcional("E-REP-CAMPO-CATALOGO", "El catálogo externo debe ser un UUID válido o quedar vacío.");
        }

        return new CampoEstructura(id, estructuraId, orden, nombreLimpio, dominio, longitud, obligatorio, origenLimpio, catalogoId);
    }

    public static CampoEstructura Reconstruir(
        Guid campoId,
        Guid estructuraId,
        int orden,
        string nombre,
        DominioCampoEstructura dominio,
        int longitud,
        bool obligatorio,
        string origen,
        Guid? catalogoId) =>
        new(campoId, estructuraId, orden, nombre, dominio, longitud, obligatorio, origen, catalogoId);

    public string DominioComoTexto() => Dominio switch
    {
        DominioCampoEstructura.Caracter => "CARACTER",
        DominioCampoEstructura.Numerico => "NUMERICO",
        DominioCampoEstructura.Fecha => "FECHA",
        _ => throw new InvalidOperationException($"Dominio de campo no soportado: {Dominio}."),
    };

    public static Resultado<DominioCampoEstructura> ParsearDominio(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "CARACTER" => DominioCampoEstructura.Caracter,
            "NUMERICO" => DominioCampoEstructura.Numerico,
            "FECHA" => DominioCampoEstructura.Fecha,
            _ => Error.Funcional("E-REP-CAMPO-DOMINIO", "El dominio del campo debe ser CARACTER, NUMERICO o FECHA."),
        };
}

/// <summary>Regla de cuadre contable para una estructura regulatoria (<c>rep_regla_cuadre</c>).</summary>
public sealed class ReglaCuadre
{
    public const int LongitudMaximaTexto = 2000;

    private ReglaCuadre(
        Guid reglaCuadreId,
        Guid estructuraId,
        string descripcion,
        Guid cuentaContableId,
        string filtro,
        long toleranciaCentavos)
    {
        ReglaCuadreId = reglaCuadreId;
        EstructuraId = estructuraId;
        Descripcion = descripcion;
        CuentaContableId = cuentaContableId;
        Filtro = filtro;
        ToleranciaCentavos = toleranciaCentavos;
    }

    public Guid ReglaCuadreId { get; }

    public Guid EstructuraId { get; }

    public string Descripcion { get; }

    public Guid CuentaContableId { get; }

    public string Filtro { get; }

    public long ToleranciaCentavos { get; }

    public static Resultado<ReglaCuadre> Crear(
        Guid estructuraId,
        string descripcion,
        Guid cuentaContableId,
        string filtro,
        long toleranciaCentavos = 0L,
        Guid? reglaCuadreId = null)
    {
        var id = reglaCuadreId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional("E-REP-REGLA-ID", "El identificador de la regla de cuadre es obligatorio.");
        }

        if (estructuraId == Guid.Empty)
        {
            return Error.Funcional("E-REP-REGLA-ESTRUCTURA", "La estructura asociada a la regla de cuadre es obligatoria.");
        }

        var descLimpia = descripcion?.Trim() ?? string.Empty;
        if (descLimpia.Length == 0 || descLimpia.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-REP-REGLA-DESC", $"La descripción de la regla es obligatoria y admite hasta {LongitudMaximaTexto} caracteres.");
        }

        if (cuentaContableId == Guid.Empty)
        {
            return Error.Funcional("E-REP-REGLA-CUENTA", "La cuenta contable de control es obligatoria.");
        }

        var filtroLimpio = filtro?.Trim() ?? string.Empty;
        if (filtroLimpio.Length == 0 || filtroLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-REP-REGLA-FILTRO", $"El filtro de la regla es obligatorio y admite hasta {LongitudMaximaTexto} caracteres.");
        }

        if (toleranciaCentavos < 0)
        {
            return Error.Funcional("E-REP-REGLA-TOLERANCIA", "La tolerancia de cuadre no puede ser negativa.");
        }

        return new ReglaCuadre(id, estructuraId, descLimpia, cuentaContableId, filtroLimpio, toleranciaCentavos);
    }

    public static ReglaCuadre Reconstruir(
        Guid reglaCuadreId,
        Guid estructuraId,
        string descripcion,
        Guid cuentaContableId,
        string filtro,
        long toleranciaCentavos) =>
        new(reglaCuadreId, estructuraId, descripcion, cuentaContableId, filtro, toleranciaCentavos);

    /// <summary>Evalúa si la diferencia entre el valor de la estructura y el valor contable está dentro de la tolerancia.</summary>
    public bool Cumple(long valorEstructuraCentavos, long valorContableCentavos) =>
        Math.Abs(checked(valorEstructuraCentavos - valorContableCentavos)) <= ToleranciaCentavos;
}

/// <summary>
/// Definición versionada de una estructura regulatoria (B11, D01, S01, C01, C02, OF01, RESU)
/// (<c>rep_estructura_reporte</c>, <c>SCRUM-78</c>, <c>N-05</c>).
/// </summary>
public sealed class EstructuraReporte
{
    public const int LongitudMaximaTexto = 200;

    private EstructuraReporte(
        Guid estructuraId,
        Guid enteId,
        string codigo,
        string versionManual,
        FormatoEstructuraReporte formato,
        string patronNombre,
        AplicabilidadEstructura aplicabilidad,
        Guid? requiereEstructuraId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        EstructuraId = estructuraId;
        EnteId = enteId;
        Codigo = codigo;
        VersionManual = versionManual;
        Formato = formato;
        PatronNombre = patronNombre;
        Aplicabilidad = aplicabilidad;
        RequiereEstructuraId = requiereEstructuraId;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
    }

    public Guid EstructuraId { get; }

    public Guid EnteId { get; }

    public string Codigo { get; }

    public string VersionManual { get; }

    public FormatoEstructuraReporte Formato { get; }

    public string PatronNombre { get; }

    public AplicabilidadEstructura Aplicabilidad { get; }

    public Guid? RequiereEstructuraId { get; }

    public DateOnly VigenteDesde { get; }

    public DateOnly? VigenteHasta { get; private set; }

    public static Resultado<EstructuraReporte> Crear(
        Guid enteId,
        string codigo,
        string versionManual,
        FormatoEstructuraReporte formato,
        string patronNombre,
        AplicabilidadEstructura aplicabilidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null,
        Guid? requiereEstructuraId = null,
        Guid? estructuraId = null)
    {
        var id = estructuraId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional("E-REP-EST-ID", "El identificador de la estructura es obligatorio.");
        }

        if (enteId == Guid.Empty)
        {
            return Error.Funcional("E-REP-EST-ENTE", "El ente regulador es obligatorio.");
        }

        var codigoLimpio = codigo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (codigoLimpio.Length == 0 || codigoLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-REP-EST-CODIGO", $"El código de la estructura es obligatorio y admite hasta {LongitudMaximaTexto} caracteres.");
        }

        var versionLimpia = versionManual?.Trim() ?? string.Empty;
        if (versionLimpia.Length == 0 || versionLimpia.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-REP-EST-VERSION", $"La versión del manual técnico es obligatoria y admite hasta {LongitudMaximaTexto} caracteres.");
        }

        var patronLimpio = patronNombre?.Trim() ?? string.Empty;
        if (patronLimpio.Length == 0 || patronLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-REP-EST-PATRON", $"El patrón de nombre del archivo es obligatorio y admite hasta {LongitudMaximaTexto} caracteres.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional("E-REP-EST-VIGENCIA", "La fecha de fin de vigencia no puede ser anterior al inicio de vigencia.");
        }

        if (requiereEstructuraId is { } req && (req == Guid.Empty || req == id))
        {
            return Error.Funcional("E-REP-EST-DEPENDENCIA", "La estructura requerida debe ser un identificador distinto de la propia estructura.");
        }

        return new EstructuraReporte(
            id,
            enteId,
            codigoLimpio,
            versionLimpia,
            formato,
            patronLimpio,
            aplicabilidad,
            requiereEstructuraId,
            vigenteDesde,
            vigenteHasta);
    }

    public static EstructuraReporte Reconstruir(
        Guid estructuraId,
        Guid enteId,
        string codigo,
        string versionManual,
        FormatoEstructuraReporte formato,
        string patronNombre,
        AplicabilidadEstructura aplicabilidad,
        Guid? requiereEstructuraId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta) =>
        new(
            estructuraId,
            enteId,
            codigo,
            versionManual,
            formato,
            patronNombre,
            aplicabilidad,
            requiereEstructuraId,
            vigenteDesde,
            vigenteHasta);

    public Resultado CerrarVigencia(DateOnly fechaFin)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional("E-DAT-004", "La vigencia de la estructura ya estaba cerrada.");
        }

        if (fechaFin < VigenteDesde)
        {
            return Error.Funcional("E-REP-EST-VIGENCIA", "La fecha de cierre de vigencia no puede ser anterior al inicio.");
        }

        VigenteHasta = fechaFin;
        return Resultado.Exito();
    }

    public string FormatoComoTexto() => Formato switch
    {
        FormatoEstructuraReporte.Zip => "ZIP",
        FormatoEstructuraReporte.ZipXmlMd5 => "ZIP_XML_MD5",
        FormatoEstructuraReporte.XmlUafe => "XML_UAFE",
        _ => throw new InvalidOperationException($"Formato no soportado: {Formato}."),
    };

    public string AplicabilidadComoTexto() => Aplicabilidad switch
    {
        AplicabilidadEstructura.Confirmada => "CONFIRMADA",
        AplicabilidadEstructura.Integracion => "INTEGRACION",
        AplicabilidadEstructura.NoAplica => "NO_APLICA",
        _ => throw new InvalidOperationException($"Aplicabilidad no soportada: {Aplicabilidad}."),
    };

    public static Resultado<FormatoEstructuraReporte> ParsearFormato(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "ZIP" => FormatoEstructuraReporte.Zip,
            "ZIP_XML_MD5" => FormatoEstructuraReporte.ZipXmlMd5,
            "XML_UAFE" => FormatoEstructuraReporte.XmlUafe,
            _ => Error.Funcional("E-REP-EST-FORMATO", "El formato de estructura debe ser ZIP, ZIP_XML_MD5 o XML_UAFE."),
        };

    public static Resultado<AplicabilidadEstructura> ParsearAplicabilidad(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "CONFIRMADA" => AplicabilidadEstructura.Confirmada,
            "INTEGRACION" => AplicabilidadEstructura.Integracion,
            "NO_APLICA" => AplicabilidadEstructura.NoAplica,
            _ => Error.Funcional("E-REP-EST-APLICABILIDAD", "La aplicabilidad debe ser CONFIRMADA, INTEGRACION o NO_APLICA."),
        };
}
