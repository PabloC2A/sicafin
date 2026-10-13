using System.Collections.Frozen;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Actividades financieras de nivel organización: cuentas que
/// no pertenecen a un producto, como la caja de ventanilla o las transferencias en tránsito.
/// </summary>
public enum ActividadFinanciera
{
    /// <summary>Activo de transferencias (ASSET_TRANSFER).</summary>
    ActivoTransferencia = 100,

    /// <summary>Pasivo de transferencias (LIABILITY_TRANSFER).</summary>
    PasivoTransferencia = 200,

    /// <summary>Efectivo en la bóveda principal (CASH_AT_MAINVAULT).</summary>
    EfectivoBovedaPrincipal = 101,

    /// <summary>Efectivo en la ventanilla de caja (CASH_AT_TELLER).</summary>
    EfectivoVentanilla = 102,

    /// <summary>Fuente de fondos de activo (ASSET_FUND_SOURCE).</summary>
    FondoOrigen = 103,

    /// <summary>Dividendos por pagar (PAYABLE_DIVIDENDS).</summary>
    DividendosPorPagar = 201,

    /// <summary>Contrapartida de saldos iniciales (OPENING_BALANCES_TRANSFER_CONTRA).</summary>
    BalanceInicialContra = 300,

    /// <summary>
    /// Excedentes del ejercicio por distribuir: patrimonio de resultados contra el que se declaran los excedentes de los
    /// socios. Es de la organización, no de un producto, porque el reparto abarca todas las cuentas de aporte.
    /// </summary>
    ExcedentesPorDistribuir = 301
}

public static class ActividadFinancieraExtensiones
{
    private static readonly FrozenSet<TipoCuenta> Activo = FrozenSet.Create(TipoCuenta.Activo);
    private static readonly FrozenSet<TipoCuenta> Pasivo = FrozenSet.Create(TipoCuenta.Pasivo);
    private static readonly FrozenSet<TipoCuenta> Patrimonio = FrozenSet.Create(TipoCuenta.Patrimonio);

    /// <summary>Tipos del plan SEPS que puede tener la cuenta asignada a esta actividad.</summary>
    public static IReadOnlySet<TipoCuenta> TiposPermitidos(this ActividadFinanciera actividad) => actividad switch
    {
        ActividadFinanciera.ActivoTransferencia => Activo,
        ActividadFinanciera.EfectivoBovedaPrincipal => Activo,
        ActividadFinanciera.EfectivoVentanilla => Activo,
        ActividadFinanciera.FondoOrigen => Activo,
        ActividadFinanciera.PasivoTransferencia => Pasivo,
        ActividadFinanciera.DividendosPorPagar => Pasivo,
        ActividadFinanciera.BalanceInicialContra => Patrimonio,
        ActividadFinanciera.ExcedentesPorDistribuir => Patrimonio,
        _ => throw new ArgumentOutOfRangeException(nameof(actividad), actividad, "Actividad financiera desconocida.")
    };
}
