using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>Resultado de la evaluación de composición de un órgano frente a su grupo vigente.</summary>
public sealed record ComposicionOrganoResultado(
    bool Evaluable,
    bool Cumple,
    int Exigidos,
    int Principales,
    int Suplentes);

/// <summary>Validaciones de los requisitos de un dignatario y composición de órganos.</summary>
public sealed class VerificadorRequisitosCargo
{
    /// <summary>Exige una observación cuando se registra que un requisito no se cumple.</summary>
    public static Resultado ValidarObservacion(bool cumple, string? observacion) =>
        !cumple && string.IsNullOrWhiteSpace(observacion)
            ? Resultado.Fallo(Error.Funcional("E-GOB-OBSERVACION", "Ingrese una observación cuando el requisito no se cumple."))
            : Resultado.Exito();

    /// <summary>
    /// Calcula los requisitos vigentes aplicables al dignatario que permanecen pendientes
    /// (sin verificación o cuya última verificación registra <c>Cumple = false</c>).
    /// </summary>
    public static IReadOnlyList<RequisitoCargo> Pendientes(
        Dignatario dignatario,
        GrupoCaja grupo,
        DateOnly fecha,
        IEnumerable<VerificacionRequisito> verificaciones)
    {
        ArgumentNullException.ThrowIfNull(dignatario);
        ArgumentNullException.ThrowIfNull(grupo);
        ArgumentNullException.ThrowIfNull(verificaciones);

        var cargoAplicable = dignatario.CargoRequisitoAplicable();
        if (cargoAplicable is null)
        {
            return [];
        }

        var ultimaPorRequisito = new Dictionary<Guid, VerificacionRequisito>();
        foreach (var v in verificaciones)
        {
            if (v.DignatarioId != dignatario.DignatarioId)
            {
                continue;
            }

            if (!ultimaPorRequisito.TryGetValue(v.RequisitoId, out var previa) || v.Fecha >= previa.Fecha)
            {
                ultimaPorRequisito[v.RequisitoId] = v;
            }
        }

        return grupo.Requisitos(cargoAplicable, fecha)
            .Where(r => !ultimaPorRequisito.TryGetValue(r.RequisitoId, out var ultima) || !ultima.Cumple)
            .ToArray();
    }

    /// <summary>
    /// Evalúa si la composición de vocales principales y suplentes del órgano cumple los mínimos
    /// legales del grupo vigente (<c>SEPS-2025-0148</c> Arts. 49 y 50).
    /// </summary>
    public static bool ComposicionCumple(Organo organo, GrupoCaja grupo, int principales, int suplentes) =>
        EvaluarComposicion(organo, grupo, principales, suplentes).Cumple;

    /// <summary>
    /// Evalúa y detalla la composición de vocales principales y suplentes de un órgano frente al
    /// grupo vigente de la caja.
    /// </summary>
    public static ComposicionOrganoResultado EvaluarComposicion(
        Organo organo,
        GrupoCaja grupo,
        int principales,
        int suplentes)
    {
        ArgumentNullException.ThrowIfNull(organo);
        ArgumentNullException.ThrowIfNull(grupo);

        if (organo.Tipo is not (TipoOrgano.Directivo or TipoOrgano.Control))
        {
            return new ComposicionOrganoResultado(
                Evaluable: false,
                Cumple: true,
                Exigidos: 0,
                Principales: Math.Max(0, principales),
                Suplentes: Math.Max(0, suplentes));
        }

        var exigidos = organo.Tipo == TipoOrgano.Directivo
            ? grupo.VocalesDirectivo
            : grupo.VocalesControl;

        var cumple = principales >= 0
            && suplentes >= 0
            && principales == exigidos
            && suplentes == exigidos;

        return new ComposicionOrganoResultado(
            Evaluable: true,
            Cumple: cumple,
            Exigidos: exigidos,
            Principales: principales,
            Suplentes: suplentes);
    }

    /// <summary>Indica si el dignatario cumple todos los requisitos vigentes exigibles a la fecha.</summary>
    public static bool CumpleTodos(
        Dignatario dignatario,
        GrupoCaja grupo,
        DateOnly fecha,
        IEnumerable<VerificacionRequisito> verificaciones) =>
        Pendientes(dignatario, grupo, fecha, verificaciones).Count == 0;

    /// <summary>
    /// Calcula la fecha límite contando días término desde <paramref name="fechaInicio"/>,
    /// excluyendo fines de semana y los feriados vigentes en <c>reg_feriado</c>.
    /// </summary>
    public static Resultado<DateOnly> CalcularFechaLimiteDiasTermino(
        DateOnly fechaInicio,
        int diasTermino,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null)
    {
        if (fechaInicio == default)
        {
            return Error.Funcional("E-GOB-FECHA-INVALIDA", "La fecha base para calcular el plazo es obligatoria.");
        }

        if (diasTermino <= 0)
        {
            return Error.Funcional("E-REG-PARAMETRO-INVALIDO", "El plazo en días término debe ser mayor a cero.");
        }

        var contados = 0;
        var cursor = fechaInicio;
        while (contados < diasTermino)
        {
            cursor = cursor.AddDays(1);
            if (cursor.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            if (feriadosVigentes is not null && feriadosVigentes.Contains(cursor))
            {
                continue;
            }

            contados++;
        }

        return cursor;
    }
}
