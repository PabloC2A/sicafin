using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Estado de un cargo de la cuenta. Un cargo recurrente (anual, mensual, semanal) nunca queda «pagado»: al cobrarse
/// o exonerarse vuelve a quedar activo con el vencimiento del período siguiente. Los cargos por evento (retiro, falta
/// de actividad, sobregiro) tampoco: cada evento genera un cobro y el cargo sigue activo.
/// </summary>
public enum EstadoCargoCuenta
{
    /// <summary>Vigente: puede estar pendiente de cobro o esperando su evento o su próximo vencimiento.</summary>
    Activo = 1,
    /// <summary>Cobrado por completo (solo cargos de una sola vez).</summary>
    Pagado = 2,
    /// <summary>Perdonado por completo (solo cargos de una sola vez).</summary>
    Exonerado = 3,
    /// <summary>Dado de baja: ya no se cobra (solo recurrentes).</summary>
    Inactivo = 4
}

/// <summary>
/// Cobro o perdón de un cargo de la cuenta (equiv. m_savings_account_charge_paid_by): inmutable. El dinero del cobro
/// sale de la libreta de la cuenta; no hay medio de pago ni caja de por medio.
/// </summary>
public sealed class AbonoCargoCuenta : ValueObject
{
    public TipoAbonoCargo Tipo { get; private init; }
    public decimal Monto { get; private init; }
    public DateTime Fecha { get; private init; }
    public DateOnly FechaValor { get; private init; }
    public string UsuarioId { get; private init; } = null!;
    public string? Motivo { get; private init; }

    private AbonoCargoCuenta() { }

    public AbonoCargoCuenta(TipoAbonoCargo tipo, decimal monto, DateOnly fechaValor, string usuarioId, string? motivo = null)
    {
        if (monto <= 0)
            throw new DomainException("El abono debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El abono admite máximo 2 decimales (USD).");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");
        if (tipo == TipoAbonoCargo.Exoneracion && string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("La exoneración exige motivo.");

        Tipo = tipo;
        Monto = monto;
        Fecha = DateTime.UtcNow;
        FechaValor = fechaValor;
        UsuarioId = usuarioId.Trim();
        Motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Tipo;
        yield return Monto;
        yield return Fecha;
        yield return FechaValor;
        yield return UsuarioId;
        yield return Motivo;
    }
}

/// <summary>
/// Un cargo del catálogo asignado a una cuenta de ahorros (equiv. SavingsAccountCharge de Fineract). Guarda una foto
/// de lo pactado al asignarlo (nombre, momento, cálculo, valor, calendario): si el catálogo cambia después, la cuenta
/// conserva lo suyo. No es hijo de la cuenta: es su propio agregado (como CargoCliente), de modo que cargar las cuentas
/// para el corte de interés no arrastra sus cargos.
/// </summary>
public sealed class CargoCuentaAhorro : AgregadoRaiz
{
    public Guid CuentaId { get; private set; }
    public Guid CargoId { get; private set; }
    public string Nombre { get; private set; } = null!;
    public MomentoCargo Momento { get; private set; }
    public TipoCalculoCargo TipoCalculo { get; private set; }
    public bool EsMulta { get; private set; }

    /// <summary>Monto en USD si el cálculo es fijo; porcentaje (0 a 100) si es porcentual.</summary>
    public decimal Valor { get; private set; }

    /// <summary>
    /// Cuándo vence el cobro pendiente (fecha específica y recurrentes). Nulo en los cargos de activación, cierre y
    /// por evento, que no tienen fecha propia.
    /// </summary>
    public DateOnly? FechaVencimiento { get; private set; }

    public int? MesCobro { get; private set; }
    public int? DiaCobro { get; private set; }
    public int? Intervalo { get; private set; }

    /// <summary>Lo que falta por cobrar del período en curso. Cero en los cargos por evento entre un evento y otro.</summary>
    public decimal MontoPendiente { get; private set; }

    /// <summary>Total cobrado desde que se asignó (acumula todos los períodos y eventos).</summary>
    public decimal MontoPagado { get; private set; }

    /// <summary>Total perdonado desde que se asignó.</summary>
    public decimal MontoExonerado { get; private set; }

    public EstadoCargoCuenta Estado { get; private set; }
    public DateOnly? FechaInactivacion { get; private set; }

    private readonly List<AbonoCargoCuenta> _abonos = [];
    public IReadOnlyList<AbonoCargoCuenta> Abonos => _abonos.AsReadOnly();

    private CargoCuentaAhorro() { }

    /// <summary>
    /// Asigna un cargo a una cuenta (ensamblado de SavingsAccountCharge + validaciones de addCharge). Un cargo de fecha
    /// específica exige su fecha y no puede ser anterior a la apertura de la cuenta; los recurrentes calculan su
    /// primer vencimiento desde <paramref name="hoy"/> (Fineract lo calcula desde la apertura, y al asignar un cargo
    /// mensual a una cuenta antigua cobraría de golpe todos los meses atrasados); los de activación, cierre y por
    /// evento no tienen vencimiento.
    /// </summary>
    public static CargoCuentaAhorro Asignar(
        Guid cuentaId,
        Cargo cargo,
        DateOnly fechaApertura,
        DateOnly hoy,
        DateOnly? fechaVencimiento = null,
        decimal? valor = null,
        int? mesCobro = null,
        int? diaCobro = null,
        int? intervalo = null)
    {
        if (cuentaId == Guid.Empty)
            throw new DomainException("La cuenta es obligatoria.");
        ArgumentNullException.ThrowIfNull(cargo);
        cargo.ExigirAplicableAAhorro();

        var monto = valor ?? cargo.Monto;
        Cargo.ValidarMonto(monto, cargo.TipoCalculo);

        var momento = cargo.Momento;
        var mes = mesCobro ?? cargo.MesCobro;
        var dia = diaCobro ?? cargo.DiaCobro;
        var cada = intervalo ?? cargo.Intervalo;

        DateOnly? vence = null;
        switch (momento)
        {
            case MomentoCargo.FechaEspecifica:
                if (fechaVencimiento is not { } fechaFija)
                    throw new DomainException($"El cargo '{cargo.Nombre}' exige la fecha en que vence.");
                if (fechaFija < fechaApertura)
                    throw new DomainException(
                        $"La fecha de vencimiento no puede ser anterior a la apertura de la cuenta ({fechaApertura:yyyy-MM-dd}).");
                vence = fechaFija;
                break;

            case MomentoCargo.Anual or MomentoCargo.Mensual:
                if (mes is null || dia is null)
                    throw new DomainException($"El cargo '{cargo.Nombre}' exige el mes y el día de cobro.");
                if (momento == MomentoCargo.Mensual && cada is null or < 1)
                    throw new DomainException($"El cargo '{cargo.Nombre}' exige cada cuántos meses se cobra.");
                vence = ProximoVencimiento(momento, mes, dia, cada, null, hoy);
                break;

            case MomentoCargo.Semanal:
                // El tope también rige al sobrescribir el intervalo al asignar: fuera de él la fecha se desborda.
                if (cada is null or < 1 or > Cargo.MaximoIntervaloSemanal)
                    throw new DomainException(
                        $"El cargo '{cargo.Nombre}' exige cada cuántas semanas se cobra (1 a {Cargo.MaximoIntervaloSemanal}).");
                vence = ProximoVencimiento(momento, null, null, cada, fechaVencimiento, hoy);
                break;

            case MomentoCargo.Manual:
                vence = fechaVencimiento;
                break;
        }

        // Retiro, falta de actividad y sobregiro se calculan al ocurrir el evento: no nacen con saldo pendiente.
        var pendiente = momento.EsPorEvento() || cargo.TipoCalculo == TipoCalculoCargo.PorcentajeDelMonto ? 0m : monto;

        return new CargoCuentaAhorro
        {
            CuentaId = cuentaId,
            CargoId = cargo.Id,
            Nombre = cargo.Nombre,
            Momento = momento,
            TipoCalculo = cargo.TipoCalculo,
            EsMulta = cargo.EsMulta,
            Valor = monto,
            FechaVencimiento = vence,
            MesCobro = momento is MomentoCargo.Anual or MomentoCargo.Mensual ? mes : null,
            DiaCobro = momento is MomentoCargo.Anual or MomentoCargo.Mensual ? dia : null,
            Intervalo = momento is MomentoCargo.Mensual or MomentoCargo.Semanal ? cada : null,
            MontoPendiente = pendiente,
            Estado = EstadoCargoCuenta.Activo
        };
    }

    public bool EstaActivo => Estado == EstadoCargoCuenta.Activo;

    /// <summary>¿Tiene algo por cobrar y ya llegó su fecha? (consulta de cargos vencidos de Fineract).</summary>
    public bool EstaVencido(DateOnly hoy) =>
        EstaActivo && MontoPendiente > 0 && FechaVencimiento is { } vence && vence <= hoy;

    /// <summary>
    /// Comisión de un evento (retiro, falta de actividad): el valor fijo o el porcentaje de la base, redondeado al
    /// centavo (AwayFromZero, como todo el sistema). Cero si el porcentaje redondea a cero: no se cobra (Fineract
    /// ignora la comisión que no llega a la unidad mínima de la moneda).
    /// </summary>
    public decimal CalcularComisionPorEvento(decimal baseMonto)
    {
        if (!Momento.EsPorEvento())
            throw new DomainException($"El cargo '{Nombre}' no se cobra por evento.");
        if (baseMonto <= 0)
            return 0m;

        return TipoCalculo == TipoCalculoCargo.Fijo
            ? Valor
            : Math.Round(baseMonto * Valor / 100m, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Comprueba, sin modificar nada, que se puede cobrar <paramref name="monto"/> en <paramref name="fecha"/>. El
    /// cobro mueve la libreta de la cuenta y este cargo: se valida el cargo primero para que un cobro imposible
    /// falle por su verdadero motivo y no deje la libreta a medias.
    /// </summary>
    public void ExigirCobrable(decimal monto, DateOnly fecha)
    {
        ExigirActivo("cobrar");
        if (monto <= 0)
            throw new DomainException("El cobro debe ser mayor a cero.");

        // Un cargo por evento no tiene pendiente: cobra lo que el evento calculó.
        if (Momento.EsPorEvento())
            return;

        if (MontoPendiente <= 0)
            throw new DomainException($"El cargo '{Nombre}' no tiene monto pendiente.");
        if (monto > MontoPendiente)
            throw new DomainException(
                $"El cobro debe estar entre 0.01 y el saldo pendiente ({MontoPendiente:N2}).");
        if (Momento.EsRecurrente() && FechaVencimiento is { } vence && fecha < vence)
            throw new DomainException(
                $"El cargo '{Nombre}' vence el {vence:yyyy-MM-dd}; no se cobra antes de su vencimiento.");
    }

    /// <summary>Deja constancia del cobro de un cargo por evento (el cargo sigue activo para el próximo evento).</summary>
    public void RegistrarCobroPorEvento(decimal monto, DateOnly fecha, string usuarioId)
    {
        ExigirActivo("cobrar");
        if (!Momento.EsPorEvento())
            throw new DomainException($"El cargo '{Nombre}' no se cobra por evento.");

        _abonos.Add(new AbonoCargoCuenta(TipoAbonoCargo.Pago, monto, fecha, usuarioId));
        MontoPagado += monto;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Cobra (todo o parte de) lo pendiente. Si queda en cero, un cargo de una sola vez pasa a pagado y uno
    /// recurrente avanza a su próximo vencimiento con el monto completo otra vez pendiente (Fineract: pay).
    /// Los recurrentes no se cobran antes de su vencimiento: un cobro adelantado dejaría el cargo «sobrepagado» y no
    /// habría cómo devolverlo si después se da de baja.
    /// </summary>
    public void Pagar(decimal monto, DateOnly fecha, string usuarioId)
    {
        if (Momento.EsPorEvento())
            throw new DomainException($"El cargo '{Nombre}' se cobra solo cuando ocurre el evento ({Momento}).");
        ExigirCobrable(monto, fecha);

        _abonos.Add(new AbonoCargoCuenta(TipoAbonoCargo.Pago, monto, fecha, usuarioId));
        MontoPagado += monto;
        MontoPendiente -= monto;
        ModificadoEn = DateTime.UtcNow;

        if (MontoPendiente == 0)
            CerrarPeriodo();
    }

    /// <summary>
    /// Perdona lo pendiente del período (Fineract: waive). La comisión de retiro no se exonera: nace en el momento
    /// del retiro y no queda nada pendiente que perdonar.
    /// </summary>
    public void Exonerar(string motivo, DateOnly fecha, string usuarioId)
    {
        ExigirActivo("exonerar");
        if (Momento == MomentoCargo.Retiro)
            throw new DomainException("La comisión por retiro no admite exoneración.");
        if (MontoPendiente <= 0)
            throw new DomainException($"El cargo '{Nombre}' no tiene monto pendiente que exonerar.");

        var perdonado = MontoPendiente;
        _abonos.Add(new AbonoCargoCuenta(TipoAbonoCargo.Exoneracion, perdonado, fecha, usuarioId, motivo));
        MontoExonerado += perdonado;
        MontoPendiente = 0;
        ModificadoEn = DateTime.UtcNow;

        if (Momento.EsRecurrente())
        {
            // El perdón vale para este período: el próximo vuelve a cobrarse completo.
            MontoPendiente = Valor;
            FechaVencimiento = SiguienteVencimiento(FechaVencimiento!.Value);
        }
        else
        {
            Estado = EstadoCargoCuenta.Exonerado;
        }
    }

    /// <summary>
    /// Da de baja un cargo recurrente (Fineract: inactivate): solo los recurrentes, y no si ya está vencido (hay que
    /// cobrarlo o exonerarlo antes, para no dejar un cobro a medias).
    /// </summary>
    public void Inactivar(DateOnly fecha)
    {
        ExigirActivo("inactivar");
        if (!Momento.EsRecurrente())
            throw new DomainException("Solo se pueden inactivar los cargos recurrentes (anual, mensual o semanal).");
        if (FechaVencimiento is { } vence && vence < fecha)
            throw new DomainException(
                $"El cargo '{Nombre}' venció el {vence:yyyy-MM-dd}; cóbrelo o exonérelo antes de inactivarlo.");

        Estado = EstadoCargoCuenta.Inactivo;
        FechaInactivacion = fecha;
        MontoPendiente = 0;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// ¿Hay que cobrarlo o exonerarlo antes de cerrar la cuenta? Lo que ya venció y sigue pendiente y el cargo de cierre
    /// sin cobrar: en una cuenta cerrada nadie los vuelve a mirar y el ingreso se perdería sin dejar rastro.
    /// </summary>
    public bool ExigeResolverseAlCerrar(DateOnly hoy) =>
        EstaActivo && MontoPendiente > 0 && (EstaVencido(hoy) || Momento == MomentoCargo.CierreCuenta);

    /// <summary>
    /// Termina el cargo junto con la cuenta que se cierra: lo que sigue vigente (cargos por evento, vencimientos
    /// futuros) ya no tiene a quién cobrarse. Quien cierra primero comprobó <see cref="ExigeResolverseAlCerrar"/>.
    /// </summary>
    public void DarDeBajaPorCierre(DateOnly fecha)
    {
        if (!EstaActivo)
            return;

        Estado = EstadoCargoCuenta.Inactivo;
        FechaInactivacion = fecha;
        MontoPendiente = 0;
        ModificadoEn = DateTime.UtcNow;
    }

    private void ExigirActivo(string accion)
    {
        if (Estado != EstadoCargoCuenta.Activo)
            throw new DomainException($"El cargo '{Nombre}' está {Estado}; no se puede {accion}.");
    }

    private void CerrarPeriodo()
    {
        if (Momento.EsRecurrente())
        {
            MontoPendiente = Valor;
            FechaVencimiento = SiguienteVencimiento(FechaVencimiento!.Value);
        }
        else
        {
            Estado = EstadoCargoCuenta.Pagado;
        }
    }

    private DateOnly SiguienteVencimiento(DateOnly vencimiento) =>
        Siguiente(Momento, MesCobro, DiaCobro, Intervalo, vencimiento);

    /// <summary>
    /// Primer vencimiento a partir de una fecha (getNextDueDateFrom de Fineract): anual y mensual parten del mes y
    /// día configurados y avanzan por períodos hasta alcanzar la fecha; el semanal avanza de a N semanas desde su
    /// fecha de ancla (si no hay ancla, el primer cobro es N semanas después de la fecha de partida).
    /// </summary>
    internal static DateOnly ProximoVencimiento(
        MomentoCargo momento, int? mes, int? dia, int? intervalo, DateOnly? ancla, DateOnly desde)
    {
        if (momento == MomentoCargo.Semanal)
        {
            var paso = 7 * intervalo!.Value;
            var semana = ancla ?? desde.AddDays(paso);
            while (semana < desde)
                semana = semana.AddDays(paso);
            return semana;
        }

        var vence = ConDia(desde.Year, mes!.Value, dia!.Value);
        while (vence < desde)
            vence = Siguiente(momento, mes, dia, intervalo, vence);
        return vence;
    }

    private static DateOnly Siguiente(MomentoCargo momento, int? mes, int? dia, int? intervalo, DateOnly fecha)
    {
        switch (momento)
        {
            case MomentoCargo.Anual:
                return ConDia(fecha.Year + 1, mes!.Value, dia!.Value);

            case MomentoCargo.Mensual:
                var adelante = fecha.AddMonths(intervalo!.Value);
                return ConDia(adelante.Year, adelante.Month, dia!.Value);

            case MomentoCargo.Semanal:
                return fecha.AddDays(7 * intervalo!.Value);

            default:
                throw new DomainException($"El momento '{momento}' no se repite.");
        }
    }

    /// <summary>El día pedido o el último del mes si el mes es más corto (31 en abril, 29 en febrero no bisiesto).</summary>
    private static DateOnly ConDia(int anio, int mes, int dia) =>
        new(anio, mes, Math.Min(dia, DateTime.DaysInMonth(anio, mes)));
}
