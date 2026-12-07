using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RegulacionYLimites;

/// <summary>Ámbito de integración normativa del artículo (<c>reg_articulo_norma.ambito</c>, <c>DEC-44</c>).</summary>
public enum AmbitoArticulo
{
    ExpresoCajas,
    IntegracionSfps,
    Supletorio,
}

/// <summary>
/// Artículo perteneciente a una norma regulatoria (<c>reg_articulo_norma</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>).
/// </summary>
public sealed class ArticuloNorma
{
    public const int LongitudMaximaNumero = 200;
    public const int LongitudMaximaResumen = 2000;

    private ArticuloNorma(
        Guid articuloId,
        Guid normaId,
        string numero,
        string textoResumen,
        EstadoVigenciaArticulo estadoVigencia,
        DateOnly? fechaDerogacion,
        Guid? normaDerogatoriaId,
        AmbitoArticulo ambito)
    {
        ArticuloId = articuloId;
        NormaId = normaId;
        Numero = numero;
        TextoResumen = textoResumen;
        EstadoVigencia = estadoVigencia;
        FechaDerogacion = fechaDerogacion;
        NormaDerogatoriaId = normaDerogatoriaId;
        Ambito = ambito;
    }

    public Guid ArticuloId { get; }

    public Guid NormaId { get; }

    public string Numero { get; }

    public string TextoResumen { get; }

    public EstadoVigenciaArticulo EstadoVigencia { get; private set; }

    public DateOnly? FechaDerogacion { get; private set; }

    public Guid? NormaDerogatoriaId { get; private set; }

    public AmbitoArticulo Ambito { get; }

    /// <summary>Crea un artículo normativo validando coherencia de vigencia, ámbito y derogación.</summary>
    public static Resultado<ArticuloNorma> Crear(
        Guid normaId,
        string numero,
        string textoResumen,
        EstadoVigenciaArticulo estadoVigencia,
        AmbitoArticulo ambito,
        DateOnly? fechaDerogacion = null,
        Guid? normaDerogatoriaId = null,
        Guid? articuloId = null)
    {
        var id = articuloId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional("E-REG-ART-ID", "El identificador del artículo no puede estar vacío.");
        }

        if (normaId == Guid.Empty)
        {
            return Error.Funcional("E-REG-ART-NORMA", "La norma del artículo es obligatoria.");
        }

        var numeroLimpio = numero?.Trim() ?? string.Empty;
        if (numeroLimpio.Length == 0 || numeroLimpio.Length > LongitudMaximaNumero)
        {
            return Error.Funcional("E-REG-ART-NUMERO", $"El número del artículo es obligatorio y admite hasta {LongitudMaximaNumero} caracteres.");
        }

        var resumenLimpio = textoResumen?.Trim() ?? string.Empty;
        if (resumenLimpio.Length == 0 || resumenLimpio.Length > LongitudMaximaResumen)
        {
            return Error.Funcional("E-REG-ART-RESUMEN", $"El resumen del artículo es obligatorio y admite hasta {LongitudMaximaResumen} caracteres.");
        }

        var esDerogado = estadoVigencia == EstadoVigenciaArticulo.Derogado;
        if (esDerogado && fechaDerogacion is null)
        {
            return Error.Funcional("E-REG-ART-DEROGACION", "Un artículo derogado requiere la fecha de derogación.");
        }

        if (!esDerogado && (fechaDerogacion is not null || normaDerogatoriaId is not null))
        {
            return Error.Funcional("E-REG-ART-DEROGACION", "Solo un artículo en estado DEROGADO puede registrar fecha o norma derogatoria.");
        }

        if (normaDerogatoriaId is { } der && der == Guid.Empty)
        {
            return Error.Funcional("E-REG-ART-DEROGATORIA", "La norma derogatoria debe ser un identificador válido.");
        }

        return new ArticuloNorma(
            id,
            normaId,
            numeroLimpio,
            resumenLimpio,
            estadoVigencia,
            fechaDerogacion,
            normaDerogatoriaId,
            ambito);
    }

    /// <summary>Reconstruye un artículo normativo desde <c>reg_articulo_norma</c>.</summary>
    public static ArticuloNorma Reconstruir(
        Guid articuloId,
        Guid normaId,
        string numero,
        string textoResumen,
        EstadoVigenciaArticulo estadoVigencia,
        DateOnly? fechaDerogacion,
        Guid? normaDerogatoriaId,
        AmbitoArticulo ambito) =>
        new(
            articuloId,
            normaId,
            numero,
            textoResumen,
            estadoVigencia,
            fechaDerogacion,
            normaDerogatoriaId,
            ambito);

    /// <summary>
    /// Deroga el artículo indicando su fecha de derogación y la norma derogatoria (<c>CU-D12.7</c> Flujo 2a / <c>CA-2</c>).
    /// Si aún fundamenta parámetros vigentes (<paramref name="tieneParametrosVigentes"/>), rechaza con <c>E-REG-004</c> (<c>DEC-65</c>).
    /// </summary>
    public Resultado Derogar(
        DateOnly fechaDerogacion,
        Guid normaDerogatoriaId,
        bool tieneParametrosVigentes = false)
    {
        if (EstadoVigencia == EstadoVigenciaArticulo.Derogado)
        {
            return Error.Funcional("E-REG-ART-YA-DEROGADO", "El artículo ya se encuentra derogado.");
        }

        if (normaDerogatoriaId == Guid.Empty)
        {
            return Error.Funcional("E-REG-ART-DEROGATORIA", "La norma derogatoria es obligatoria.");
        }

        if (tieneParametrosVigentes)
        {
            return Error.Funcional("E-REG-004", "Cierre antes la vigencia de los parámetros que fundamenta (DEC-65).");
        }

        EstadoVigencia = EstadoVigenciaArticulo.Derogado;
        FechaDerogacion = fechaDerogacion;
        NormaDerogatoriaId = normaDerogatoriaId;
        return Resultado.Exito();
    }

    public string EstadoVigenciaComoTexto() => EstadoVigencia switch
    {
        EstadoVigenciaArticulo.Vigente => "VIGENTE",
        EstadoVigenciaArticulo.Derogado => "DEROGADO",
        EstadoVigenciaArticulo.Reformado => "REFORMADO",
        _ => throw new InvalidOperationException($"Estado de vigencia no soportado: {EstadoVigencia}."),
    };

    public string AmbitoComoTexto() => Ambito switch
    {
        AmbitoArticulo.ExpresoCajas => "EXPRESO_CAJAS",
        AmbitoArticulo.IntegracionSfps => "INTEGRACION_SFPS",
        AmbitoArticulo.Supletorio => "SUPLETORIO",
        _ => throw new InvalidOperationException($"Ámbito de artículo no soportado: {Ambito}."),
    };

    public static Resultado<EstadoVigenciaArticulo> ParsearEstadoVigencia(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Error.Funcional("E-REG-ART-ESTADO", "El estado de vigencia del artículo es obligatorio.");
        }

        return texto.Trim().ToUpperInvariant() switch
        {
            "VIGENTE" => EstadoVigenciaArticulo.Vigente,
            "DEROGADO" => EstadoVigenciaArticulo.Derogado,
            "REFORMADO" => EstadoVigenciaArticulo.Reformado,
            _ => Error.Funcional("E-REG-ART-ESTADO", "El estado de vigencia debe ser VIGENTE, DEROGADO o REFORMADO."),
        };
    }

    public static Resultado<AmbitoArticulo> ParsearAmbito(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Error.Funcional("E-REG-ART-AMBITO", "El ámbito del artículo es obligatorio.");
        }

        return texto.Trim().ToUpperInvariant() switch
        {
            "EXPRESO_CAJAS" => AmbitoArticulo.ExpresoCajas,
            "INTEGRACION_SFPS" => AmbitoArticulo.IntegracionSfps,
            "SUPLETORIO" => AmbitoArticulo.Supletorio,
            _ => Error.Funcional("E-REG-ART-AMBITO", "El ámbito debe ser EXPRESO_CAJAS, INTEGRACION_SFPS o SUPLETORIO."),
        };
    }
}
