using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.ContabilidadYNomina;

/// <summary>Estado del ciclo de vida de un ejercicio contable anual (<c>con_ejercicio</c>).</summary>
public enum EstadoEjercicio
{
    Abierto,
    Cerrado,
}

/// <summary>
/// Entidad raíz de agregado del ejercicio contable anual (<c>con_ejercicio</c>, <c>SCRUM-57</c>).
/// Controla la apertura de periodos mensuales mientras el ejercicio permanece abierto.
/// </summary>
public sealed class Ejercicio
{
    private Ejercicio(Guid ejercicioId, int anio, EstadoEjercicio estado)
    {
        EjercicioId = ejercicioId;
        Anio = anio;
        Estado = estado;
    }

    /// <summary>Identificador único del ejercicio contable.</summary>
    public Guid EjercicioId { get; }

    /// <summary>Año calendario del ejercicio contable.</summary>
    public int Anio { get; }

    /// <summary>Estado actual del ejercicio (<see cref="EstadoEjercicio.Abierto"/> o <see cref="EstadoEjercicio.Cerrado"/>).</summary>
    public EstadoEjercicio Estado { get; private set; }

    /// <summary>Representación literal del estado en SQLite (<c>ABIERTO</c> o <c>CERRADO</c>).</summary>
    public string EstadoSqlite => Estado == EstadoEjercicio.Abierto ? "ABIERTO" : "CERRADO";

    /// <summary>Crea un nuevo ejercicio contable en estado abierto.</summary>
    public static Resultado<Ejercicio> Crear(int anio, Guid? ejercicioId = null)
    {
        if (anio is < 2000 or > 2100)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El año del ejercicio contable debe estar entre 2000 y 2100.");
        }

        var id = ejercicioId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del ejercicio contable no es válido.");
        }

        return new Ejercicio(id, anio, EstadoEjercicio.Abierto);
    }

    /// <summary>Rehidrata un ejercicio contable desde persistencia.</summary>
    public static Resultado<Ejercicio> Rehidratar(Guid ejercicioId, int anio, string estadoSqlite)
    {
        if (ejercicioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del ejercicio contable no es válido.");
        }

        if (anio < 0)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El año del ejercicio contable no puede ser negativo.");
        }

        var estado = estadoSqlite switch
        {
            "ABIERTO" => EstadoEjercicio.Abierto,
            "CERRADO" => EstadoEjercicio.Cerrado,
            _ => (EstadoEjercicio?)null,
        };

        if (estado is null)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, $"El estado de ejercicio '{estadoSqlite}' no es válido.");
        }

        return new Ejercicio(ejercicioId, anio, estado.Value);
    }

    /// <summary>
    /// Abre un nuevo periodo contable mensual dentro del ejercicio si este permanece abierto (<c>SCRUM-57</c>).
    /// </summary>
    public Resultado<PeriodoContable> AbrirPeriodo(int mes, Guid? periodoContableId = null)
    {
        if (Estado != EstadoEjercicio.Abierto)
        {
            return Error.Funcional(
                CodigosError.Con015,
                "No se puede abrir un periodo contable en un ejercicio que ya está cerrado.");
        }

        return PeriodoContable.CrearAbierto(EjercicioId, Anio, mes, periodoContableId);
    }

    /// <summary>Cierra el ejercicio contable de forma irreversible.</summary>
    public Resultado Cerrar()
    {
        if (Estado != EstadoEjercicio.Abierto)
        {
            return Error.Funcional(CodigosError.Con015, "El ejercicio contable ya se encuentra cerrado.");
        }

        Estado = EstadoEjercicio.Cerrado;
        return Resultado.Exito();
    }

    /// <summary>
    /// Verifica que el ejercicio esté abierto y que sus doce periodos mensuales estén cerrados (<c>SCRUM-114</c>).
    /// </summary>
    public Resultado ValidarPeriodosCerrados(IReadOnlyCollection<PeriodoContable> periodos)
    {
        ArgumentNullException.ThrowIfNull(periodos);

        if (Estado != EstadoEjercicio.Abierto)
        {
            return Error.Funcional(CodigosError.Con015, "El ejercicio contable ya se encuentra cerrado.");
        }

        var mesesCerrados = new HashSet<int>();
        foreach (var periodo in periodos)
        {
            if (periodo.EjercicioId != EjercicioId)
            {
                return Error.Funcional(
                    CodigosError.PersistenciaValidacion,
                    "Todos los periodos evaluados deben pertenecer al ejercicio contable que se cierra.");
            }

            if (periodo.Estado == EstadoPeriodoContable.Abierto)
            {
                return Error.Funcional(
                    CodigosError.Con015,
                    $"El periodo {Anio:D4}-{periodo.Mes:D2} aún se encuentra abierto; cierre los doce periodos antes de cerrar el ejercicio.");
            }

            mesesCerrados.Add(periodo.Mes);
        }

        for (var mes = 1; mes <= 12; mes++)
        {
            if (!mesesCerrados.Contains(mes))
            {
                return Error.Funcional(
                    CodigosError.Con015,
                    $"Falta el periodo {Anio:D4}-{mes:D2} cerrado; se requieren los doce periodos cerrados para cerrar el ejercicio.");
            }
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Valida que los doce periodos mensuales del ejercicio estén cerrados y cierra el ejercicio (<c>SCRUM-114</c>).
    /// </summary>
    public Resultado Cerrar(IReadOnlyCollection<PeriodoContable> periodos)
    {
        var validacion = ValidarPeriodosCerrados(periodos);
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        Estado = EstadoEjercicio.Cerrado;
        return Resultado.Exito();
    }

    /// <summary>
    /// Abre el ejercicio contable del año siguiente y su primer periodo mensual (<c>mes = 1</c>) (<c>SCRUM-114</c>).
    /// </summary>
    public Resultado<(Ejercicio SiguienteEjercicio, PeriodoContable PrimerPeriodo)> AbrirSiguiente(
        Guid? siguienteEjercicioId = null,
        Guid? primerPeriodoId = null)
    {
        if (Estado != EstadoEjercicio.Cerrado)
        {
            return Error.Funcional(
                CodigosError.Con015,
                "Debe cerrar el ejercicio actual antes de abrir el ejercicio siguiente.");
        }

        var siguienteResultado = Crear(Anio + 1, siguienteEjercicioId);
        if (siguienteResultado.EsFallo)
        {
            return siguienteResultado.Error;
        }

        var siguienteEjercicio = siguienteResultado.Valor;
        var periodoResultado = siguienteEjercicio.AbrirPeriodo(1, primerPeriodoId);
        if (periodoResultado.EsFallo)
        {
            return periodoResultado.Error;
        }

        return (siguienteEjercicio, periodoResultado.Valor);
    }

    /// <summary>
    /// Genera y aprueba el asiento automático de cierre de cuentas de resultados (<c>4</c> gastos y
    /// <c>5</c> ingresos) transfiriendo el resultado neto a patrimonio (<c>3603</c>/<c>3601</c> y reserva
    /// legal <c>330105</c> cuando existe excedente) (<c>SCRUM-114</c>).
    /// </summary>
    public Resultado<AsientoContable> GenerarAsientoCierreResultados(
        string numeroAsiento,
        PeriodoContable periodoDestino,
        DateOnly fechaAsiento,
        IReadOnlyList<SaldoCuentaResultado> saldosResultados,
        Guid cuentaResultadoId,
        Guid? cuentaReservaLegalId = null,
        Dinero? valorReservaLegal = null,
        Guid? cuentaExcedentesAcumuladosId = null,
        Guid? asientoId = null)
    {
        ArgumentNullException.ThrowIfNull(periodoDestino);
        ArgumentNullException.ThrowIfNull(saldosResultados);

        if (Estado != EstadoEjercicio.Cerrado)
        {
            return Error.Funcional(CodigosError.Con015, "El ejercicio contable debe estar cerrado para generar el asiento de cierre.");
        }

        var validacionPeriodo = AsientoContable.ValidarFechaEnPeriodo(
            fechaAsiento,
            periodoDestino.Anio,
            periodoDestino.Mes,
            periodoDestino.Estado == EstadoPeriodoContable.Abierto);
        if (validacionPeriodo.EsFallo)
        {
            return validacionPeriodo.Error;
        }

        if (cuentaResultadoId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La cuenta contable de resultado del ejercicio es obligatoria.");
        }

        var borrador = AsientoContable.CrearBorrador(
            numeroAsiento,
            periodoDestino.PeriodoContableId,
            fechaAsiento,
            TipoAsiento.Cierre,
            OrigenAsiento.Automatico,
            $"Cierre de cuentas de resultados y aplicación de excedentes del ejercicio {Anio}",
            AsientoContable.UsuarioSistemaId,
            asientoId);
        if (borrador.EsFallo)
        {
            return borrador.Error;
        }

        var asiento = borrador.Valor;
        long resultadoNetoCentavos = 0;

        foreach (var cuenta in saldosResultados)
        {
            if (cuenta.SaldoNeto.Centavos == 0)
            {
                continue;
            }

            if (cuenta.Codigo.StartsWith('5'))
            {
                // Ingresos (naturaleza acreedora): saldo > 0 se cierra al Debe; saldo < 0 al Haber.
                var r = cuenta.SaldoNeto.Centavos > 0
                    ? asiento.Debitar(cuenta.CuentaContableId, cuenta.SaldoNeto, referencia: $"Cierre {cuenta.Codigo}")
                    : asiento.Acreditar(cuenta.CuentaContableId, cuenta.SaldoNeto.Abs(), referencia: $"Cierre {cuenta.Codigo}");
                if (r.EsFallo)
                {
                    return r.Error;
                }

                resultadoNetoCentavos = checked(resultadoNetoCentavos + cuenta.SaldoNeto.Centavos);
            }
            else if (cuenta.Codigo.StartsWith('4'))
            {
                // Gastos (naturaleza deudora): saldo > 0 se cierra al Haber; saldo < 0 al Debe.
                var r = cuenta.SaldoNeto.Centavos > 0
                    ? asiento.Acreditar(cuenta.CuentaContableId, cuenta.SaldoNeto, referencia: $"Cierre {cuenta.Codigo}")
                    : asiento.Debitar(cuenta.CuentaContableId, cuenta.SaldoNeto.Abs(), referencia: $"Cierre {cuenta.Codigo}");
                if (r.EsFallo)
                {
                    return r.Error;
                }

                resultadoNetoCentavos = checked(resultadoNetoCentavos - cuenta.SaldoNeto.Centavos);
            }
            else
            {
                return Error.Funcional(
                    CodigosError.PersistenciaValidacion,
                    $"La cuenta '{cuenta.Codigo}' no corresponde a ingresos o gastos (grupos 4 o 5).");
            }
        }

        if (asiento.Lineas.Count == 0)
        {
            return Error.Funcional(CodigosError.Con005, "No existen saldos de ingresos o gastos para cerrar.");
        }

        var reservaCentavos = valorReservaLegal?.Centavos ?? 0;
        if (reservaCentavos < 0)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La reserva legal no puede ser negativa.");
        }

        if (resultadoNetoCentavos > 0)
        {
            if (reservaCentavos > resultadoNetoCentavos)
            {
                return Error.Funcional(CodigosError.PersistenciaValidacion, "La reserva legal no puede superar el resultado neto del ejercicio.");
            }

            if (reservaCentavos > 0)
            {
                if (cuentaReservaLegalId is null || cuentaReservaLegalId == Guid.Empty)
                {
                    return Error.Funcional(CodigosError.PersistenciaValidacion, "La cuenta contable de reserva legal irrepartible es obligatoria.");
                }

                var rReserva = asiento.Acreditar(
                    cuentaReservaLegalId.Value,
                    Dinero.DeCentavos(reservaCentavos),
                    referencia: $"Reserva legal ejercicio {Anio}");
                if (rReserva.EsFallo)
                {
                    return rReserva.Error;
                }
            }

            var remanenteCentavos = checked(resultadoNetoCentavos - reservaCentavos);
            if (remanenteCentavos > 0)
            {
                var cuentaDestino = cuentaExcedentesAcumuladosId is { } c && c != Guid.Empty
                    ? c
                    : cuentaResultadoId;
                var rExcedente = asiento.Acreditar(
                    cuentaDestino,
                    Dinero.DeCentavos(remanenteCentavos),
                    referencia: $"Excedente neto ejercicio {Anio}");
                if (rExcedente.EsFallo)
                {
                    return rExcedente.Error;
                }
            }
        }
        else if (resultadoNetoCentavos < 0)
        {
            var rPerdida = asiento.Debitar(
                cuentaResultadoId,
                Dinero.DeCentavos(Math.Abs(resultadoNetoCentavos)),
                referencia: $"Pérdida neta ejercicio {Anio}");
            if (rPerdida.EsFallo)
            {
                return rPerdida.Error;
            }
        }

        var aprobacion = asiento.Aprobar(AsientoContable.UsuarioSistemaId);
        if (aprobacion.EsFallo)
        {
            return aprobacion.Error;
        }

        return asiento;
    }

    /// <summary>
    /// Genera y aprueba el asiento automático de apertura del ejercicio siguiente trasladando los
    /// saldos finales de balance (<c>1</c>, <c>2</c>, <c>3</c>) al primer día del nuevo ejercicio (<c>SCRUM-114</c>).
    /// </summary>
    public Resultado<AsientoContable> GenerarAsientoAperturaSiguiente(
        string numeroAsiento,
        PeriodoContable primerPeriodoSiguiente,
        IReadOnlyList<SaldoCuentaPatrimonial> saldosBalance,
        Guid? asientoId = null)
    {
        ArgumentNullException.ThrowIfNull(primerPeriodoSiguiente);
        ArgumentNullException.ThrowIfNull(saldosBalance);

        if (Estado != EstadoEjercicio.Cerrado)
        {
            return Error.Funcional(CodigosError.Con015, "Debe cerrar el ejercicio actual antes de generar la apertura del siguiente.");
        }

        if (primerPeriodoSiguiente.Anio != Anio + 1 || primerPeriodoSiguiente.Mes != 1)
        {
            return Error.Funcional(CodigosError.Con017, "El asiento de apertura debe registrarse en enero del ejercicio siguiente.");
        }

        var fechaApertura = new DateOnly(Anio + 1, 1, 1);
        var validacionPeriodo = AsientoContable.ValidarFechaEnPeriodo(
            fechaApertura,
            primerPeriodoSiguiente.Anio,
            primerPeriodoSiguiente.Mes,
            primerPeriodoSiguiente.Estado == EstadoPeriodoContable.Abierto);
        if (validacionPeriodo.EsFallo)
        {
            return validacionPeriodo.Error;
        }

        var borrador = AsientoContable.CrearBorrador(
            numeroAsiento,
            primerPeriodoSiguiente.PeriodoContableId,
            fechaApertura,
            TipoAsiento.Diario,
            OrigenAsiento.Automatico,
            $"Asiento de apertura del ejercicio {Anio + 1}",
            AsientoContable.UsuarioSistemaId,
            asientoId);
        if (borrador.EsFallo)
        {
            return borrador.Error;
        }

        var asiento = borrador.Valor;
        foreach (var cuenta in saldosBalance)
        {
            if (cuenta.SaldoNeto.Centavos == 0)
            {
                continue;
            }

            var esDeudora = string.Equals(cuenta.Naturaleza, "D", StringComparison.Ordinal);
            var vaAlDebe = esDeudora ? cuenta.SaldoNeto.Centavos > 0 : cuenta.SaldoNeto.Centavos < 0;
            var montoAbs = cuenta.SaldoNeto.Abs();

            var r = vaAlDebe
                ? asiento.Debitar(cuenta.CuentaContableId, montoAbs, referencia: $"Apertura {cuenta.Codigo}")
                : asiento.Acreditar(cuenta.CuentaContableId, montoAbs, referencia: $"Apertura {cuenta.Codigo}");
            if (r.EsFallo)
            {
                return r.Error;
            }
        }

        var aprobacion = asiento.Aprobar(AsientoContable.UsuarioSistemaId);
        if (aprobacion.EsFallo)
        {
            return aprobacion.Error;
        }

        return asiento;
    }
}
