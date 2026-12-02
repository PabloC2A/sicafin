namespace SICAFIN.Escritorio.Controles.Formularios;

/// <summary>Modo de disparo para cajas de búsqueda y barras de filtros.</summary>
public enum ModoBusqueda
{
    /// <summary>La consulta se ejecuta de forma explícita al pulsar el botón o presionar Enter.</summary>
    Explicito,

    /// <summary>El filtrado ocurre de manera continua mientras el operador escribe.</summary>
    Automatico,
}
