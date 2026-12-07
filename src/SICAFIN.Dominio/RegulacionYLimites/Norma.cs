using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RegulacionYLimites;

/// <summary>Clasificación de instrumentos normativos de <c>reg_norma.tipo_norma</c>.</summary>
public enum TipoNorma
{
    Constitucion,
    Tratado,
    LeyOrganica,
    LeyOrdinaria,
    Reglamento,
    Resolucion,
    OficioCircular,
    Estatuto,
    Manual,
    Politica,
}

/// <summary>
/// Instrumento normativo aplicable a la caja de ahorro o caja comunal
/// (<c>reg_norma</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>).
/// </summary>
public sealed class Norma
{
    public const int LongitudMaximaUbicacion = 200;
    public const int LongitudMaximaNumero = 200;
    public const int LongitudMaximaTitulo = 2000;
    public const int LongitudMaximaRegistroOficial = 60;
    public const int LongitudMaximaUrlFuente = 500;

    private Norma(
        Guid normaId,
        Guid enteId,
        int nivelJerarquico,
        TipoNorma tipoNorma,
        Guid? normaSuperiorId,
        string ubicacionCodificacion,
        string numero,
        string titulo,
        DateOnly fechaExpedicion,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string registroOficial,
        string urlFuente)
    {
        NormaId = normaId;
        EnteId = enteId;
        NivelJerarquico = nivelJerarquico;
        TipoNorma = tipoNorma;
        NormaSuperiorId = normaSuperiorId;
        UbicacionCodificacion = ubicacionCodificacion;
        Numero = numero;
        Titulo = titulo;
        FechaExpedicion = fechaExpedicion;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        RegistroOficial = registroOficial;
        UrlFuente = urlFuente;
    }

    public Guid NormaId { get; }

    public Guid EnteId { get; }

    public int NivelJerarquico { get; }

    public TipoNorma TipoNorma { get; }

    public Guid? NormaSuperiorId { get; }

    public string UbicacionCodificacion { get; }

    public string Numero { get; }

    public string Titulo { get; }

    public DateOnly FechaExpedicion { get; }

    public DateOnly VigenteDesde { get; }

    public DateOnly? VigenteHasta { get; private set; }

    public string RegistroOficial { get; }

    public string UrlFuente { get; }

    /// <summary>Crea una norma validando invariantes de jerarquía, vigencia y metadatos.</summary>
    public static Resultado<Norma> Crear(
        Guid enteId,
        int nivelJerarquico,
        TipoNorma tipoNorma,
        Guid? normaSuperiorId,
        string ubicacionCodificacion,
        string numero,
        string titulo,
        DateOnly fechaExpedicion,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string registroOficial,
        string urlFuente,
        Guid? normaId = null)
    {
        var id = normaId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional("E-REG-NORMA-ID", "El identificador de la norma no puede estar vacío.");
        }

        if (enteId == Guid.Empty)
        {
            return Error.Funcional("E-REG-NORMA-ENTE", "El ente regulador de la norma es obligatorio.");
        }

        if (nivelJerarquico < 0)
        {
            return Error.Funcional("E-REG-NORMA-NIVEL", "El nivel jerárquico de la norma debe ser mayor o igual a cero.");
        }

        if (normaSuperiorId is { } sup && (sup == Guid.Empty || sup == id))
        {
            return Error.Funcional("E-REG-NORMA-SUPERIOR", "La norma superior debe ser un identificador válido distinto de la propia norma.");
        }

        var ubicacionLimpia = ubicacionCodificacion?.Trim() ?? string.Empty;
        if (ubicacionLimpia.Length == 0 || ubicacionLimpia.Length > LongitudMaximaUbicacion)
        {
            return Error.Funcional("E-REG-NORMA-UBICACION", $"La ubicación de codificación es obligatoria y admite hasta {LongitudMaximaUbicacion} caracteres.");
        }

        var numeroLimpio = numero?.Trim() ?? string.Empty;
        if (numeroLimpio.Length == 0 || numeroLimpio.Length > LongitudMaximaNumero)
        {
            return Error.Funcional("E-REG-NORMA-NUMERO", $"El número de la norma es obligatorio y admite hasta {LongitudMaximaNumero} caracteres.");
        }

        var tituloLimpio = titulo?.Trim() ?? string.Empty;
        if (tituloLimpio.Length == 0 || tituloLimpio.Length > LongitudMaximaTitulo)
        {
            return Error.Funcional("E-REG-NORMA-TITULO", $"El título de la norma es obligatorio y admite hasta {LongitudMaximaTitulo} caracteres.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional("E-REG-NORMA-VIGENCIA", "La fecha de fin de vigencia no puede ser anterior a la fecha de inicio.");
        }

        var registroLimpio = registroOficial?.Trim() ?? string.Empty;
        if (registroLimpio.Length == 0 || registroLimpio.Length > LongitudMaximaRegistroOficial)
        {
            return Error.Funcional("E-REG-NORMA-RO", $"La referencia del Registro Oficial es obligatoria y admite hasta {LongitudMaximaRegistroOficial} caracteres.");
        }

        var urlLimpia = urlFuente?.Trim() ?? string.Empty;
        if (urlLimpia.Length == 0 || urlLimpia.Length > LongitudMaximaUrlFuente)
        {
            return Error.Funcional("E-REG-NORMA-URL", $"La URL fuente es obligatoria y admite hasta {LongitudMaximaUrlFuente} caracteres.");
        }

        return new Norma(
            id,
            enteId,
            nivelJerarquico,
            tipoNorma,
            normaSuperiorId,
            ubicacionLimpia,
            numeroLimpio,
            tituloLimpio,
            fechaExpedicion,
            vigenteDesde,
            vigenteHasta,
            registroLimpio,
            urlLimpia);
    }

    /// <summary>Reconstruye una norma desde <c>reg_norma</c>.</summary>
    public static Norma Reconstruir(
        Guid normaId,
        Guid enteId,
        int nivelJerarquico,
        TipoNorma tipoNorma,
        Guid? normaSuperiorId,
        string ubicacionCodificacion,
        string numero,
        string titulo,
        DateOnly fechaExpedicion,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string registroOficial,
        string urlFuente) =>
        new(
            normaId,
            enteId,
            nivelJerarquico,
            tipoNorma,
            normaSuperiorId,
            ubicacionCodificacion,
            numero,
            titulo,
            fechaExpedicion,
            vigenteDesde,
            vigenteHasta,
            registroOficial,
            urlFuente);

    /// <summary>
    /// Determina si esta norma prevalece estrictamente por jerarquía sobre <paramref name="otra"/>
    /// (Constitución Art. 425: menor <see cref="NivelJerarquico"/> implica mayor jerarquía).
    /// Entre normas del mismo nivel retorna <see langword="false"/> porque decide una persona.
    /// </summary>
    public bool PrevaleceSobre(Norma otra)
    {
        ArgumentNullException.ThrowIfNull(otra);
        return NivelJerarquico < otra.NivelJerarquico;
    }

    /// <summary>
    /// Propone qué norma prevalece por jerarquía frente a <paramref name="otra"/>;
    /// retorna <see langword="null"/> cuando ambas tienen el mismo nivel jerárquico y debe decidir una persona.
    /// </summary>
    public Guid? ProponerPrevalenciaSobre(Norma otra)
    {
        ArgumentNullException.ThrowIfNull(otra);
        if (NivelJerarquico < otra.NivelJerarquico)
        {
            return NormaId;
        }

        if (NivelJerarquico > otra.NivelJerarquico)
        {
            return otra.NormaId;
        }

        return null;
    }

    /// <summary>Cierra la vigencia de la norma cuando aún permanece abierta.</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional("E-DAT-004", "La vigencia de la norma ya estaba cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional("E-REG-NORMA-VIGENCIA", "La fecha de cierre no puede ser anterior a la fecha de inicio de vigencia.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    public string TipoNormaComoTexto() => TipoNorma switch
    {
        TipoNorma.Constitucion => "CONSTITUCION",
        TipoNorma.Tratado => "TRATADO",
        TipoNorma.LeyOrganica => "LEY_ORGANICA",
        TipoNorma.LeyOrdinaria => "LEY_ORDINARIA",
        TipoNorma.Reglamento => "REGLAMENTO",
        TipoNorma.Resolucion => "RESOLUCION",
        TipoNorma.OficioCircular => "OFICIO_CIRCULAR",
        TipoNorma.Estatuto => "ESTATUTO",
        TipoNorma.Manual => "MANUAL",
        TipoNorma.Politica => "POLITICA",
        _ => throw new InvalidOperationException($"Tipo de norma no soportado: {TipoNorma}."),
    };

    public static Resultado<TipoNorma> ParsearTipoNorma(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Error.Funcional("E-REG-NORMA-TIPO", "El tipo de norma es obligatorio.");
        }

        return texto.Trim().ToUpperInvariant() switch
        {
            "CONSTITUCION" => TipoNorma.Constitucion,
            "TRATADO" => TipoNorma.Tratado,
            "LEY_ORGANICA" => TipoNorma.LeyOrganica,
            "LEY_ORDINARIA" => TipoNorma.LeyOrdinaria,
            "REGLAMENTO" => TipoNorma.Reglamento,
            "RESOLUCION" => TipoNorma.Resolucion,
            "OFICIO_CIRCULAR" => TipoNorma.OficioCircular,
            "ESTATUTO" => TipoNorma.Estatuto,
            "MANUAL" => TipoNorma.Manual,
            "POLITICA" => TipoNorma.Politica,
            _ => Error.Funcional("E-REG-NORMA-TIPO", "El tipo de norma no es válido."),
        };
    }
}
