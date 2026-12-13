using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.PrevencionLavado;

/// <summary>Money laundering alert signal and its typology (<c>pla_senal_alerta</c>).</summary>
public sealed class SenalAlerta
{
    public const int LongitudMaximaCodigo = 200;
    public const int LongitudMaximaTexto = 2000;

    private SenalAlerta(Guid senalId, string codigo, string descripcion, string tipologia)
    {
        SenalId = senalId;
        Codigo = codigo;
        Descripcion = descripcion;
        Tipologia = tipologia;
    }

    public Guid SenalId { get; }

    public string Codigo { get; }

    public string Descripcion { get; }

    public string Tipologia { get; }

    public static Resultado<SenalAlerta> Crear(Guid senalId, string? codigo, string? descripcion, string? tipologia)
    {
        if (senalId == Guid.Empty)
        {
            return Error.Funcional("E-PLA-SENAL-ID", "Indique el identificador de la señal de alerta.");
        }

        var codigoValido = TextoObligatorio.Validar(codigo, LongitudMaximaCodigo, "E-PLA-SENAL-CODIGO", "el código de la señal");
        if (codigoValido.EsFallo)
        {
            return codigoValido.Error;
        }

        var descripcionValida = TextoObligatorio.Validar(
            descripcion, LongitudMaximaTexto, "E-PLA-SENAL-DESCRIPCION", "la descripción de la señal");
        if (descripcionValida.EsFallo)
        {
            return descripcionValida.Error;
        }

        var tipologiaValida = TextoObligatorio.Validar(
            tipologia, LongitudMaximaTexto, "E-PLA-SENAL-TIPOLOGIA", "la tipología de la señal");
        return tipologiaValida.EsFallo
            ? tipologiaValida.Error
            : new SenalAlerta(senalId, codigoValido.Valor.ToUpperInvariant(), descripcionValida.Valor, tipologiaValida.Valor);
    }
}
