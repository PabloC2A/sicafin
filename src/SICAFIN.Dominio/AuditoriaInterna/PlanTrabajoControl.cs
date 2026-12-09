using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.AuditoriaInterna;

/// <summary>
/// Plan anual de trabajo de control y auditoría (<c>aud_plan_trabajo_control</c>, <c>SCRUM-119</c>).
/// Registro inmutable una vez persistido.
/// </summary>
public sealed class PlanTrabajoControl
{
    public const string CodigoErrorDatos = "E-AUD-DATOS-PLAN";

    private const int AnioMinimo = 2000;
    private const int AnioMaximo = 2100;
    private const int LongitudMaximaActividades = 2000;

    private PlanTrabajoControl(
        Guid planControlId,
        int anio,
        string actividades,
        Guid? resolucionId)
    {
        PlanControlId = planControlId;
        Anio = anio;
        Actividades = actividades;
        ResolucionId = resolucionId;
    }

    /// <summary>Identificador único UUID v7 del plan de trabajo de control.</summary>
    public Guid PlanControlId { get; }

    /// <summary>Año de vigencia del plan de trabajo.</summary>
    public int Anio { get; }

    /// <summary>Descripción de actividades planificadas.</summary>
    public string Actividades { get; }

    /// <summary>Resolución del órgano que aprobó el plan, cuando aplica (<c>gob_resolucion_organo</c>).</summary>
    public Guid? ResolucionId { get; }

    /// <summary>Crea un nuevo plan de trabajo de control validando sus invariantes.</summary>
    public static Resultado<PlanTrabajoControl> Crear(
        int anio,
        string? actividades,
        Guid? resolucionId = null,
        Guid? planControlId = null)
    {
        var id = planControlId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del plan de trabajo es obligatorio.");
        }

        if (anio is < AnioMinimo or > AnioMaximo)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El año del plan de trabajo debe encontrarse entre 2000 y 2100.");
        }

        if (string.IsNullOrWhiteSpace(actividades))
        {
            return Error.Funcional(CodigoErrorDatos, "Las actividades del plan de trabajo son obligatorias.");
        }

        var actividadesNormalizadas = actividades.Trim();
        if (actividadesNormalizadas.Length > LongitudMaximaActividades)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "Las actividades del plan de trabajo superan los 2000 caracteres permitidos.");
        }

        if (resolucionId.HasValue && resolucionId.Value == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La resolución vinculada al plan no puede ser un UUID vacío.");
        }

        return new PlanTrabajoControl(id, anio, actividadesNormalizadas, resolucionId);
    }

    /// <summary>Reconstruye un plan de trabajo de control desde persistencia.</summary>
    public static PlanTrabajoControl Reconstruir(
        Guid planControlId,
        int anio,
        string actividades,
        Guid? resolucionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actividades);
        return new PlanTrabajoControl(planControlId, anio, actividades.Trim(), resolucionId);
    }
}
