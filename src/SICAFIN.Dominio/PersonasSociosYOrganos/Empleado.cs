using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>
/// Raíz de agregado <c>Empleado</c> (<c>per_empleado</c>; <c>SCRUM-109 / CU-D3.7</c>).
/// Solo una persona natural puede desempeñar el rol de empleado en la institución.
/// </summary>
public sealed class Empleado
{
    /// <summary>Longitud máxima de <c>per_empleado.cargo</c>.</summary>
    public const int LongitudMaximaCargo = 200;

    /// <summary>Monto máximo permitido en centavos para <c>per_empleado.sueldo_mensual</c>.</summary>
    public const long MontoMaximoSueldoCentavos = Dinero.MaximoCentavos;

    private Empleado(
        Guid empleadoId,
        Guid personaId,
        string cargo,
        Dinero sueldoMensual,
        bool afiliadoIess,
        DateOnly fechaIngreso,
        DateOnly? fechaSalida)
    {
        EmpleadoId = empleadoId;
        PersonaId = personaId;
        Cargo = cargo;
        SueldoMensual = sueldoMensual;
        AfiliadoIess = afiliadoIess;
        FechaIngreso = fechaIngreso;
        FechaSalida = fechaSalida;
    }

    /// <summary>Identificador único del empleado (<c>per_empleado.empleado_id</c>).</summary>
    public Guid EmpleadoId { get; }

    /// <summary>Identificador de la persona natural vinculada (<c>per_empleado.persona_id</c>).</summary>
    public Guid PersonaId { get; }

    /// <summary>Cargo desempeñado por el empleado (<c>per_empleado.cargo</c>).</summary>
    public string Cargo { get; }

    /// <summary>Remuneración mensual pactada en centavos (<c>per_empleado.sueldo_mensual</c>).</summary>
    public Dinero SueldoMensual { get; }

    /// <summary>Indica si el empleado cuenta con afiliación al IESS (<c>per_empleado.afiliado_iess</c>).</summary>
    public bool AfiliadoIess { get; }

    /// <summary>Fecha de inicio de la relación laboral (<c>per_empleado.fecha_ingreso</c>).</summary>
    public DateOnly FechaIngreso { get; }

    /// <summary>Fecha de desvinculación laboral, o <c>null</c> mientras sigue activo (<c>per_empleado.fecha_salida</c>).</summary>
    public DateOnly? FechaSalida { get; private set; }

    /// <summary>Indica si el rol de empleado continúa activo.</summary>
    public bool EstaActivo => FechaSalida is null;

    /// <summary>Registra una persona natural como empleado validando todas las invariantes de dominio.</summary>
    public static Resultado<Empleado> Registrar(
        Guid empleadoId,
        Persona persona,
        string cargo,
        Dinero sueldoMensual,
        bool afiliadoIess,
        DateOnly fechaIngreso)
    {
        if (empleadoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-EMPLEADO-ID",
                "El identificador del empleado es obligatorio.");
        }

        if (persona is null)
        {
            return Error.Funcional(
                "E-PER-NO-ENCONTRADA",
                "La persona indicada no existe en el registro institucional.");
        }

        if (!string.Equals(persona.TipoPersona, "N", StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-PER-EMPLEADO-PERSONA-NATURAL",
                "Solo una persona natural puede registrarse como empleado.");
        }

        var cargoLimpio = cargo?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(cargoLimpio) || cargoLimpio.Length > LongitudMaximaCargo)
        {
            return Error.Funcional(
                "E-PER-EMPLEADO-CARGO",
                "El cargo del empleado es obligatorio y no debe superar 200 caracteres.");
        }

        if (sueldoMensual.Centavos < 0 || sueldoMensual.Centavos > MontoMaximoSueldoCentavos)
        {
            return Error.Funcional(
                "E-PER-EMPLEADO-SUELDO",
                "El sueldo mensual del empleado no puede ser negativo ni superar el máximo permitido.");
        }

        if (fechaIngreso == default)
        {
            return Error.Funcional(
                "E-PER-EMPLEADO-FECHA-INGRESO",
                "La fecha de ingreso del empleado es obligatoria.");
        }

        return new Empleado(
            empleadoId,
            persona.PersonaId,
            cargoLimpio,
            sueldoMensual,
            afiliadoIess,
            fechaIngreso,
            fechaSalida: null);
    }

    /// <summary>
    /// Registra la desvinculación del empleado (<c>Empleado.desvincular</c>; <c>SCRUM-109</c> Flujo 1a, CA-2).
    /// </summary>
    public Resultado Desvincular(DateOnly fechaSalida)
    {
        if (FechaSalida is not null)
        {
            return Error.Funcional(
                "E-PER-EMPLEADO-YA-DESVINCULADO",
                "El empleado ya registra una fecha de desvinculación previa.");
        }

        if (fechaSalida == default || fechaSalida < FechaIngreso)
        {
            return Error.Funcional(
                "E-PER-EMPLEADO-FECHA-SALIDA",
                "La fecha de desvinculación no puede ser anterior a la fecha de ingreso del empleado.");
        }

        FechaSalida = fechaSalida;
        return Resultado.Exito();
    }

    /// <summary>Reconstruye un agregado <see cref="Empleado"/> desde almacenamiento confiable.</summary>
    public static Empleado Reconstruir(
        Guid empleadoId,
        Guid personaId,
        string cargo,
        Dinero sueldoMensual,
        bool afiliadoIess,
        DateOnly fechaIngreso,
        DateOnly? fechaSalida) =>
        new(empleadoId, personaId, cargo, sueldoMensual, afiliadoIess, fechaIngreso, fechaSalida);
}
