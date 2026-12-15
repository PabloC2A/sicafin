using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;

using SICAFIN.Dominio.ControlAcceso;

using SICAFIN.Dominio.GestionDocumental;


namespace SICAFIN.Dominio.CajaOperativa;

/// <summary>Modalidad del arqueo registrado (<c>tes_arqueo_caja.tipo</c>).</summary>
public enum TipoArqueo
{
    CierreDiario,
    Sorpresivo,
}

/// <summary>Resultado de comparar el efectivo físico contado contra el saldo del sistema (<c>tes_arqueo_caja.resultado</c>).</summary>
public enum ResultadoArqueo
{
    Cuadra,
    Faltante,
    Sobrante,
}

/// <summary>Estado interno del ciclo de vida del arqueo antes y después de cerrarse.</summary>
public enum EstadoArqueo
{
    Abierto,
    Cerrado,
}

/// <summary>Conteo de piezas por denominación monetaria exacta (<c>tes_arqueo_detalle</c>).</summary>
public sealed record DetalleArqueo(Dinero Denominacion, int Cantidad)
{
    /// <summary>Importe parcial en centavos correspondiente a esta denominación.</summary>
    public Dinero Subtotal => Dinero.DeCentavos(checked(Denominacion.Centavos * (long)Cantidad));
}

/// <summary>
/// Raíz de agregado del arqueo de caja por denominaciones (<c>tes_arqueo_caja</c>, <c>tes_arqueo_detalle</c>;
/// ).
/// </summary>
public sealed class ArqueoCaja
{
    /// <summary>Longitud máxima de la justificación registrada en <c>tes_arqueo_caja.justificacion</c>.</summary>
    public const int LongitudMaximaJustificacion = 2000;

    private const string JustificacionExcepcionSinTestigoDefecto =
        "Excepción R-05: la institución está configurada sin exigencia de testigo en arqueo de cierre.";

    private readonly List<DetalleArqueo> _detalles = [];
    private readonly Guid? _cajeroTurnoId;

    private ArqueoCaja(
        Guid arqueoId,
        Guid cajaId,
        Guid? turnoId,
        Guid? cajeroTurnoId,
        TipoArqueo tipo,
        DateTimeOffset fechaHoraUtc,
        Dinero totalSistema,
        Guid realizadoPor)
    {
        ArqueoId = arqueoId;
        CajaId = cajaId;
        TurnoId = turnoId;
        _cajeroTurnoId = cajeroTurnoId;
        Tipo = tipo;
        FechaHoraUtc = fechaHoraUtc.ToUniversalTime();
        TotalSistema = totalSistema;
        TotalFisico = Dinero.Cero;
        Diferencia = Dinero.Cero - totalSistema;
        Resultado = CalcularResultado(Diferencia);
        Estado = EstadoArqueo.Abierto;
        RealizadoPor = realizadoPor;
    }

    private ArqueoCaja(
        Guid arqueoId,
        Guid cajaId,
        Guid? turnoId,
        Guid? cajeroTurnoId,
        TipoArqueo tipo,
        DateTimeOffset fechaHoraUtc,
        Dinero totalSistema,
        Dinero totalFisico,
        Dinero diferencia,
        ResultadoArqueo resultado,
        EstadoArqueo estado,
        Guid realizadoPor,
        Guid? testigoId,
        Guid? archivoId,
        Guid? asientoId,
        string? justificacion,
        IEnumerable<DetalleArqueo> detalles)
    {
        ArqueoId = arqueoId;
        CajaId = cajaId;
        TurnoId = turnoId;
        _cajeroTurnoId = cajeroTurnoId;
        Tipo = tipo;
        FechaHoraUtc = fechaHoraUtc.ToUniversalTime();
        TotalSistema = totalSistema;
        TotalFisico = totalFisico;
        Diferencia = diferencia;
        Resultado = resultado;
        Estado = estado;
        RealizadoPor = realizadoPor;
        TestigoId = testigoId;
        ArchivoId = archivoId;
        AsientoId = asientoId;
        Justificacion = justificacion;
        ExcepcionSinTestigo = estado == EstadoArqueo.Cerrado && tipo == TipoArqueo.CierreDiario && testigoId is null;
        JustificacionExcepcionSinTestigo = ExcepcionSinTestigo
            ? justificacion ?? JustificacionExcepcionSinTestigoDefecto
            : null;
        _detalles.AddRange(detalles);
    }

    /// <summary>Identificador único del arqueo (<c>tes_arqueo_caja.arqueo_id</c>).</summary>
    public Guid ArqueoId { get; }

    /// <summary>Caja arqueada.</summary>
    public Guid CajaId { get; }

    /// <summary>Turno asociado cuando el arqueo corresponde a cierre de turno.</summary>
    public Guid? TurnoId { get; }

    /// <summary>Modalidad del arqueo (<see cref="TipoArqueo.CierreDiario"/> o <see cref="TipoArqueo.Sorpresivo"/>).</summary>
    public TipoArqueo Tipo { get; }

    /// <summary>Marca temporal UTC en la que se efectuó el arqueo.</summary>
    public DateTimeOffset FechaHoraUtc { get; }

    /// <summary>Saldo teórico calculado por el sistema.</summary>
    public Dinero TotalSistema { get; }

    /// <summary>Suma exacta del conteo físico por denominación.</summary>
    public Dinero TotalFisico { get; private set; }

    /// <summary>Diferencia exacta: <c>TotalFisico - TotalSistema</c> (negativa si falta, positiva si sobra).</summary>
    public Dinero Diferencia { get; private set; }

    /// <summary>Clasificación resultante del arqueo (<c>CUADRA</c>, <c>FALTANTE</c> o <c>SOBRANTE</c>).</summary>
    public ResultadoArqueo Resultado { get; private set; }

    /// <summary>Estado de cierre del arqueo.</summary>
    public EstadoArqueo Estado { get; private set; }

    /// <summary>Usuario autenticado que ejecutó el conteo.</summary>
    public Guid RealizadoPor { get; }

    /// <summary>Usuario testigo distinto del cajero cuando aplica.</summary>
    public Guid? TestigoId { get; private set; }

    /// <summary>Identificador del acta digital firmada adjunta al arqueo.</summary>
    public Guid? ArchivoId { get; private set; }

    /// <summary>Identificador del asiento contable que regularizó una diferencia.</summary>
    public Guid? AsientoId { get; private set; }

    /// <summary>Justificación registrada ante diferencia o excepción sin testigo.</summary>
    public string? Justificacion { get; private set; }

    /// <summary>Indica si el cierre quedó autorizado bajo excepción <c>R-05</c> sin testigo.</summary>
    public bool ExcepcionSinTestigo { get; private set; }

    /// <summary>Justificación persistida para el evento de excepción <c>R-05</c> en bitácora.</summary>
    public string? JustificacionExcepcionSinTestigo { get; private set; }

    /// <summary>Indica si existe una diferencia pendiente de regularizar contablemente.</summary>
    public bool PendienteRegularizar => Resultado != ResultadoArqueo.Cuadra && AsientoId is null;

    /// <summary>Desglose de denominaciones y cantidades contadas.</summary>
    public IReadOnlyList<DetalleArqueo> Detalles => _detalles.AsReadOnly();

    /// <summary>Inicia un nuevo arqueo de cierre diario o sorpresivo sobre un turno abierto.</summary>
    public static Resultado<ArqueoCaja> Crear(
        TipoArqueo tipo,
        TurnoCaja turno,
        DateTimeOffset fechaHoraUtc,
        Guid realizadoPor,
        Guid? arqueoId = null)
    {
        ArgumentNullException.ThrowIfNull(turno);

        if (fechaHoraUtc == default || arqueoId == Guid.Empty)
        {
            return Error.Funcional("E-TES-ARQUEO-DATOS", "Indique una fecha y un identificador válidos para el arqueo.");
        }

        if (!Enum.IsDefined(tipo))
        {
            return Error.Funcional("E-TES-ARQUEO-TIPO-INVALIDO", "El tipo de arqueo indicado no es válido.");
        }

        if (turno.Estado != EstadoTurno.Abierto)
        {
            return Error.Funcional(CodigosError.Tes001, "El turno está cerrado y no admite un nuevo arqueo.");
        }

        if (realizadoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "Se requiere un usuario autenticado para ejecutar el arqueo.");
        }

        if (tipo == TipoArqueo.CierreDiario && realizadoPor != turno.CajeroId)
        {
            return Error.Funcional(
                "E-TES-TURNO-NO-PERTENECE-CAJERO",
                "Solo el cajero titular del turno abierto puede cerrar su turno con arqueo.");
        }

        if (turno.SaldoSistema.Centavos < 0 || turno.SaldoSistema.Centavos > Caja.MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-TES-TURNO-SALDO-INVALIDO",
                "El saldo del sistema del turno está fuera del rango permitido.");
        }

        var id = arqueoId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional("E-TES-ARQUEO-ID-INVALIDO", "El identificador del arqueo no es válido.");
        }

        return new ArqueoCaja(
            id,
            turno.CajaId,
            turno.TurnoId,
            turno.CajeroId,
            tipo,
            fechaHoraUtc,
            turno.SaldoSistema,
            realizadoPor);
    }

    /// <summary>Reconstruye un arqueo desde almacenamiento confiable.</summary>
    public static ArqueoCaja Reconstruir(
        Guid arqueoId,
        Guid cajaId,
        Guid? turnoId,
        TipoArqueo tipo,
        DateTimeOffset fechaHoraUtc,
        Dinero totalSistema,
        Dinero totalFisico,
        Dinero diferencia,
        ResultadoArqueo resultado,
        EstadoArqueo estado,
        Guid realizadoPor,
        Guid? testigoId,
        Guid? archivoId,
        Guid? asientoId,
        string? justificacion,
        IEnumerable<DetalleArqueo> detalles,
        Guid? cajeroTurnoId = null) =>
        new(
            arqueoId,
            cajaId,
            turnoId,
            cajeroTurnoId,
            tipo,
            fechaHoraUtc,
            totalSistema,
            totalFisico,
            diferencia,
            resultado,
            estado,
            realizadoPor,
            testigoId,
            archivoId,
            asientoId,
            justificacion,
            detalles);

    /// <summary>Registra o acumula una denominación y su cantidad de piezas dentro del conteo físico.</summary>
    public Resultado Contar(Dinero denominacion, int cantidad)
    {
        if (Estado != EstadoArqueo.Abierto)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-CERRADO",
                "El arqueo ya está cerrado y no admite modificar las denominaciones contadas.");
        }

        if (denominacion.Centavos <= 0 || denominacion.Centavos > Caja.MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-DENOMINACION-INVALIDA",
                "La denominación monetaria debe ser mayor a cero centavos.");
        }

        if (cantidad < 0)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-CANTIDAD-INVALIDA",
                "La cantidad contada por denominación no puede ser negativa.");
        }

        long subtotal;
        long nuevoTotalFisico;
        try
        {
            subtotal = checked(denominacion.Centavos * (long)cantidad);
            nuevoTotalFisico = checked(TotalFisico.Centavos + subtotal);
        }
        catch (OverflowException)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-MONTO-EXCEDIDO",
                "El monto total contado excede el límite máximo admitido.");
        }

        if (nuevoTotalFisico > Caja.MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-MONTO-EXCEDIDO",
                "El monto total contado excede el límite máximo admitido.");
        }

        var indice = _detalles.FindIndex(d => d.Denominacion == denominacion);
        if (indice >= 0)
        {
            int nuevaCantidad;
            try
            {
                nuevaCantidad = checked(_detalles[indice].Cantidad + cantidad);
            }
            catch (OverflowException)
            {
                return Error.Funcional(
                    "E-TES-ARQUEO-CANTIDAD-INVALIDA",
                    "La cantidad acumulada para la denominación supera el máximo permitido.");
            }

            _detalles[indice] = new DetalleArqueo(denominacion, nuevaCantidad);
        }
        else
        {
            _detalles.Add(new DetalleArqueo(denominacion, cantidad));
        }

        TotalFisico = Dinero.DeCentavos(nuevoTotalFisico);
        Diferencia = TotalFisico - TotalSistema;
        Resultado = CalcularResultado(Diferencia);
        return Comun.Resultado.Exito();
    }

    /// <summary>Cierra el arqueo validando testigo, diferencia y justificación.</summary>
    public Resultado Cerrar(Usuario? testigo, string? justificacion, bool exigeTestigo = true) =>
        Cerrar(testigo?.UsuarioId, justificacion, exigeTestigo);

    /// <summary>Cierra el arqueo validando testigo, diferencia y justificación (<c>R-05</c>).</summary>
    public Resultado Cerrar(Guid? testigoId, string? justificacion, bool exigeTestigo = true)
    {
        if (Estado != EstadoArqueo.Abierto)
        {
            return Error.Funcional("E-TES-ARQUEO-CERRADO", "El arqueo ya fue cerrado.");
        }

        if (_detalles.Count == 0)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-SIN-DETALLE",
                "Debe registrar al menos una denominación en el conteo del arqueo.");
        }

        if (testigoId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.Tes007,
                "El identificador del testigo del arqueo no es válido.");
        }

        var testigoObligatorio = Tipo == TipoArqueo.Sorpresivo || exigeTestigo;
        if (testigoObligatorio && testigoId is null)
        {
            return Error.Funcional(
                CodigosError.Tes007,
                "El arqueo requiere un testigo. Seleccione a la persona que presenció el conteo.");
        }

        if (testigoId is { } tid && (tid == RealizadoPor || (_cajeroTurnoId is { } cajeroId && tid == cajeroId)))
        {
            return Error.Funcional(
                CodigosError.Tes011,
                "El testigo del arqueo debe ser una persona distinta del cajero del turno. Seleccione otro testigo.");
        }

        var justificacionLimpia = string.IsNullOrWhiteSpace(justificacion) ? null : justificacion.Trim();
        if (justificacionLimpia is { Length: > LongitudMaximaJustificacion })
        {
            return Error.Funcional(
                "E-TES-ARQUEO-JUSTIFICACION-LARGA",
                $"La justificación no debe superar los {LongitudMaximaJustificacion} caracteres.");
        }

        if (Resultado != ResultadoArqueo.Cuadra && justificacionLimpia is null)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-JUSTIFICACION-REQUERIDA",
                "La diferencia encontrada en el arqueo requiere una justificación antes de cerrar.");
        }

        TestigoId = testigoId;
        Justificacion = justificacionLimpia;
        ExcepcionSinTestigo = Tipo == TipoArqueo.CierreDiario && !exigeTestigo && testigoId is null;
        JustificacionExcepcionSinTestigo = ExcepcionSinTestigo
            ? justificacionLimpia ?? JustificacionExcepcionSinTestigoDefecto
            : null;
        Estado = EstadoArqueo.Cerrado;
        return Comun.Resultado.Exito();
    }

    /// <summary>Adjunta el acta firmada digitalizada al arqueo ya cerrado.</summary>
    public Resultado AdjuntarActa(ArchivoDigital acta)
    {
        ArgumentNullException.ThrowIfNull(acta);

        if (Estado != EstadoArqueo.Cerrado)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-NO-CERRADO",
                "Debe cerrar el arqueo antes de adjuntar el acta firmada.");
        }

        if (ArchivoId.HasValue)
        {
            return Error.Funcional("E-TES-ARQUEO-ACTA", "El arqueo ya tiene un acta firmada.");
        }

        if (acta.TipoDocumental != TipoDocumental.Acta)
        {
            return Error.Funcional(
                "E-CMP-TIPO-DOCUMENTAL",
                "El documento adjunto al cierre del arqueo debe ser de tipo ACTA.");
        }

        ArchivoId = acta.ArchivoId;
        return Comun.Resultado.Exito();
    }

    /// <summary>
    /// Vincula un asiento contable aprobado que regulariza el faltante o sobrante de este arqueo
    ///
    /// </summary>
    public Resultado Regularizar(AsientoContable asiento)
    {
        ArgumentNullException.ThrowIfNull(asiento);

        if (Estado != EstadoArqueo.Cerrado)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-NO-CERRADO",
                "Debe cerrar el arqueo antes de regularizar su diferencia.");
        }

        if (Resultado == ResultadoArqueo.Cuadra)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-SIN-DIFERENCIA",
                "Solo se puede vincular un asiento de regularización a un arqueo con faltante o sobrante.");
        }

        if (AsientoId is not null)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-YA-REGULARIZADO",
                "El arqueo seleccionado ya se encuentra regularizado con un asiento contable.");
        }

        if (asiento.Estado != EstadoAsiento.Aprobado)
        {
            return Error.Funcional(
                CodigosError.Con002,
                "El asiento que regulariza la diferencia del arqueo debe estar aprobado.");
        }

        if (!asiento.Cuadra || asiento.TotalDebe != Diferencia.Abs())
        {
            return Error.Funcional(
                "E-TES-ARQUEO-ASIENTO-MONTO",
                "El asiento de regularización debe estar cuadrado y coincidir exactamente con el valor absoluto de la diferencia del arqueo.");
        }

        AsientoId = asiento.AsientoId;
        return Comun.Resultado.Exito();
    }

    /// <summary>Convierte el literal SQLite de <c>tes_arqueo_caja.tipo</c> hacia <see cref="TipoArqueo"/>.</summary>
    public static Resultado<TipoArqueo> ParsearTipo(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "CIERRE_DIARIO" => TipoArqueo.CierreDiario,
            "SORPRESIVO" => TipoArqueo.Sorpresivo,
            _ => Error.Funcional("E-TES-ARQUEO-TIPO-INVALIDO", "El tipo de arqueo debe ser CIERRE_DIARIO o SORPRESIVO."),
        };

    /// <summary>Convierte el literal SQLite de <c>tes_arqueo_caja.resultado</c> hacia <see cref="ResultadoArqueo"/>.</summary>
    public static Resultado<ResultadoArqueo> ParsearResultado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "CUADRA" => ResultadoArqueo.Cuadra,
            "FALTANTE" => ResultadoArqueo.Faltante,
            "SOBRANTE" => ResultadoArqueo.Sobrante,
            _ => Error.Funcional("E-TES-ARQUEO-RESULTADO-INVALIDO", "El resultado del arqueo debe ser CUADRA, FALTANTE o SOBRANTE."),
        };

    /// <summary>Devuelve el literal canónico SQLite para <see cref="Tipo"/>.</summary>
    public string TipoComoTexto() => Tipo switch
    {
        TipoArqueo.CierreDiario => "CIERRE_DIARIO",
        TipoArqueo.Sorpresivo => "SORPRESIVO",
        _ => throw new InvalidOperationException("Tipo de arqueo no soportado."),
    };

    /// <summary>Devuelve el literal canónico SQLite para <see cref="Resultado"/>.</summary>
    public string ResultadoComoTexto() => Resultado switch
    {
        ResultadoArqueo.Cuadra => "CUADRA",
        ResultadoArqueo.Faltante => "FALTANTE",
        ResultadoArqueo.Sobrante => "SOBRANTE",
        _ => throw new InvalidOperationException("Resultado de arqueo no soportado."),
    };

    private static ResultadoArqueo CalcularResultado(Dinero diferencia) =>
        diferencia.Centavos switch
        {
            0 => ResultadoArqueo.Cuadra,
            < 0 => ResultadoArqueo.Faltante,
            > 0 => ResultadoArqueo.Sobrante,
        };
}
