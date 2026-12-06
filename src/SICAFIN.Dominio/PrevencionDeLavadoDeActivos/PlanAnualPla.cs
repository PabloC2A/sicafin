using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>
/// Plan anual de prevención de lavado de activos (<c>pla_plan_anual_pla</c>;
/// <c>SCRUM-112 / CU-D11.5</c>, <c>SEPS-2025-0174</c>, <c>JPRF-T-2025-0158</c>).
/// </summary>
public sealed class PlanAnualPla
{
    public const int AnioMinimo = 2000;
    public const int AnioMaximo = 2100;

    public const string CodigoErrorDatos = "E-PLA-PLAN-DATOS";
    public const string CodigoErrorAnio = "E-PLA-PLAN-ANIO";

    private PlanAnualPla(
        Guid planPlaId,
        int anio,
        Guid oficialId,
        Guid? resolucionAprobacionId,
        Guid? archivoInformeAnualId)
    {
        PlanPlaId = planPlaId;
        Anio = anio;
        OficialId = oficialId;
        ResolucionAprobacionId = resolucionAprobacionId;
        ArchivoInformeAnualId = archivoInformeAnualId;
    }

    public Guid PlanPlaId { get; }

    public int Anio { get; }

    public Guid OficialId { get; }

    public Guid? ResolucionAprobacionId { get; }

    public Guid? ArchivoInformeAnualId { get; }

    public static Resultado<PlanAnualPla> Crear(
        Guid planPlaId,
        int anio,
        Guid oficialId,
        Guid? resolucionAprobacionId = null,
        Guid? archivoInformeAnualId = null)
    {
        if (planPlaId == Guid.Empty || oficialId == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "Los identificadores del plan anual y del oficial de cumplimiento son obligatorios.");
        }

        if (anio is < AnioMinimo or > AnioMaximo)
        {
            return Error.Funcional(
                CodigoErrorAnio,
                $"El año del plan anual debe estar entre {AnioMinimo} y {AnioMaximo}.");
        }

        if (resolucionAprobacionId == Guid.Empty || archivoInformeAnualId == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "Los identificadores opcionales de resolución o informe anual no pueden ser vacíos.");
        }

        return new PlanAnualPla(
            planPlaId,
            anio,
            oficialId,
            resolucionAprobacionId,
            archivoInformeAnualId);
    }

    public static PlanAnualPla Reconstruir(
        Guid planPlaId,
        int anio,
        Guid oficialId,
        Guid? resolucionAprobacionId,
        Guid? archivoInformeAnualId) =>
        new(planPlaId, anio, oficialId, resolucionAprobacionId, archivoInformeAnualId);

    public Resultado<PlanAnualPla> RegistrarEvidencia(
        Guid? resolucionAprobacionId,
        Guid? archivoInformeAnualId)
    {
        if (resolucionAprobacionId == Guid.Empty || archivoInformeAnualId == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "Los identificadores de resolución o informe anual no pueden ser vacíos.");
        }

        return new PlanAnualPla(
            PlanPlaId,
            Anio,
            OficialId,
            resolucionAprobacionId ?? ResolucionAprobacionId,
            archivoInformeAnualId ?? ArchivoInformeAnualId);
    }
}
