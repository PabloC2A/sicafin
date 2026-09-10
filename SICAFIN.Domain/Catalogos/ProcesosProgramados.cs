using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de job: la lista de tareas de la noche
/// (interés mensual, mora diaria, balance). Sin motor automático:
/// el responsable las corre por caso de uso y cada corrida queda en bitácora.
/// </summary>
public sealed class ProcesoProgramado : EntidadBase
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public string ExpresionCron { get; private set; } = null!;
    public bool Activo { get; private set; } = true;
    public DateTime? UltimaEjecucion { get; private set; }
    public DateTime? ProximaEjecucion { get; private set; }

    private readonly List<ParametroProceso> _parametros = [];
    public IReadOnlyList<ParametroProceso> Parametros => _parametros.AsReadOnly();

    private ProcesoProgramado() { }

    public static ProcesoProgramado Crear(string nombre, string expresionCron, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del proceso es obligatorio.");
        ValidarCron(expresionCron);

        return new ProcesoProgramado
        {
            Nombre = nombre.Trim().ToUpperInvariant(),
            ExpresionCron = expresionCron.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            Activo = true
        };
    }

    public void ActualizarCron(string expresionCron, DateTime? proximaEjecucion = null)
    {
        ValidarCron(expresionCron);
        ExpresionCron = expresionCron.Trim();
        ProximaEjecucion = proximaEjecucion;
        ModificadoEn = DateTime.UtcNow;
    }

    public void RegistrarCorrida(DateTime fecha)
    {
        UltimaEjecucion = fecha;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Define o reemplaza un ingrediente del proceso (único por nombre).
    /// </summary>
    public void DefinirParametro(string nombre, string valor, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del parámetro es obligatorio.");

        var normalizado = nombre.Trim().ToUpperInvariant();
        var existente = _parametros.FirstOrDefault(p => p.Nombre == normalizado);
        if (existente is null)
            _parametros.Add(ParametroProceso.Crear(nombre, valor, descripcion));
        else
            existente.Actualizar(valor, descripcion);

        ModificadoEn = DateTime.UtcNow;
    }

    public void QuitarParametro(string nombre)
    {
        var normalizado = (nombre ?? string.Empty).Trim().ToUpperInvariant();
        var existente = _parametros.FirstOrDefault(p => p.Nombre == normalizado);
        if (existente is null)
            throw new DomainException($"El parámetro '{nombre}' no existe en el proceso.");

        _parametros.Remove(existente);
        ModificadoEn = DateTime.UtcNow;
    }

    public string? ValorParametro(string nombre)
    {
        var normalizado = (nombre ?? string.Empty).Trim().ToUpperInvariant();
        return _parametros.FirstOrDefault(p => p.Nombre == normalizado)?.Valor;
    }

    public void Activar()
    {
        Activo = true;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Desactivar()
    {
        Activo = false;
        ModificadoEn = DateTime.UtcNow;
    }

    private static void ValidarCron(string expresionCron)
    {
        if (string.IsNullOrWhiteSpace(expresionCron))
            throw new DomainException("La expresión cron del proceso es obligatoria.");

        var partes = expresionCron.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length is not (5 or 6))
            throw new DomainException("La expresión cron debe tener 5 o 6 campos (ej. '0 22 * * *').");
    }
}

/// <summary>
/// Traducción de job_run_history + batch_custom_job_parameters:
/// el cuaderno del velador. Solo se inserta y se finaliza;
/// nunca se edita ni se borra (prueba ante auditoría SEPS).
/// Parametros guarda el reproceso parcial (ej. {"loanIds":[...]}).
/// </summary>
public sealed class EjecucionProceso : EntidadBase
{
    public Guid ProcesoId { get; private set; }
    public DateTime Inicio { get; private set; }
    public DateTime? Fin { get; private set; }
    public EstadoEjecucion Estado { get; private set; } = EstadoEjecucion.EnCurso;
    public string? Error { get; private set; }
    public string? Parametros { get; private set; }

    private EjecucionProceso() { }

    public static EjecucionProceso Iniciar(Guid procesoId, string? parametros = null)
    {
        if (procesoId == Guid.Empty)
            throw new DomainException("La ejecución debe pertenecer a un proceso.");

        return new EjecucionProceso
        {
            ProcesoId = procesoId,
            Inicio = DateTime.UtcNow,
            Estado = EstadoEjecucion.EnCurso,
            Parametros = string.IsNullOrWhiteSpace(parametros) ? null : parametros.Trim()
        };
    }

    public void Finalizar(bool ok, string? error = null)
    {
        if (Estado != EstadoEjecucion.EnCurso)
            throw new DomainException("Solo se puede finalizar una ejecución en curso.");
        if (!ok && string.IsNullOrWhiteSpace(error))
            throw new DomainException("La ejecución fallida debe registrar el error.");

        Estado = ok ? EstadoEjecucion.Ok : EstadoEjecucion.Fallo;
        Error = string.IsNullOrWhiteSpace(error) ? null : error.Trim();
        Fin = DateTime.UtcNow;
        ModificadoEn = DateTime.UtcNow;
    }
}
