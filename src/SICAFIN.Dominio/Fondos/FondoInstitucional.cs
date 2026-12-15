using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Fondos;

/// <summary>Mecanismo aprobado de financiamiento de un fondo institucional.</summary>
public enum ModalidadFinanciamientoFondo
{
    ContribucionSocio,
    ProvisionInstitucional,
    Mixto,
}

/// <summary>Versión inmutable de la política de un fondo institucional (<c>fon_politica_fondo</c>).</summary>
public sealed class PoliticaFondo
{
    private PoliticaFondo(
        Guid politicaFondoId,
        Guid fondoId,
        int numeroVersion,
        ModalidadFinanciamientoFondo modalidad,
        Dinero? contribucionPeriodica,
        string? periodicidad,
        bool devolutivo,
        bool activa,
        Guid? resolucionId)
    {
        PoliticaFondoId = politicaFondoId;
        FondoId = fondoId;
        NumeroVersion = numeroVersion;
        Modalidad = modalidad;
        ContribucionPeriodica = contribucionPeriodica;
        Periodicidad = periodicidad;
        Devolutivo = devolutivo;
        Activa = activa;
        ResolucionId = resolucionId;
    }

    public Guid PoliticaFondoId { get; }
    public Guid FondoId { get; }
    public int NumeroVersion { get; }
    public ModalidadFinanciamientoFondo Modalidad { get; }
    public Dinero? ContribucionPeriodica { get; }
    public string? Periodicidad { get; }
    public bool Devolutivo { get; }
    public bool Activa { get; }
    public Guid? ResolucionId { get; }

    public string ModalidadComoTexto() => Modalidad switch
    {
        ModalidadFinanciamientoFondo.ContribucionSocio => "CONTRIBUCION_SOCIO",
        ModalidadFinanciamientoFondo.ProvisionInstitucional => "PROVISION_INSTITUCIONAL",
        ModalidadFinanciamientoFondo.Mixto => "MIXTO",
        _ => throw new InvalidOperationException($"Modalidad no soportada: {Modalidad}"),
    };

    public static Resultado<PoliticaFondo> Crear(
        Guid politicaFondoId,
        Guid fondoId,
        int numeroVersion,
        ModalidadFinanciamientoFondo modalidad,
        Dinero? contribucionPeriodica = null,
        string? periodicidad = null,
        bool devolutivo = false,
        bool activa = true,
        Guid? resolucionId = null)
    {
        if (politicaFondoId == Guid.Empty || fondoId == Guid.Empty)
        {
            return Error.Funcional("E-FON-ID", "La política de fondo requiere identificadores válidos.");
        }

        if (numeroVersion < 1)
        {
            return Error.Funcional("E-FON-VERSION", "El número de versión debe ser mayor o igual a 1.");
        }

        var per = string.IsNullOrWhiteSpace(periodicidad) ? null : periodicidad.Trim().ToUpperInvariant();
        if ((contribucionPeriodica is null) != (per is null))
        {
            return Error.Funcional("E-FON-PERIODICIDAD", "La contribución periódica y su periodicidad deben definirse juntas.");
        }

        if (contribucionPeriodica is { } c && c.Centavos <= 0)
        {
            return Error.Funcional("E-FON-CONTRIBUCION", "La contribución periódica debe ser mayor que cero.");
        }

        if (per is not null and not ("MENSUAL" or "QUINCENAL" or "POR_REUNION" or "ANUAL"))
        {
            return Error.Funcional("E-FON-PERIODICIDAD", "Periodicidad no reconocida para la política del fondo.");
        }

        if (modalidad == ModalidadFinanciamientoFondo.ProvisionInstitucional && contribucionPeriodica is not null)
        {
            return Error.Funcional("E-FON-MODALIDAD", "Un fondo financiado exclusivamente por provisión institucional no admite contribución periódica del socio.");
        }

        return new PoliticaFondo(politicaFondoId, fondoId, numeroVersion, modalidad, contribucionPeriodica, per, devolutivo, activa, resolucionId);
    }
}

/// <summary>Movimiento inmutable del libro auxiliar de un fondo institucional (<c>fon_movimiento_fondo</c>).</summary>
public sealed record MovimientoFondo(
    Guid MovimientoFondoId,
    Guid FondoId,
    Guid TransaccionId,
    Guid? SocioId,
    string TipoMovimiento,
    string Naturaleza,
    Dinero Valor,
    Dinero SaldoResultante,
    string? EventoClave,
    DateOnly FechaValor);

/// <summary>
/// Raíz de agregado <c>FondoInstitucional</c> (<c>fon_fondo_institucional</c>).
/// Controla disponibilidad, modalidad de financiamiento y prevención de doble pago de beneficios por evento.
/// </summary>
public sealed class FondoInstitucional
{
    private readonly HashSet<string> _eventosPagados;

    private FondoInstitucional(
        Guid fondoId,
        string codigo,
        string nombre,
        Dinero saldoDisponible,
        bool activo,
        IEnumerable<string>? eventosPagados = null)
    {
        FondoId = fondoId;
        Codigo = codigo;
        Nombre = nombre;
        SaldoDisponible = saldoDisponible;
        Activo = activo;
        _eventosPagados = new HashSet<string>(eventosPagados ?? [], StringComparer.OrdinalIgnoreCase);
    }

    public Guid FondoId { get; }
    public string Codigo { get; }
    public string Nombre { get; }
    public Dinero SaldoDisponible { get; private set; }
    public bool Activo { get; }

    public static Resultado<FondoInstitucional> Crear(
        Guid fondoId,
        string codigo,
        string nombre,
        Dinero? saldoInicial = null,
        bool activo = true,
        IEnumerable<string>? eventosPagados = null)
    {
        if (fondoId == Guid.Empty)
        {
            return Error.Funcional("E-FON-ID", "El fondo institucional requiere un identificador válido.");
        }

        if (string.IsNullOrWhiteSpace(codigo) || string.IsNullOrWhiteSpace(nombre))
        {
            return Error.Funcional("E-FON-NOMBRE", "El código y nombre del fondo institucional son obligatorios.");
        }

        var saldo = saldoInicial ?? Dinero.Cero;
        if (saldo.Centavos < 0)
        {
            return Error.Funcional("E-FON-SALDO", "El saldo del fondo no puede ser negativo.");
        }

        return new FondoInstitucional(fondoId, codigo.Trim(), nombre.Trim(), saldo, activo, eventosPagados);
    }

    public Resultado<MovimientoFondo> RegistrarContribucion(
        Guid movimientoId,
        Guid transaccionId,
        Guid socioId,
        PoliticaFondo politica,
        Dinero monto,
        DateOnly fechaValor)
    {
        ArgumentNullException.ThrowIfNull(politica);
        if (!Activo || !politica.Activa || politica.FondoId != FondoId)
        {
            return Error.Funcional("E-FON-INACTIVO", "El fondo o su política no están vigentes.");
        }

        if (politica.Modalidad == ModalidadFinanciamientoFondo.ProvisionInstitucional)
        {
            return Error.Funcional("E-FON-MODALIDAD", "La política vigente del fondo no admite contribuciones individuales de socios.");
        }

        if (socioId == Guid.Empty || monto.Centavos <= 0)
        {
            return Error.Funcional("E-FON-MONTO", "La contribución requiere un socio válido y un monto positivo.");
        }

        SaldoDisponible = Dinero.DeCentavos(checked(SaldoDisponible.Centavos + monto.Centavos));
        return new MovimientoFondo(movimientoId, FondoId, transaccionId, socioId, "CONTRIBUCION", "C", monto, SaldoDisponible, null, fechaValor);
    }

    public Resultado<MovimientoFondo> RegistrarProvision(
        Guid movimientoId,
        Guid transaccionId,
        PoliticaFondo politica,
        Dinero monto,
        DateOnly fechaValor)
    {
        ArgumentNullException.ThrowIfNull(politica);
        if (!Activo || !politica.Activa || politica.FondoId != FondoId)
        {
            return Error.Funcional("E-FON-INACTIVO", "El fondo o su política no están vigentes.");
        }

        if (politica.Modalidad == ModalidadFinanciamientoFondo.ContribucionSocio)
        {
            return Error.Funcional("E-FON-MODALIDAD", "La política vigente del fondo no admite provisiones institucionales.");
        }

        if (monto.Centavos <= 0)
        {
            return Error.Funcional("E-FON-MONTO", "La provisión debe ser mayor que cero.");
        }

        SaldoDisponible = Dinero.DeCentavos(checked(SaldoDisponible.Centavos + monto.Centavos));
        return new MovimientoFondo(movimientoId, FondoId, transaccionId, null, "PROVISION", "C", monto, SaldoDisponible, null, fechaValor);
    }

    public Resultado<MovimientoFondo> PagarBeneficio(
        Guid movimientoId,
        Guid transaccionId,
        Guid socioBeneficiarioId,
        string eventoClave,
        Dinero monto,
        DateOnly fechaValor)
    {
        if (!Activo)
        {
            return Error.Funcional("E-FON-INACTIVO", "El fondo institucional no está activo.");
        }

        if (socioBeneficiarioId == Guid.Empty || string.IsNullOrWhiteSpace(eventoClave))
        {
            return Error.Funcional("E-FON-BENEFICIO", "El pago de beneficio requiere socio y clave única de evento.");
        }

        var clave = eventoClave.Trim();
        if (_eventosPagados.Contains(clave))
        {
            return Error.Funcional("E-FON-EVENTO-DUPLICADO", "Ya existe un beneficio pagado para este mismo evento.");
        }

        if (monto.Centavos <= 0 || monto.Centavos > SaldoDisponible.Centavos)
        {
            return Error.Funcional("E-FON-SALDO-INSUFICIENTE", "El monto del beneficio excede la disponibilidad del fondo.");
        }

        SaldoDisponible = Dinero.DeCentavos(checked(SaldoDisponible.Centavos - monto.Centavos));
        _eventosPagados.Add(clave);
        return new MovimientoFondo(movimientoId, FondoId, transaccionId, socioBeneficiarioId, "BENEFICIO", "D", monto, SaldoDisponible, clave, fechaValor);
    }
}
