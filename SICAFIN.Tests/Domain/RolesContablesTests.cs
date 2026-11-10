using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Oráculo de identificadores de los roles y actividades contables: cada id y el tipo de cuenta que exige. Los valores
/// son los del catálogo de referencia (ver <c>docs/04-referencia-fineract</c>); los comentarios de la derecha son el
/// nombre del rol o actividad en esa referencia. Cada rol exige UN solo tipo de cuenta; si la lista de aquí cambia, se
/// revisa contra esa referencia.
/// </summary>
public sealed class RolesContablesTests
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

    /// <summary>
    /// Actividades que SICAFIN agrega y la referencia no tiene. La declaración de excedentes es allí un asiento manual; aquí el
    /// reparto la asienta, y necesita la cuenta de patrimonio de la organización contra la que se declara.
    /// </summary>
    public static TheoryData<ActividadFinanciera, int, TipoCuenta> ActividadesPropias => new()
    {
        { ActividadFinanciera.ExcedentesPorDistribuir, 301, TipoCuenta.Patrimonio },
    };

    [Theory]
    [MemberData(nameof(RolesDeAhorro))]
    public void Rol_TieneElIdYUnSoloTipoDeCuenta(RolContableAhorro rol, int id, TipoCuenta tipo)
    {
        Assert.Equal(id, (int)rol);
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
    public void Actividad_TieneElIdYUnSoloTipoDeCuenta(ActividadFinanciera actividad, int id, TipoCuenta tipo)
    {
        Assert.Equal(id, (int)actividad);
        Assert.Equal(tipo, Assert.Single(actividad.TiposPermitidos()));
    }

    [Theory]
    [MemberData(nameof(ActividadesPropias))]
    public void ActividadPropia_TieneSuIdYUnSoloTipoDeCuenta_SinChocarConLasDeLaReferencia(
        ActividadFinanciera actividad, int id, TipoCuenta tipo)
    {
        Assert.Equal(id, (int)actividad);
        Assert.Equal(tipo, Assert.Single(actividad.TiposPermitidos()));
        Assert.DoesNotContain(ActividadesFinancieras, fila => (int)fila[1] == id);
    }

    [Fact]
    public void ElOraculoDeActividades_CubreTodasLasActividadesDelEnum()
    {
        var delOraculo = ActividadesFinancieras.Concat(ActividadesPropias)
            .Select(fila => (ActividadFinanciera)fila[0]).Order();

        Assert.Equal(Enum.GetValues<ActividadFinanciera>().Order(), delOraculo);
    }

    [Fact]
    public void LosIdsDeRolesYActividadesNoSeSuperponen()
    {
        // Una actividad se distingue de un rol solo por su id: no pueden compartirlo.
        var roles = Enum.GetValues<RolContableAhorro>().Select(r => (int)r).ToHashSet();
        var actividades = Enum.GetValues<ActividadFinanciera>().Select(a => (int)a).ToHashSet();

        Assert.Empty(roles.Intersect(actividades));
    }

    [Fact]
    public void TipoDeContabilidad_AhorroSoloTieneLosValores1A3()
    {
        // Ninguna=1, Caja=2, DevengoPeriodico=3. El devengo inicial (4) no es válido para ahorro.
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
        // Es lo que hace comparable el tipo de cuenta de la SEPS con activo, pasivo, patrimonio, gasto e ingreso.
        Assert.Equal(esperado, CuentaContable.Crear(codigo, "Cuenta", posteable: true).Tipo);
    }
}
