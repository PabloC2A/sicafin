using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>
/// Reporte de Operación Sospechosa (ROS) registrado en <c>pla_reporte_ros</c>
/// (<c>CU-D11.3</c>, <c>SCRUM-91</c>, <c>DEC-43</c>).
/// SICAFIN nunca se conecta a la UAFE: genera el expediente local y el oficial de cumplimiento
/// registra manualmente su constancia de envío (<c>ENVIO_MANUAL</c>).
/// </summary>
public sealed class ReporteRos
{
    public const int LongitudMaximaNumeroUafe = 200;
    public const string ModoEnvioManual = "ENVIO_MANUAL";
    public const string CodigoParametroPlazoRos = "PLAZO_ROS";
    public const string CodigoParametroRequiereComite = "ROS_REQUIERE_APROBACION_COMITE";

    public const string CodigoErrorDatos = "E-PLA-ROS-DATOS";
    public const string CodigoErrorPrecondicion = "E-PLA-ROS-PRECONDICION";
    public const string CodigoErrorPlazo = "E-PLA-ROS-PLAZO";
    public const string CodigoErrorComite = "E-PLA-ROS-COMITE";
    public const string CodigoErrorEnvio = "E-PLA-ROS-ENVIO";
    public const string CodigoErrorYaEnviado = "E-PLA-ROS-YA-ENVIADO";

    private ReporteRos(
        Guid rosId,
        Guid alertaLavadoId,
        DateOnly fechaConocimiento,
        DateOnly? fechaEnvio,
        string? numeroUafe,
        Guid oficialId,
        Guid? sesionComiteId,
        Guid? reporteEmitidoId)
    {
        RosId = rosId;
        AlertaLavadoId = alertaLavadoId;
        FechaConocimiento = fechaConocimiento;
        FechaEnvio = fechaEnvio;
        NumeroUafe = numeroUafe;
        OficialId = oficialId;
        SesionComiteId = sesionComiteId;
        ReporteEmitidoId = reporteEmitidoId;
    }

    public Guid RosId { get; }

    public Guid AlertaLavadoId { get; }

    public DateOnly FechaConocimiento { get; }

    public DateOnly? FechaEnvio { get; }

    public string? NumeroUafe { get; }

    public Guid OficialId { get; }

    public Guid? SesionComiteId { get; }

    public Guid? ReporteEmitidoId { get; }

    /// <summary>Indica si el oficial ya registró la constancia de envío manual ante la UAFE.</summary>
    public bool Enviado => FechaEnvio.HasValue && !string.IsNullOrWhiteSpace(NumeroUafe);

    /// <summary>
    /// Calcula la fecha límite de envío sumando <paramref name="plazoRosDiasTermino"/> días hábiles
    /// (lunes a viernes, excluyendo feriados) desde <paramref name="fechaConocimiento"/> (<c>CA-2</c>).
    /// </summary>
    public static Resultado<DateOnly> CalcularFechaLimiteEnvio(
        DateOnly fechaConocimiento,
        int plazoRosDiasTermino,
        IReadOnlySet<DateOnly>? feriados = null)
    {
        if (fechaConocimiento == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha de conocimiento del comité es obligatoria.");
        }

        if (plazoRosDiasTermino <= 0)
        {
            return Error.Funcional(
                CodigoErrorPlazo,
                "El parámetro normativo PLAZO_ROS debe ser mayor que cero días término.");
        }

        var actual = fechaConocimiento;
        var contados = 0;
        while (contados < plazoRosDiasTermino)
        {
            actual = actual.AddDays(1);
            if (actual.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            if (feriados is not null && feriados.Contains(actual))
            {
                continue;
            }

            contados++;
        }

        return actual;
    }

    /// <summary>
    /// Crea un <see cref="ReporteRos"/> pendiente de subida manual al portal de la UAFE
    /// (<c>CU-D11.3</c>, <c>CA-1</c>, <c>CA-2</c>, <c>CA-5</c>).
    /// </summary>
    public static Resultado<ReporteRos> Crear(
        Guid rosId,
        Guid alertaLavadoId,
        DateOnly fechaConocimiento,
        Guid oficialId,
        int plazoRosDiasTermino,
        Guid? sesionComiteId = null,
        Guid? reporteEmitidoId = null,
        bool requiereAprobacionComite = false)
    {
        if (rosId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del ROS es obligatorio.");
        }

        if (alertaLavadoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La alerta de lavado asociada al ROS es obligatoria.");
        }

        if (oficialId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El oficial de cumplimiento vigente es obligatorio.");
        }

        if (sesionComiteId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la sesión del comité no puede ser vacío.");
        }

        if (reporteEmitidoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del reporte emitido no puede ser vacío.");
        }

        var fechaLimite = CalcularFechaLimiteEnvio(fechaConocimiento, plazoRosDiasTermino);
        if (fechaLimite.EsFallo)
        {
            return fechaLimite.Error;
        }

        if (requiereAprobacionComite && sesionComiteId is null)
        {
            return Error.Funcional(
                CodigoErrorComite,
                "La parametrización vigente exige aprobación previa del Comité de Cumplimiento para generar el ROS.");
        }

        return new ReporteRos(
            rosId,
            alertaLavadoId,
            fechaConocimiento,
            fechaEnvio: null,
            numeroUafe: null,
            oficialId,
            sesionComiteId,
            reporteEmitidoId);
    }

    /// <summary>
    /// Registra la constancia de subida manual del ROS al portal de la UAFE
    /// (<c>CU-D11.3</c>, <c>DEC-43</c>, <c>CA-1</c>, <c>CA-3</c>, <c>CA-5</c>).
    /// </summary>
    public Resultado<ReporteRos> RegistrarEnvio(
        DateOnly fechaEnvio,
        string? numeroUafe,
        Guid? sesionComiteId = null,
        bool requiereAprobacionComite = false)
    {
        if (Enviado)
        {
            return Error.Funcional(
                CodigoErrorYaEnviado,
                "El ROS ya tiene registrada su constancia de envío manual ante la UAFE.");
        }

        if (fechaEnvio == default)
        {
            return Error.Funcional(CodigoErrorEnvio, "La fecha de envío manual del ROS es obligatoria.");
        }

        if (fechaEnvio < FechaConocimiento)
        {
            return Error.Funcional(
                CodigoErrorEnvio,
                "La fecha de envío manual no puede ser anterior a la fecha de conocimiento del comité.");
        }

        if (sesionComiteId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la sesión del comité no puede ser vacío.");
        }

        var sesionEfectiva = sesionComiteId ?? SesionComiteId;
        if (requiereAprobacionComite && sesionEfectiva is null)
        {
            return Error.Funcional(
                CodigoErrorComite,
                "La parametrización vigente exige aprobación previa del Comité de Cumplimiento antes de registrar el envío del ROS.");
        }

        var numeroValido = TextoObligatorio.Validar(
            numeroUafe,
            LongitudMaximaNumeroUafe,
            CodigoErrorEnvio,
            "el número de recepción UAFE");
        if (numeroValido.EsFallo)
        {
            return numeroValido.Error;
        }

        return new ReporteRos(
            RosId,
            AlertaLavadoId,
            FechaConocimiento,
            fechaEnvio,
            numeroValido.Valor,
            OficialId,
            sesionEfectiva,
            ReporteEmitidoId);
    }

    /// <summary>Reconstituye un ROS persistido desde <c>pla_reporte_ros</c>.</summary>
    public static ReporteRos Reconstituir(
        Guid rosId,
        Guid alertaLavadoId,
        DateOnly fechaConocimiento,
        DateOnly? fechaEnvio,
        string? numeroUafe,
        Guid oficialId,
        Guid? sesionComiteId,
        Guid? reporteEmitidoId) =>
        new(
            rosId,
            alertaLavadoId,
            fechaConocimiento,
            fechaEnvio,
            numeroUafe,
            oficialId,
            sesionComiteId,
            reporteEmitidoId);
}
