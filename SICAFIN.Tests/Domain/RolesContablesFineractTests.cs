using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Oráculo de Fineract para los roles y actividades contables de la fase 1. Cada valor sale del código fuente:
/// - ids y tipo de cuenta de cada rol de ahorro: AccountingConstants.CashAccountsForSavings (líneas 267-278) y
///   ProductToGLAccountMappingWritePlatformServiceImpl.saveSavingsBaseAccountMapping (líneas 250-307);
/// - ids y tipo de cuenta de cada actividad: AccountingConstants.FinancialActivity (líneas 437-445);
/// - tipos de contabilidad de un producto de ahorro: AccountingRuleType y SavingsProductDataValidator (accountingRule entre 1 y 3).
/// Fineract exige UN solo tipo de cuenta por rol; si la lista de aquí cambia, se revisa contra esos archivos.
/// </summary>
public sealed class RolesContablesFineractTests
{
    public static TheoryData<RolContableAhorro, int, TipoCuenta> RolesDeAhorro => new()
    {
        { RolContableAhorro.ReferenciaFondos, 1, TipoCuenta.Activo },            // SAVINGS_REFERENCE
        { RolContableAhorro.Control, 2, TipoCuenta.Pasivo },                      // SAVINGS_CONTROL
        { RolContableAhorro.InteresSobreAhorros, 3, TipoCuenta.Gastos },          // INTEREST_ON_SAVINGS
        { RolContableAhorro.IngresosPorCargos, 4, TipoCuenta.Ingresos },          // INCOME_FROM_FEES
        { RolContableAhorro.IngresosPorPenalidades, 5, TipoCuenta.Ingresos },     // INCOME_FROM_PENALTIES
        { RolContableAhorro.TransferenciasEnSuspenso, 10, TipoCuenta.Pasivo },    // TRANSFERS_SUSPENSE
        { RolContableAhorro.ControlSobregiro, 11, TipoCuenta.Activo },            // OVERDRAFT_PORTFOLIO_CONTROL
        { RolContableAhorro.IngresosPorInteres, 12, TipoCuenta.Ingresos },        // INCOME_FROM_INTEREST
        { RolContableAhorro.PerdidasDadasDeBaja, 13, TipoCuenta.Gastos },         // LOSSES_WRITTEN_OFF
        { RolContableAhorro.PasivoPorEscheat, 14, TipoCuenta.Pasivo },            // ESCHEAT_LIABILITY
        { RolContableAhorro.InteresCausadoPorPagar, 17, TipoCuenta.Pasivo },      // INTEREST_PAYABLE (accrual)
    };

    public static TheoryData<ActividadFinanciera, int, TipoCuenta> ActividadesFinancieras => new()
    {
        { ActividadFinanciera.ActivoTransferencia, 100, TipoCuenta.Activo },      // ASSET_TRANSFER
        { ActividadFinanciera.PasivoTransferencia, 200, TipoCuenta.Pasivo },      // LIABILITY_TRANSFER
        { ActividadFinanciera.EfectivoBovedaPrincipal, 101, TipoCuenta.Activo },  // CASH_AT_MAINVAULT
        { ActividadFinanciera.EfectivoVentanilla, 102, TipoCuenta.Activo },       // CASH_AT_TELLER
        { ActividadFinanciera.FondoOrigen, 103, TipoCuenta.Activo },              // ASSET_FUND_SOURCE
        { ActividadFinanciera.DividendosPorPagar, 201, TipoCuenta.Pasivo },       // PAYABLE_DIVIDENDS
        { ActividadFinanciera.BalanceInicialContra, 300, TipoCuenta.Patrimonio }, // OPENING_BALANCES_TRANSFER_CONTRA
    };

    [Theory]
    [MemberData(nameof(RolesDeAhorro))]
    public void Rol_TieneElIdYUnSoloTipoDeCuentaDeFineract(RolContableAhorro rol, int idFineract, TipoCuenta tipo)
    {
        Assert.Equal(idFineract, (int)rol);
        Assert.Equal(tipo, Assert.Single(rol.TiposPermitidos()));
    }

    [Fact]
    public void ElOraculoDeRoles_CubreTodosLosRolesDelEnum()
    {
        var delOraculo = RolesDeAhorro.Select(fila => (RolContableAhorro)fila[0]).Order();

        Assert.Equal(Enum.GetValues<RolContableAhorro>().Order(), delOraculo);
    }

    [Theory]
    [MemberData(nameof(ActividadesFinancieras))]
    public void Actividad_TieneElIdYUnSoloTipoDeCuentaDeFineract(ActividadFinanciera actividad, int idFineract, TipoCuenta tipo)
    {
        Assert.Equal(idFineract, (int)actividad);
        Assert.Equal(tipo, Assert.Single(actividad.TiposPermitidos()));
    }

    [Fact]
    public void ElOraculoDeActividades_CubreTodasLasActividadesDelEnum()
    {
        var delOraculo = ActividadesFinancieras.Select(fila => (ActividadFinanciera)fila[0]).Order();

        Assert.Equal(Enum.GetValues<ActividadFinanciera>().Order(), delOraculo);
    }

    [Fact]
    public void LosIdsDeRolesYActividadesNoSeSuperponen()
    {
        // Fineract distingue una actividad de un rol solo por su id (FinancialActivity.fromInt(id) != null).
        var roles = Enum.GetValues<RolContableAhorro>().Select(r => (int)r).ToHashSet();
        var actividades = Enum.GetValues<ActividadFinanciera>().Select(a => (int)a).ToHashSet();

        Assert.Empty(roles.Intersect(actividades));
    }

    [Fact]
    public void TipoDeContabilidad_AhorroSoloTieneLosValores1A3DeFineract()
    {
        // NONE=1, CASH_BASED=2, ACCRUAL_PERIODIC=3. ACCRUAL_UPFRONT=4 no es válido para ahorro.
        int[] esperados = [1, 2, 3];
        Assert.Equal(esperados, Enum.GetValues<TipoContabilidadAhorro>().Select(v => (int)v).Order());
        Assert.Equal(1, (int)TipoContabilidadAhorro.Ninguna);
        Assert.Equal(2, (int)TipoContabilidadAhorro.Caja);
        Assert.Equal(3, (int)TipoContabilidadAhorro.DevengoPeriodico);
    }

    [Theory]
    [InlineData("1.1.01.05.05", TipoCuenta.Activo)]
    [InlineData("2.1.01.35.05", TipoCuenta.Pasivo)]
    [InlineData("3.1.03.05.05", TipoCuenta.Patrimonio)]
    [InlineData("4.1.01.15.05", TipoCuenta.Gastos)]
    [InlineData("5.4.90.05.05", TipoCuenta.Ingresos)]
    public void ElTipoDeLaCuentaSeDerivaDelPrimerSegmentoDelPlanSeps(string codigo, TipoCuenta esperado)
    {
        // Es lo que hace comparable el tipo de cuenta de SEPS con ASSET/LIABILITY/EQUITY/EXPENSE/INCOME de Fineract.
        Assert.Equal(esperado, CuentaContable.Crear(codigo, "Cuenta", posteable: true).Tipo);
    }
}
