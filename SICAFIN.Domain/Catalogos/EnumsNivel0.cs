namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Tipos de conexión externa (c_external_service): a dónde salen papeles y avisos.
/// Los secretos (claves, tokens) viven en el SO, aquí solo endpoint y parámetros.
/// </summary>
public enum TipoServicioExterno
{
    Almacenamiento = 10,
    Mensajeria = 20,
    Correo = 30,
    Otro = 90
}

/// <summary>
/// Estado de una corrida de proceso (job_run_history): el cuaderno del velador.
/// </summary>
public enum EstadoEjecucion
{
    EnCurso = 0,
    Ok = 1,
    Fallo = 2
}
