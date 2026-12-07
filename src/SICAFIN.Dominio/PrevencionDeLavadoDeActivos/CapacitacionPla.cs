using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>
/// Registro de asistencia a una capacitación de prevención (<c>pla_asistencia_capacitacion</c>;
/// <c>SCRUM-112 / CU-D11.5</c>).
/// </summary>
public sealed class AsistenciaCapacitacion
{
    public const string CodigoErrorDatos = "E-PLA-CAP-ASISTENTE";

    private AsistenciaCapacitacion(Guid capacitacionId, Guid contraparteId, bool aprobada)
    {
        CapacitacionId = capacitacionId;
        ContraparteId = contraparteId;
        Aprobada = aprobada;
    }

    public Guid CapacitacionId { get; }

    public Guid ContraparteId { get; }

    public bool Aprobada { get; }

    public static Resultado<AsistenciaCapacitacion> Crear(
        Guid capacitacionId,
        Guid contraparteId,
        bool aprobada)
    {
        if (capacitacionId == Guid.Empty || contraparteId == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "Los identificadores de la capacitación y de la contraparte asistente son obligatorios.");
        }

        return new AsistenciaCapacitacion(capacitacionId, contraparteId, aprobada);
    }

    public static AsistenciaCapacitacion Reconstruir(
        Guid capacitacionId,
        Guid contraparteId,
        bool aprobada) =>
        new(capacitacionId, contraparteId, aprobada);
}

/// <summary>
/// Capacitación ejecutada dentro de un plan anual PLA (<c>pla_capacitacion_pla</c>;
/// <c>SCRUM-112 / CU-D11.5</c>, <c>DEC-94</c>: constancia clase B sin bloqueos por horas).
/// </summary>
public sealed class CapacitacionPla
{
    public const int LongitudMaximaTema = 200;

    public const string CodigoErrorDatos = "E-PLA-CAP-DATOS";
    public const string CodigoErrorTema = "E-PLA-CAP-TEMA";
    public const string CodigoErrorFecha = "E-PLA-CAP-FECHA";
    public const string CodigoErrorHoras = "E-PLA-CAP-HORAS";
    public const string CodigoErrorAsistenteDuplicado = "E-PLA-CAP-ASISTENTE-DUPLICADO";

    private CapacitacionPla(
        Guid capacitacionId,
        Guid planPlaId,
        string tema,
        DateOnly fecha,
        int horas,
        IReadOnlyList<AsistenciaCapacitacion> asistentes)
    {
        CapacitacionId = capacitacionId;
        PlanPlaId = planPlaId;
        Tema = tema;
        Fecha = fecha;
        Horas = horas;
        Asistentes = asistentes;
    }

    public Guid CapacitacionId { get; }

    public Guid PlanPlaId { get; }

    public string Tema { get; }

    public DateOnly Fecha { get; }

    public int Horas { get; }

    public IReadOnlyList<AsistenciaCapacitacion> Asistentes { get; }

    public static Resultado<CapacitacionPla> Crear(
        Guid capacitacionId,
        Guid planPlaId,
        string? tema,
        DateOnly fecha,
        int horas,
        IReadOnlyList<(Guid ContraparteId, bool Aprobada)>? asistentes = null)
    {
        if (capacitacionId == Guid.Empty || planPlaId == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "Los identificadores de la capacitación y del plan anual son obligatorios.");
        }

        var temaValido = TextoObligatorio.Validar(
            tema,
            LongitudMaximaTema,
            CodigoErrorTema,
            "el tema de la capacitación");
        if (temaValido.EsFallo)
        {
            return temaValido.Error;
        }

        if (fecha == default)
        {
            return Error.Funcional(CodigoErrorFecha, "La fecha de la capacitación es obligatoria.");
        }

        if (horas < 0)
        {
            return Error.Funcional(CodigoErrorHoras, "Las horas de capacitación no pueden ser negativas.");
        }

        var listaAsistentes = new List<AsistenciaCapacitacion>();
        if (asistentes is { Count: > 0 })
        {
            var unicos = new HashSet<Guid>();
            foreach (var (contraparteId, aprobada) in asistentes)
            {
                var asistencia = AsistenciaCapacitacion.Crear(capacitacionId, contraparteId, aprobada);
                if (asistencia.EsFallo)
                {
                    return asistencia.Error;
                }

                if (!unicos.Add(contraparteId))
                {
                    return Error.Funcional(
                        CodigoErrorAsistenteDuplicado,
                        "No se puede registrar dos veces a la misma contraparte en la misma capacitación.");
                }

                listaAsistentes.Add(asistencia.Valor);
            }
        }

        return new CapacitacionPla(
            capacitacionId,
            planPlaId,
            temaValido.Valor,
            fecha,
            horas,
            listaAsistentes);
    }

    public static CapacitacionPla Reconstruir(
        Guid capacitacionId,
        Guid planPlaId,
        string tema,
        DateOnly fecha,
        int horas,
        IReadOnlyList<AsistenciaCapacitacion> asistentes) =>
        new(capacitacionId, planPlaId, tema, fecha, horas, asistentes);
}
