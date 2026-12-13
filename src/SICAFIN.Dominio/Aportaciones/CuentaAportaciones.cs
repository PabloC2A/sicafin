using System.Globalization;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Aportaciones;

/// <summary>Estado operativo de una cuenta auxiliar patrimonial de aportaciones (<c>apo_cuenta_aportacion</c>).</summary>
public enum EstadoCuentaAportacion
{
    Activa,
    Liquidada,
}

/// <summary>Estado de ciclo de vida de un certificado nominativo de aportación (<c>apo_certificado_aportacion</c>).</summary>
public enum EstadoCertificadoAportacion
{
    Vigente,
    Transferido,
    AplicadoCredito,
    Liquidado,
}

/// <summary>Movimiento inmutable en el libro auxiliar de aportaciones (<c>apo_movimiento_aportacion</c>).</summary>
public sealed record MovimientoAportacion(
    Guid MovimientoId,
    Guid TransaccionId,
    Guid CuentaAportacionId,
    Guid VersionProductoId,
    string Naturaleza,
    Dinero Valor,
    Dinero SaldoResultante,
    int CertificadosEmitidos,
    DateOnly FechaValor,
    int SecuenciaMovimiento,
    Guid? RevierteMovimientoId = null);

/// <summary>Certificado nominativo individual de capital social (<c>apo_certificado_aportacion</c>).</summary>
public sealed class CertificadoAportacion
{
    public CertificadoAportacion(
        Guid certificadoId,
        Guid cuentaAportacionId,
        Guid socioTitularId,
        Guid movimientoOrigenId,
        string numeroCertificado,
        Dinero valorNominal,
        DateOnly fechaEmision,
        EstadoCertificadoAportacion estado = EstadoCertificadoAportacion.Vigente,
        DateOnly? fechaEstado = null,
        Guid? transferidoACertificadoId = null)
    {
        if (certificadoId == Guid.Empty || cuentaAportacionId == Guid.Empty || socioTitularId == Guid.Empty || movimientoOrigenId == Guid.Empty)
        {
            throw new ArgumentException("El certificado requiere identificadores válidos.");
        }

        if (string.IsNullOrWhiteSpace(numeroCertificado) || valorNominal.Centavos <= 0 || fechaEmision == default)
        {
            throw new ArgumentException("El certificado requiere número, valor nominal positivo y fecha de emisión.");
        }

        CertificadoId = certificadoId;
        CuentaAportacionId = cuentaAportacionId;
        SocioTitularId = socioTitularId;
        MovimientoOrigenId = movimientoOrigenId;
        NumeroCertificado = numeroCertificado.Trim();
        ValorNominal = valorNominal;
        FechaEmision = fechaEmision;
        Estado = estado;
        FechaEstado = fechaEstado;
        TransferidoACertificadoId = transferidoACertificadoId;
    }

    public Guid CertificadoId { get; }
    public Guid CuentaAportacionId { get; }
    public Guid SocioTitularId { get; }
    public Guid MovimientoOrigenId { get; }
    public string NumeroCertificado { get; }
    public Dinero ValorNominal { get; }
    public DateOnly FechaEmision { get; }
    public EstadoCertificadoAportacion Estado { get; private set; }
    public DateOnly? FechaEstado { get; private set; }
    public Guid? TransferidoACertificadoId { get; private set; }

    public string EstadoComoTexto() => Estado switch
    {
        EstadoCertificadoAportacion.Vigente => "VIGENTE",
        EstadoCertificadoAportacion.Transferido => "TRANSFERIDO",
        EstadoCertificadoAportacion.AplicadoCredito => "APLICADO_CREDITO",
        EstadoCertificadoAportacion.Liquidado => "LIQUIDADO",
        _ => throw new InvalidOperationException($"Estado no soportado: {Estado}"),
    };

    /// <summary>Transfiere el título a otro socio generando el nuevo certificado nominativo e invalidando el anterior.</summary>
    public Resultado<CertificadoAportacion> TransferirA(
        Guid nuevoCertificadoId,
        Guid nuevaCuentaAportacionId,
        Guid nuevoSocioTitularId,
        Guid movimientoDestinoId,
        string nuevoNumeroCertificado,
        DateOnly fechaTransferencia)
    {
        if (Estado != EstadoCertificadoAportacion.Vigente)
        {
            return Error.Funcional("E-APO-CERT-NO-VIGENTE", "Solo un certificado vigente puede transferirse.");
        }

        if (nuevoSocioTitularId == Guid.Empty || nuevoSocioTitularId == SocioTitularId)
        {
            return Error.Funcional("E-APO-TRANSFERENCIA-TITULAR", "El socio destinatario debe ser válido y distinto del titular actual.");
        }

        if (fechaTransferencia < FechaEmision)
        {
            return Error.Funcional("E-APO-FECHA-INVALIDA", "La fecha de transferencia no puede ser anterior a la emisión.");
        }

        var nuevo = new CertificadoAportacion(
            nuevoCertificadoId,
            nuevaCuentaAportacionId,
            nuevoSocioTitularId,
            movimientoDestinoId,
            nuevoNumeroCertificado,
            ValorNominal,
            fechaTransferencia);

        Estado = EstadoCertificadoAportacion.Transferido;
        FechaEstado = fechaTransferencia;
        TransferidoACertificadoId = nuevo.CertificadoId;
        return nuevo;
    }
}

/// <summary>Resultado de dominio de una aportación patrimonial registrada.</summary>
public sealed record ResultadoAportacionRegistrada(
    MovimientoAportacion Movimiento,
    IReadOnlyList<CertificadoAportacion> CertificadosEmitidos);

/// <summary>
/// Raíz de agregado <c>CuentaAportaciones</c> (<c>apo_cuenta_aportacion</c>).
/// Protege la conservación exacta de capital patrimonial:
/// <c>CapitalAportado == CertificadosEmitidos * ValorNominal + RemanentePendiente</c>.
/// </summary>
public sealed class CuentaAportaciones
{
    private CuentaAportaciones(
        Guid cuentaAportacionId,
        Guid socioId,
        Guid versionProductoId,
        string numeroCuenta,
        DateOnly fechaApertura,
        Dinero capitalAportado,
        int certificadosEmitidos,
        Dinero remanentePendiente,
        EstadoCuentaAportacion estado,
        DateOnly? fechaCierre,
        int ultimaSecuenciaMovimiento)
    {
        CuentaAportacionId = cuentaAportacionId;
        SocioId = socioId;
        VersionProductoId = versionProductoId;
        NumeroCuenta = numeroCuenta;
        FechaApertura = fechaApertura;
        CapitalAportado = capitalAportado;
        CertificadosEmitidos = certificadosEmitidos;
        RemanentePendiente = remanentePendiente;
        Estado = estado;
        FechaCierre = fechaCierre;
        UltimaSecuenciaMovimiento = ultimaSecuenciaMovimiento;
    }

    public Guid CuentaAportacionId { get; }
    public Guid SocioId { get; }
    public Guid VersionProductoId { get; }
    public string NumeroCuenta { get; }
    public DateOnly FechaApertura { get; }
    public Dinero CapitalAportado { get; private set; }
    public int CertificadosEmitidos { get; private set; }
    public Dinero RemanentePendiente { get; private set; }
    public EstadoCuentaAportacion Estado { get; private set; }
    public DateOnly? FechaCierre { get; private set; }
    public int UltimaSecuenciaMovimiento { get; private set; }

    public string EstadoComoTexto() => Estado switch
    {
        EstadoCuentaAportacion.Activa => "ACTIVA",
        EstadoCuentaAportacion.Liquidada => "LIQUIDADA",
        _ => throw new InvalidOperationException($"Estado no soportado: {Estado}"),
    };

    public static Resultado<CuentaAportaciones> Abrir(
        Guid cuentaAportacionId,
        Guid socioId,
        CondicionesAportacion condiciones,
        string numeroCuenta,
        DateOnly fechaApertura)
    {
        ArgumentNullException.ThrowIfNull(condiciones);
        if (cuentaAportacionId == Guid.Empty || socioId == Guid.Empty)
        {
            return Error.Funcional("E-APO-ID", "La cuenta de aportaciones requiere identificadores válidos.");
        }

        if (!condiciones.Activo)
        {
            return Error.Funcional("E-APO-VERSION-INACTIVA", "Las condiciones de aportación no admiten nuevas vinculaciones.");
        }

        if (string.IsNullOrWhiteSpace(numeroCuenta) || numeroCuenta.Trim().Length > 32)
        {
            return Error.Funcional("E-APO-NUMERO", "El número de cuenta de aportaciones es obligatorio.");
        }

        if (fechaApertura == default)
        {
            return Error.Funcional("E-APO-FECHA-INVALIDA", "La fecha de apertura es obligatoria.");
        }

        return new CuentaAportaciones(
            cuentaAportacionId,
            socioId,
            condiciones.VersionProductoId,
            numeroCuenta.Trim(),
            fechaApertura,
            Dinero.Cero,
            0,
            Dinero.Cero,
            EstadoCuentaAportacion.Activa,
            null,
            0);
    }

    public static CuentaAportaciones Rehidratar(
        Guid cuentaAportacionId,
        Guid socioId,
        Guid versionProductoId,
        string numeroCuenta,
        DateOnly fechaApertura,
        Dinero capitalAportado,
        int certificadosEmitidos,
        Dinero remanentePendiente,
        string estadoTexto,
        DateOnly? fechaCierre,
        int ultimaSecuenciaMovimiento)
    {
        var estado = estadoTexto.Trim().ToUpperInvariant() switch
        {
            "ACTIVA" => EstadoCuentaAportacion.Activa,
            "LIQUIDADA" => EstadoCuentaAportacion.Liquidada,
            _ => throw new ArgumentException($"Estado de cuenta de aportación no reconocido: {estadoTexto}"),
        };

        return new CuentaAportaciones(
            cuentaAportacionId,
            socioId,
            versionProductoId,
            numeroCuenta,
            fechaApertura,
            capitalAportado,
            certificadosEmitidos,
            remanentePendiente,
            estado,
            fechaCierre,
            ultimaSecuenciaMovimiento);
    }

    /// <summary>Registra una aportación patrimonial y emite los certificados nominativos completos correspondientes.</summary>
    public Resultado<ResultadoAportacionRegistrada> RegistrarAportacion(
        Guid movimientoId,
        Guid transaccionId,
        CondicionesAportacion condiciones,
        Dinero monto,
        DateOnly fechaValor,
        long correlativoInicialCertificado)
    {
        ArgumentNullException.ThrowIfNull(condiciones);
        if (movimientoId == Guid.Empty || transaccionId == Guid.Empty)
        {
            return Error.Funcional("E-APO-ID", "La aportación requiere identificadores válidos.");
        }

        if (condiciones.VersionProductoId != VersionProductoId)
        {
            return Error.Funcional("E-APO-VERSION-DISTINTA", "Las condiciones no corresponden a la versión contratada por el socio.");
        }

        if (Estado != EstadoCuentaAportacion.Activa)
        {
            return Error.Funcional("E-APO-CUENTA-LIQUIDADA", "La cuenta de aportaciones ya fue liquidada.");
        }

        if (monto.Centavos is <= 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-APO-MONTO-INVALIDO", "El monto de la aportación debe ser mayor que cero.");
        }

        if (fechaValor < FechaApertura)
        {
            return Error.Funcional("E-APO-FECHA-INVALIDA", "La fecha valor no puede ser anterior a la apertura.");
        }

        var (emitir, nuevoRemanente) = condiciones.CalcularEmision(RemanentePendiente, monto);
        var nuevoCapital = Dinero.DeCentavos(checked(CapitalAportado.Centavos + monto.Centavos));
        var nuevaSecuencia = checked(UltimaSecuenciaMovimiento + 1);

        var certificados = new List<CertificadoAportacion>(emitir);
        for (var i = 0; i < emitir; i++)
        {
            var numero = $"CERT-{checked(correlativoInicialCertificado + i):D8}";
            certificados.Add(new CertificadoAportacion(
                Guid.CreateVersion7(),
                CuentaAportacionId,
                SocioId,
                movimientoId,
                numero,
                condiciones.ValorNominalCertificado,
                fechaValor));
        }

        CapitalAportado = nuevoCapital;
        CertificadosEmitidos = checked(CertificadosEmitidos + emitir);
        RemanentePendiente = nuevoRemanente;
        UltimaSecuenciaMovimiento = nuevaSecuencia;

        var movimiento = new MovimientoAportacion(
            movimientoId,
            transaccionId,
            CuentaAportacionId,
            VersionProductoId,
            "C",
            monto,
            nuevoCapital,
            emitir,
            fechaValor,
            nuevaSecuencia);

        return new ResultadoAportacionRegistrada(movimiento, certificados);
    }

    /// <summary>Aplica capital patrimonial al pago de un crédito únicamente cuando la política institucional lo autoriza.</summary>
    public Resultado<MovimientoAportacion> AplicarACredito(
        Guid movimientoId,
        Guid transaccionId,
        CondicionesAportacion condiciones,
        Dinero monto,
        DateOnly fechaValor)
    {
        ArgumentNullException.ThrowIfNull(condiciones);
        if (condiciones.VersionProductoId != VersionProductoId)
        {
            return Error.Funcional("E-APO-VERSION-DISTINTA", "Las condiciones no corresponden a la versión contratada.");
        }

        if (!condiciones.PermiteAplicacionCredito)
        {
            return Error.Funcional("E-APO-APLICACION-PROHIBIDA", "La política de aportaciones vigente no permite aplicar certificados al pago de créditos.");
        }

        return DebitarInterno(movimientoId, transaccionId, condiciones, monto, fechaValor, liquidarCuenta: false);
    }

    /// <summary>Liquida íntegramente el capital aportado del socio por salida o fallecimiento.</summary>
    public Resultado<MovimientoAportacion> LiquidarPorSalida(
        Guid movimientoId,
        Guid transaccionId,
        CondicionesAportacion condiciones,
        DateOnly fechaValor)
    {
        ArgumentNullException.ThrowIfNull(condiciones);
        if (condiciones.VersionProductoId != VersionProductoId)
        {
            return Error.Funcional("E-APO-VERSION-DISTINTA", "Las condiciones no corresponden a la versión contratada.");
        }

        if (CapitalAportado.EsCero)
        {
            Estado = EstadoCuentaAportacion.Liquidada;
            FechaCierre = fechaValor;
            return Error.Funcional("E-APO-SIN-SALDO", "La cuenta de aportaciones no tiene capital pendiente por liquidar.");
        }

        return DebitarInterno(movimientoId, transaccionId, condiciones, CapitalAportado, fechaValor, liquidarCuenta: true);
    }

    private Resultado<MovimientoAportacion> DebitarInterno(
        Guid movimientoId,
        Guid transaccionId,
        CondicionesAportacion condiciones,
        Dinero monto,
        DateOnly fechaValor,
        bool liquidarCuenta)
    {
        if (movimientoId == Guid.Empty || transaccionId == Guid.Empty)
        {
            return Error.Funcional("E-APO-ID", "El débito patrimonial requiere identificadores válidos.");
        }

        if (Estado != EstadoCuentaAportacion.Activa)
        {
            return Error.Funcional("E-APO-CUENTA-LIQUIDADA", "La cuenta de aportaciones ya fue liquidada.");
        }

        if (monto.Centavos <= 0 || monto.Centavos > CapitalAportado.Centavos)
        {
            return Error.Funcional("E-APO-SALDO-INSUFICIENTE", "El monto excede el capital aportado disponible.");
        }

        if (fechaValor < FechaApertura)
        {
            return Error.Funcional("E-APO-FECHA-INVALIDA", "La fecha valor no puede ser anterior a la apertura.");
        }

        var nuevoCapitalCentavos = checked(CapitalAportado.Centavos - monto.Centavos);
        var nuevosCertificados = checked((int)(nuevoCapitalCentavos / condiciones.ValorNominalCertificado.Centavos));
        var nuevoRemanente = nuevoCapitalCentavos % condiciones.ValorNominalCertificado.Centavos;
        var nuevaSecuencia = checked(UltimaSecuenciaMovimiento + 1);

        CapitalAportado = Dinero.DeCentavos(nuevoCapitalCentavos);
        CertificadosEmitidos = nuevosCertificados;
        RemanentePendiente = Dinero.DeCentavos(nuevoRemanente);
        UltimaSecuenciaMovimiento = nuevaSecuencia;
        if (liquidarCuenta)
        {
            Estado = EstadoCuentaAportacion.Liquidada;
            FechaCierre = fechaValor;
        }

        return new MovimientoAportacion(
            movimientoId,
            transaccionId,
            CuentaAportacionId,
            VersionProductoId,
            "D",
            monto,
            CapitalAportado,
            0,
            fechaValor,
            nuevaSecuencia);
    }
}
