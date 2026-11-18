using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Definición del cargo base (ej. Inscripción $5, Multa inasistencia $2, comisión de retiro 1 %). En un cargo de
/// ahorro el momento fija cuándo se cobra, el porcentaje solo se
/// admite en retiros y en falta de actividad, y los recurrentes (anual, mensual, semanal) llevan su calendario. El
/// puente contable es la cuenta de ingreso propia del cargo, que se acredita al cobrarlo (si no la tiene, un cargo de
/// ahorro usa el rol de ingresos del producto y uno de cliente no se puede cobrar), y la aplicación a clientes y a
/// cuentas vive en CargoCliente y CargoCuentaAhorro, que guardan una foto de lo pactado.
/// </summary>
public sealed class Cargo : EntidadBase
{
    /// <summary>
    /// Tope del intervalo de un cargo semanal (diez años). Sin tope, `7 * intervalo` desborda y la fecha sale del
    /// rango admitido: una excepción que ninguna regla de negocio captura y que impide abrir las cuentas del producto.
    /// </summary>
    public const int MaximoIntervaloSemanal = 520;

    public string Nombre { get; private set; } = null!;

    /// <summary>Monto en USD si el cálculo es fijo; porcentaje (0 a 100, 2 decimales) si es porcentual.</summary>
    public decimal Monto { get; private set; }
    public AplicaCargoA AplicaA { get; private set; }
    public MomentoCargo Momento { get; private set; }
    public TipoCalculoCargo TipoCalculo { get; private set; } = TipoCalculoCargo.Fijo;
    public bool EsMulta { get; private set; }
    public string? Descripcion { get; private set; }
    public bool Activo { get; private set; } = true;

    /// <summary>Mes (1 a 12) en que vence un cargo anual, o mes de partida de uno mensual (feeOnMonth).</summary>
    public int? MesCobro { get; private set; }

    /// <summary>Día del mes en que vence un cargo anual o mensual (feeOnDay).</summary>
    public int? DiaCobro { get; private set; }

    /// <summary>Cada cuántos meses (mensual, 1 a 12) o semanas (semanal) se repite el cargo (feeInterval).</summary>
    public int? Intervalo { get; private set; }

    /// <summary>
    /// Cuenta de ingreso propia del cargo: prevalece sobre la del producto. Sin ella, un cargo de ahorro se asienta en
    /// el rol de ingresos del producto y uno de cliente no se puede cobrar.
    /// </summary>
    public string? CuentaIngresoCodigo { get; private set; }

    private Cargo() { }

    public static Cargo Crear(
        string nombre,
        decimal monto,
        AplicaCargoA aplicaA,
        MomentoCargo momento,
        bool esMulta = false,
        string? descripcion = null,
        TipoCalculoCargo tipoCalculo = TipoCalculoCargo.Fijo,
        int? mesCobro = null,
        int? diaCobro = null,
        int? intervalo = null,
        string? cuentaIngresoCodigo = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del cargo es obligatorio.");

        ValidarMonto(monto, tipoCalculo);
        ValidarConfiguracion(aplicaA, momento, tipoCalculo);
        var (mes, dia, cada) = NormalizarCalendario(momento, mesCobro, diaCobro, intervalo);
        if (esMulta && string.IsNullOrWhiteSpace(cuentaIngresoCodigo))
            throw new DomainException("Una multa exige su cuenta de ingreso: el cobro es un ingreso de la institución.");

        return new Cargo
        {
            Nombre = nombre.Trim(),
            Monto = monto,
            AplicaA = aplicaA,
            Momento = momento,
            TipoCalculo = tipoCalculo,
            EsMulta = esMulta,
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            MesCobro = mes,
            DiaCobro = dia,
            Intervalo = cada,
            CuentaIngresoCodigo = NormalizarCuenta(cuentaIngresoCodigo),
            Activo = true
        };
    }

    /// <summary>
    /// Cambia el monto y los datos que no definen cuándo ni cómo se cobra. Las cuentas que ya tienen el cargo
    /// conservan lo pactado (foto): solo cambia para las que se asignen desde ahora. La cuenta de ingreso se lee al
    /// cobrar, así que sí rige para los cobros siguientes. Un valor nulo deja el dato como está; un texto vacío en
    /// la descripción o en la cuenta de ingreso lo borra.
    /// </summary>
    public void Actualizar(
        decimal monto,
        string? descripcion = null,
        string? cuentaIngresoCodigo = null,
        int? mesCobro = null,
        int? diaCobro = null,
        int? intervalo = null)
    {
        ValidarMonto(monto, TipoCalculo);

        var (mes, dia, cada) = (MesCobro, DiaCobro, Intervalo);
        if (mesCobro is not null || diaCobro is not null || intervalo is not null)
        {
            if (!Momento.EsRecurrente())
                throw new DomainException("Solo un cargo anual, mensual o semanal tiene calendario de cobro.");

            (mes, dia, cada) = NormalizarCalendario(Momento, mesCobro ?? MesCobro, diaCobro ?? DiaCobro, intervalo ?? Intervalo);
        }

        Monto = monto;
        MesCobro = mes;
        DiaCobro = dia;
        Intervalo = cada;
        if (descripcion is not null)
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        if (cuentaIngresoCodigo is not null)
        {
            if (EsMulta && string.IsNullOrWhiteSpace(cuentaIngresoCodigo))
                throw new DomainException("Una multa no puede quedar sin su cuenta de ingreso.");
            CuentaIngresoCodigo = NormalizarCuenta(cuentaIngresoCodigo);
        }
        ModificadoEn = DateTime.UtcNow;
    }

    public void Desactivar()
    {
        Activo = false;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Reactivar()
    {
        Activo = true;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// ¿Se puede asignar a un producto o a una cuenta de ahorro? El cargo debe ser de ahorros y estar
    /// activo. Los momentos Inscripción y Mora son de clientes y créditos.
    /// </summary>
    public void ExigirAplicableAAhorro()
    {
        if (!Activo)
            throw new DomainException($"El cargo '{Nombre}' no está activo.");

        if (AplicaA != AplicaCargoA.Ahorro)
            throw new DomainException($"El cargo '{Nombre}' no es un cargo de ahorros.");

        if (!Momento.AdmiteAhorro())
            throw new DomainException(
                $"El cargo '{Nombre}' se cobra en el momento '{Momento}', que no corresponde a una cuenta de ahorros.");
    }

    internal static void ValidarMonto(decimal monto, TipoCalculoCargo tipoCalculo)
    {
        if (monto <= 0)
            throw new DomainException("El monto del cargo debe ser mayor a cero.");

        if (tipoCalculo == TipoCalculoCargo.PorcentajeDelMonto)
        {
            if (monto > 100)
                throw new DomainException("El porcentaje del cargo no puede superar 100.");
            if (Math.Round(monto, 2) != monto)
                throw new DomainException("El porcentaje del cargo admite máximo 2 decimales.");
            return;
        }

        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto del cargo admite máximo 2 decimales (USD).");
    }

    private static void ValidarConfiguracion(AplicaCargoA aplicaA, MomentoCargo momento, TipoCalculoCargo tipoCalculo)
    {
        if (!Enum.IsDefined(momento))
            throw new DomainException($"El momento de cargo '{momento}' no es válido.");

        if (momento.EsMomentoDeAhorro() && aplicaA != AplicaCargoA.Ahorro)
            throw new DomainException($"El momento '{momento}' solo corresponde a cargos de ahorros.");

        if (tipoCalculo == TipoCalculoCargo.PorcentajeDelMonto
            && !(aplicaA == AplicaCargoA.Ahorro && momento is MomentoCargo.Retiro or MomentoCargo.SinActividad))
            throw new DomainException(
                "El porcentaje solo se admite en cargos de ahorros por retiro o por falta de actividad.");
    }

    /// <summary>
    /// Calendario del cobro según el momento (ChargeDefinitionCommandFromApiJsonDeserializer): anual pide mes y día;
    /// mensual, mes, día y un intervalo de 1 a 12 meses; semanal, un intervalo en semanas y ningún mes ni día. Para
    /// los demás momentos el calendario no existe y se descarta.
    /// </summary>
    private static (int? Mes, int? Dia, int? Intervalo) NormalizarCalendario(
        MomentoCargo momento, int? mes, int? dia, int? intervalo)
    {
        switch (momento)
        {
            case MomentoCargo.Anual:
                ValidarMesDia(mes, dia);
                return (mes, dia, null);

            case MomentoCargo.Mensual:
                if (intervalo is not { } meses || meses is < 1 or > 12)
                    throw new DomainException("El cargo mensual exige un intervalo de 1 a 12 meses.");
                ValidarMesDia(mes, dia);
                return (mes, dia, meses);

            case MomentoCargo.Semanal:
                if (intervalo is not { } semanas || semanas is < 1 or > MaximoIntervaloSemanal)
                    throw new DomainException(
                        $"El cargo semanal exige un intervalo de 1 a {MaximoIntervaloSemanal} semanas.");
                if (mes is not null || dia is not null)
                    throw new DomainException("El cargo semanal no lleva mes ni día: vence cada cierta cantidad de semanas.");
                return (null, null, semanas);

            default:
                return (null, null, null);
        }
    }

    internal static void ValidarMesDia(int? mes, int? dia)
    {
        if (mes is not { } m || m is < 1 or > 12 || dia is not { } d || d < 1)
            throw new DomainException("El cargo exige el mes (1 a 12) y el día en que vence.");

        // Año bisiesto: el 29 de febrero es una fecha de calendario válida.
        if (d > DateTime.DaysInMonth(2024, m))
            throw new DomainException($"El mes {m} no tiene día {d}.");
    }

    private static string? NormalizarCuenta(string? cuentaIngresoCodigo)
    {
        if (string.IsNullOrWhiteSpace(cuentaIngresoCodigo))
            return null;

        if (!CuentaContable.EsCodigoValido(cuentaIngresoCodigo))
            throw new DomainException(
                $"La cuenta de ingreso '{cuentaIngresoCodigo}' no es un código SEPS válido.");

        return CuentaContable.Normalizar(cuentaIngresoCodigo);
    }
}
