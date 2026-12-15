using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.PrevencionLavado;

/// <summary>Control list header (<c>pla_lista_control</c>).</summary>
public sealed class ListaControl
{
    public const int LongitudMaximaFuente = 200;

    private ListaControl(Guid listaId, string fuente, DateOnly fechaVersion)
    {
        ListaId = listaId;
        Fuente = fuente;
        FechaVersion = fechaVersion;
    }

    public Guid ListaId { get; }

    public string Fuente { get; }

    public DateOnly FechaVersion { get; }

    public static Resultado<ListaControl> Crear(Guid listaId, string? fuente, DateOnly fechaVersion)
    {
        if (listaId == Guid.Empty)
        {
            return Error.Funcional("E-PLA-LISTA-ID", "Indique el identificador de la lista de control.");
        }

        var fuenteValida = TextoObligatorio.Validar(fuente, LongitudMaximaFuente, "E-PLA-LISTA-FUENTE", "la fuente de la lista");
        if (fuenteValida.EsFallo)
        {
            return fuenteValida.Error;
        }

        return fechaVersion == default
            ? Error.Funcional("E-PLA-LISTA-VERSION", "Ingrese la fecha de la versión de la lista en formato aaaa-mm-dd.")
            : new ListaControl(listaId, fuenteValida.Valor, fechaVersion);
    }
}
