using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.PrevencionLavado;

/// <summary>Registro de consulta contra una lista de control (<c>pla_consulta_lista</c>).</summary>
public sealed class ConsultaLista
{
    private ConsultaLista(
        Guid consultaListaId,
        Guid personaId,
        Guid listaId,
        DateOnly fechaLista,
        DateTimeOffset fechaConsultaUtc,
        bool coincidencia,
        Guid responsableId,
        Guid? archivoId)
    {
        ConsultaListaId = consultaListaId;
        PersonaId = personaId;
        ListaId = listaId;
        FechaLista = fechaLista;
        FechaConsultaUtc = fechaConsultaUtc;
        Coincidencia = coincidencia;
        ResponsableId = responsableId;
        ArchivoId = archivoId;
    }

    public Guid ConsultaListaId { get; }

    public Guid PersonaId { get; }

    public Guid ListaId { get; }

    public DateOnly FechaLista { get; }

    public DateTimeOffset FechaConsultaUtc { get; }

    public bool Coincidencia { get; }

    public Guid ResponsableId { get; }

    public Guid? ArchivoId { get; }

    public static Resultado<ConsultaLista> Crear(
        Guid consultaListaId,
        Guid personaId,
        Guid listaId,
        DateOnly fechaLista,
        DateTimeOffset fechaConsultaUtc,
        bool coincidencia,
        Guid responsableId,
        Guid? archivoId)
    {
        if (fechaConsultaUtc == default || consultaListaId == Guid.Empty || personaId == Guid.Empty || listaId == Guid.Empty ||
            responsableId == Guid.Empty || archivoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PLA-CONSULTA-LISTA-DATOS",
                "Los identificadores de la consulta de listas de control no son válidos.");
        }

        if (fechaLista == default)
        {
            return Error.Funcional(
                "E-PLA-CONSULTA-LISTA-FECHA",
                "La fecha de versión de la lista consultada es obligatoria.");
        }

        return new ConsultaLista(
            consultaListaId,
            personaId,
            listaId,
            fechaLista,
            fechaConsultaUtc.ToUniversalTime(),
            coincidencia,
            responsableId,
            archivoId);
    }
}
