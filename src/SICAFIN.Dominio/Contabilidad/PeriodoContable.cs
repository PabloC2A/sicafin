using SICAFIN.Dominio.Comun;



namespace SICAFIN.Dominio.Contabilidad;

/// <summary>Estados de la máquina de estados para <c>con_periodo_contable</c>.</summary>
public enum EstadoPeriodoContable
{
    Abierto,
    Cerrado,
    B11Validado,
    ReportesEnviados,
}

/// <summary>
/// Entidad raíz de agregado del periodo contable mensual (<c>con_periodo_contable</c>).
/// Un periodo cerrado no se reabre.
/// </summary>
public sealed class PeriodoContable
{
    private PeriodoContable(
        Guid periodoContableId,
        Guid ejercicioId,
        int anio,
        int mes,
        EstadoPeriodoContable estado,
        Guid? cerradoPor,
        DateTimeOffset? fechaCierre,
        DateTimeOffset? fechaValidacionB11)
    {
        PeriodoContableId = periodoContableId;
        EjercicioId = ejercicioId;
        Anio = anio;
        Mes = mes;
        Estado = estado;
        CerradoPor = cerradoPor;
        FechaCierre = fechaCierre;
        FechaValidacionB11 = fechaValidacionB11;
    }

    /// <summary>Identificador único del periodo contable.</summary>
    public Guid PeriodoContableId { get; }

    /// <summary>Identificador del ejercicio contable al que pertenece el periodo.</summary>
    public Guid EjercicioId { get; }

    /// <summary>Año del ejercicio contable.</summary>
    public int Anio { get; }

    /// <summary>Mes del periodo contable (1 a 12).</summary>
    public int Mes { get; }

    /// <summary>Estado vigente del periodo según la máquina de estados.</summary>
    public EstadoPeriodoContable Estado { get; private set; }

    /// <summary>Usuario contador que ejecutó el cierre del periodo.</summary>
    public Guid? CerradoPor { get; private set; }

    /// <summary>Instante UTC en el que se cerró el periodo.</summary>
    public DateTimeOffset? FechaCierre { get; private set; }

    /// <summary>Instante UTC de validación del balance B11, si aplica.</summary>
    public DateTimeOffset? FechaValidacionB11 { get; }

    /// <summary>Último día calendario del mes correspondiente al periodo.</summary>
    public DateOnly FechaCorte => new(Anio, Mes, DateTime.DaysInMonth(Anio, Mes));

    /// <summary>Primer día calendario del mes correspondiente al periodo.</summary>
    public DateOnly FechaInicio => new(Anio, Mes, 1);

    /// <summary>Indica si corresponde al cierre de diciembre (el siguiente periodo lo abre).</summary>
    public bool EsDiciembre => Mes == 12;

    /// <summary>Representación literal del estado en SQLite.</summary>
    public string EstadoSqlite => Estado switch
    {
        EstadoPeriodoContable.Abierto => "ABIERTO",
        EstadoPeriodoContable.Cerrado => "CERRADO",
        EstadoPeriodoContable.B11Validado => "B11_VALIDADO",
        EstadoPeriodoContable.ReportesEnviados => "REPORTES_ENVIADOS",
        _ => throw new InvalidOperationException($"Estado de periodo no soportado: {Estado}."),
    };

    /// <summary>Crea un nuevo periodo contable en estado abierto.</summary>
    public static Resultado<PeriodoContable> CrearAbierto(
        Guid ejercicioId,
        int anio,
        int mes,
        Guid? periodoContableId = null)
    {
        if (ejercicioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del ejercicio contable no es válido.");
        }

        if (anio is < 2000 or > 2100)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El año del periodo contable debe estar entre 2000 y 2100.");
        }

        if (mes is < 1 or > 12)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El mes del periodo contable debe estar entre 1 y 12.");
        }

        var id = periodoContableId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del periodo contable no es válido.");
        }

        return new PeriodoContable(
            id,
            ejercicioId,
            anio,
            mes,
            EstadoPeriodoContable.Abierto,
            cerradoPor: null,
            fechaCierre: null,
            fechaValidacionB11: null);
    }

    /// <summary>Rehidrata un periodo contable desde persistencia.</summary>
    public static Resultado<PeriodoContable> Rehidratar(
        Guid periodoContableId,
        Guid ejercicioId,
        int anio,
        int mes,
        string estadoSqlite,
        Guid? cerradoPor,
        DateTimeOffset? fechaCierre,
        DateTimeOffset? fechaValidacionB11)
    {
        if (periodoContableId == Guid.Empty || ejercicioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los identificadores del periodo contable no son válidos.");
        }

        if (mes is < 1 or > 12)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El mes del periodo contable debe estar entre 1 y 12.");
        }

        if (anio is < 2000 or > 2100)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El año del periodo contable debe estar entre 2000 y 2100.");
        }

        var estado = ParsearEstado(estadoSqlite);
        if (estado is null)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, $"El estado de periodo contable '{estadoSqlite}' no es válido.");
        }

        return new PeriodoContable(
            periodoContableId,
            ejercicioId,
            anio,
            mes,
            estado.Value,
            cerradoPor,
            fechaCierre,
            fechaValidacionB11);
    }

    /// <summary>
    /// Cierra el periodo contable de forma irreversible verificando la máquina de estados,
    /// la ausencia de asientos en borrador y el cuadre exacto de auxiliares con la contabilidad.
    /// </summary>
    public Resultado Cerrar(
        Guid usuarioId,
        DateTimeOffset fechaCierreUtc,
        int asientosEnBorrador,
        bool integridadAprobada,
        bool auxiliaresCuadrados)
    {
        if (usuarioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El usuario que cierra el periodo contable es obligatorio.");
        }

        if (Estado != EstadoPeriodoContable.Abierto)
        {
            return Error.Funcional(
                CodigosError.Con015,
                "Solo se puede cerrar un periodo contable abierto; un periodo cerrado no se reabre.");
        }

        if (asientosEnBorrador > 0)
        {
            return Error.Funcional(
                CodigosError.Con016,
                "No se puede cerrar el periodo contable mientras existan asientos en borrador.");
        }

        if (!integridadAprobada)
        {
            return Error.Funcional(
                "E-CON-CUADRE",
                "No se puede cerrar el periodo contable porque existen transacciones sin asiento contable aprobado.");
        }

        if (!auxiliaresCuadrados)
        {
            return Error.Funcional(
                "E-CON-CUADRE",
                "No se puede cerrar el periodo contable porque existen diferencias entre los auxiliares y el mayor contable.");
        }

        Estado = EstadoPeriodoContable.Cerrado;
        CerradoPor = usuarioId;
        FechaCierre = fechaCierreUtc.ToUniversalTime();
        return Resultado.Exito();
    }

    /// <summary>Devuelve el número del mes siguiente dentro del mismo ejercicio, o <see langword="null"/> si es diciembre.</summary>
    public int? SiguienteMesEnEjercicio() => Mes < 12 ? Mes + 1 : null;

    private static EstadoPeriodoContable? ParsearEstado(string estadoSqlite) => estadoSqlite switch
    {
        "ABIERTO" => EstadoPeriodoContable.Abierto,
        "CERRADO" => EstadoPeriodoContable.Cerrado,
        "B11_VALIDADO" => EstadoPeriodoContable.B11Validado,
        "REPORTES_ENVIADOS" => EstadoPeriodoContable.ReportesEnviados,
        _ => null,
    };
}
