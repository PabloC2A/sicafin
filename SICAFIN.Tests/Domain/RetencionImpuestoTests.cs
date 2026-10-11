using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Retención de impuesto sobre el interés frente a Fineract: el producto tiene withHoldTax + taxGroup, la cuenta copia
/// ambos al abrirse y se puede apagar sola (ClientSavingsIntegrationTest.testSavingsAccount_WITH_WITHHOLD_TAX y
/// ..._DISABLE_AT_ACCOUNT_LEVEL), un monto nulo o cero no retiene (SavingsAccountWithHoldTaxNullAmountTest) y la tarifa
/// se cambia hacia adelante dejando historial (TaxComponent.update).
/// </summary>
public sealed class RetencionImpuestoTests
{
    private static readonly Guid Grupo = Guid.CreateVersion7();
    private static readonly DateOnly Hoy = new(2026, 10, 9);

    private static GrupoImpuesto GrupoRetencion(decimal porcentaje = 2m, DateOnly? desde = null)
    {
        var grupo = GrupoImpuesto.Crear(GrupoImpuesto.NombreRetencionRenta);
        grupo.AgregarTramo($"Retención {porcentaje}%", porcentaje, desde ?? new DateOnly(2024, 1, 1), null,
            "4.1.01.15.05", "2.5.05.10");
        return grupo;
    }

    private static CuentaAhorro Cuenta(bool retiene, Guid? grupo) =>
        CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            5m, new DateOnly(2026, 1, 1), retieneImpuesto: retiene, grupoImpuestoId: grupo);

    // ---- Producto -------------------------------------------------------------

    [Fact]
    public void Producto_QueRetieneSinGrupo_Lanza()
    {
        Assert.Contains("exige su grupo de impuesto", Assert.Throws<DomainException>(() =>
            ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m, retieneImpuesto: true)).Message);
        Assert.Contains("exige su grupo de impuesto", Assert.Throws<DomainException>(() =>
            ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m, retieneImpuesto: true,
                grupoImpuestoId: Guid.Empty)).Message);
    }

    [Fact]
    public void Producto_QueRetieneConGrupo_LoGuarda()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
            retieneImpuesto: true, grupoImpuestoId: Grupo);

        Assert.True(producto.RetieneImpuesto);
        Assert.Equal(Grupo, producto.GrupoImpuestoId);
    }

    [Fact]
    public void Producto_SinRetencion_NoGuardaGrupoAunqueSeIndique()
    {
        // Fineract: al no retener se borra el grupo del producto.
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
            retieneImpuesto: false, grupoImpuestoId: Grupo);

        Assert.False(producto.RetieneImpuesto);
        Assert.Null(producto.GrupoImpuestoId);
    }

    [Fact]
    public void Producto_PorOmision_NoRetiene()
    {
        // El dominio sigue a Fineract (withHoldTax = false); la política de retener por omisión es de la aplicación.
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m);

        Assert.False(producto.RetieneImpuesto);
        Assert.Null(producto.GrupoImpuestoId);
    }

    [Fact]
    public void Producto_ConfigurarRetencion_ApagarBorraElGrupoYEncenderloLoExige()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
            retieneImpuesto: true, grupoImpuestoId: Grupo);

        producto.ConfigurarRetencion(false, Grupo);
        Assert.False(producto.RetieneImpuesto);
        Assert.Null(producto.GrupoImpuestoId);

        Assert.Contains("exige su grupo de impuesto",
            Assert.Throws<DomainException>(() => producto.ConfigurarRetencion(true, null)).Message);
        Assert.False(producto.RetieneImpuesto);

        var otro = Guid.CreateVersion7();
        producto.ConfigurarRetencion(true, otro);
        Assert.True(producto.RetieneImpuesto);
        Assert.Equal(otro, producto.GrupoImpuestoId);
    }

    // ---- Cuenta ---------------------------------------------------------------

    [Fact]
    public void Cuenta_CopiaLaRetencionDelProductoAlAbrirse()
    {
        var cuenta = Cuenta(retiene: true, grupo: Grupo);

        Assert.True(cuenta.RetieneImpuesto);
        Assert.Equal(Grupo, cuenta.GrupoImpuestoId);
    }

    [Fact]
    public void Cuenta_QueRetieneSinGrupo_Lanza()
    {
        Assert.Contains("exige su grupo de impuesto",
            Assert.Throws<DomainException>(() => Cuenta(retiene: true, grupo: null)).Message);
        Assert.Contains("exige su grupo de impuesto",
            Assert.Throws<DomainException>(() => Cuenta(retiene: true, grupo: Guid.Empty)).Message);
    }

    [Fact]
    public void Cuenta_ConGrupoVacio_QuedaSinGrupo()
    {
        // Un Guid vacío no es un grupo: se normaliza a nulo para que "tiene grupo" signifique algo.
        var cuenta = Cuenta(retiene: false, grupo: Guid.Empty);

        Assert.Null(cuenta.GrupoImpuestoId);
        Assert.Contains("no puede retener",
            Assert.Throws<DomainException>(() => cuenta.ConfigurarRetencion(true)).Message);
    }

    [Fact]
    public void Cuenta_SePuedeApagarYEncenderConservandoElGrupo()
    {
        // Fineract: ..._DISABLE_AT_ACCOUNT_LEVEL apaga solo esa cuenta; el grupo del producto sigue ahí.
        var cuenta = Cuenta(retiene: true, grupo: Grupo);

        cuenta.ConfigurarRetencion(false);
        Assert.False(cuenta.RetieneImpuesto);
        Assert.Equal(Grupo, cuenta.GrupoImpuestoId);

        cuenta.ConfigurarRetencion(true);
        Assert.True(cuenta.RetieneImpuesto);
    }

    [Fact]
    public void Cuenta_SinGrupo_NoPuedeEncenderLaRetencion()
    {
        // Fineract: "not.supported.for.this.account" cuando se activa withHoldTax sin taxGroup.
        var cuenta = Cuenta(retiene: false, grupo: null);

        var ex = Assert.Throws<DomainException>(() => cuenta.ConfigurarRetencion(true));

        Assert.Contains("no retiene", ex.Message);
        Assert.False(cuenta.RetieneImpuesto);
    }

    [Fact]
    public void Cuenta_Cerrada_NoCambiaSuRetencion()
    {
        var cuenta = Cuenta(retiene: true, grupo: Grupo);
        cuenta.Cerrar(cuenta.FechaApertura, "T");

        var ex = Assert.Throws<DomainException>(() => cuenta.ConfigurarRetencion(false));

        Assert.Contains("está cerrada", ex.Message);
        Assert.True(cuenta.RetieneImpuesto);
    }

    // ---- Cálculo del impuesto ---------------------------------------------------

    [Theory]
    [InlineData(12.50, 1, 0.12)]   // 0.125: el empate va al centavo par (HALF_EVEN de Fineract)
    [InlineData(13.50, 1, 0.14)]   // 0.135: el empate también va al par, aquí hacia arriba
    [InlineData(11.84, 2, 0.24)]   // 0.2368
    [InlineData(11.84, 10, 1.18)]  // 1.184
    [InlineData(0.04, 2, 0.00)]    // 0.0008
    [InlineData(100, 0, 0.00)]
    public void CalcularImpuesto_RedondeaAlCentavoConHalfEven(double baseImponible, double porcentaje, double esperado)
    {
        var tramo = TramoDe((decimal)porcentaje);

        Assert.Equal((decimal)esperado, tramo.CalcularImpuesto((decimal)baseImponible));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void CalcularImpuesto_SinBasePositiva_NoRetiene(int baseImponible)
    {
        // Fineract: monto nulo o cero no genera retención (SavingsAccountWithHoldTaxNullAmountTest).
        Assert.Equal(0m, TramoDe(10m).CalcularImpuesto(baseImponible));
    }

    // ---- Cambio de tarifa ---------------------------------------------------------

    [Fact]
    public void CambiarTarifa_CierraElTramoAbiertoElDiaAnteriorYAbreElNuevo()
    {
        var grupo = GrupoRetencion(2m, new DateOnly(2024, 1, 1));
        var inicio = new DateOnly(2026, 11, 1);

        grupo.CambiarTarifa("Retención 3%", 3m, inicio, Hoy);

        Assert.Equal(2, grupo.Tramos.Count);
        Assert.Equal(2m, grupo.TasaEn(inicio.AddDays(-1)));   // la anterior rige hasta la víspera
        Assert.Equal(3m, grupo.TasaEn(inicio));               // la nueva rige desde su fecha, inclusive
        Assert.Equal(2m, grupo.TasaEn(new DateOnly(2025, 5, 5))); // el historial no se pierde
        Assert.Null(grupo.TasaEn(new DateOnly(2023, 12, 31)));
        Assert.Equal(inicio.AddDays(-1), grupo.Tramos.Single(t => t.Porcentaje == 2m).VigenteHasta);
        Assert.Null(grupo.Tramos.Single(t => t.Porcentaje == 3m).VigenteHasta);
    }

    [Fact]
    public void CambiarTarifa_HeredaLasCuentasSalvoQueSeIndiquenOtras()
    {
        var grupo = GrupoRetencion();
        grupo.CambiarTarifa("Retención 3%", 3m, new DateOnly(2026, 11, 1), Hoy);
        // El 3 % ya rige el 2026-11-15: el siguiente cambio lo cierra en lugar de reemplazarlo.
        grupo.CambiarTarifa("Retención 4%", 4m, new DateOnly(2027, 1, 1), new DateOnly(2026, 11, 15),
            cuentaHaberCodigo: "2.5.05.05");

        var tercero = grupo.Tramos.Single(t => t.Porcentaje == 4m);
        Assert.Equal("4.1.01.15.05", tercero.CuentaDebeCodigo);   // heredada
        Assert.Equal("2.5.05.05", tercero.CuentaHaberCodigo);     // indicada
        Assert.Equal("2.5.05.10", grupo.Tramos.Single(t => t.Porcentaje == 3m).CuentaHaberCodigo);
    }

    [Theory]
    [InlineData(0)]   // hoy mismo
    [InlineData(-30)] // en el pasado
    public void CambiarTarifa_NoSeRetroactiva(int diasRespectoAHoy)
    {
        var grupo = GrupoRetencion();

        var ex = Assert.Throws<DomainException>(() =>
            grupo.CambiarTarifa("Retención 3%", 3m, Hoy.AddDays(diasRespectoAHoy), Hoy));

        Assert.Contains("posterior a hoy", ex.Message);
        Assert.Single(grupo.Tramos);
        Assert.Null(grupo.Tramos[0].VigenteHasta);
    }

    [Theory]
    [InlineData(2024, 1, 1)]   // el mismo día en que empezó la vigente
    [InlineData(2023, 12, 1)]  // antes de que empezara
    public void CambiarTarifa_ConUnCambioProgramado_NoAdmiteFechasAnterioresALaVigente(int anio, int mes, int dia)
    {
        var grupo = GrupoRetencion(2m, new DateOnly(2024, 1, 1));
        grupo.CambiarTarifa("Retención 3%", 3m, new DateOnly(2027, 1, 1), Hoy);

        // La vigente (2 %) rige desde 2024: una fecha de inicio igual o anterior es pasado y se rechaza por no ser
        // posterior a hoy (y, aun así, el reemplazo del programado se valida entero antes de modificar nada).
        var ex = Assert.Throws<DomainException>(() =>
            grupo.CambiarTarifa("Retención 4%", 4m, new DateOnly(anio, mes, dia), Hoy));

        Assert.Contains("posterior a hoy", ex.Message);
        Assert.Equal(2, grupo.Tramos.Count);
        Assert.Equal(new DateOnly(2026, 12, 31), grupo.Tramos.Single(t => t.Porcentaje == 2m).VigenteHasta);
        Assert.Null(grupo.Tramos.Single(t => t.Porcentaje == 3m).VigenteHasta);
    }

    [Fact]
    public void CambiarTarifa_ConUnPredecesorQueAunNoRige_NoAdmiteIniciarAntesQueElPredecesor()
    {
        // La regla «después del inicio de la vigente» solo se alcanza cuando el tramo que se reabre todavía no rige:
        // con un predecesor en el pasado la fecha ya habría fallado por no ser posterior a hoy.
        var grupo = GrupoImpuesto.Crear("G");
        grupo.AgregarTramo("T0", 2m, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), "4.1.01.15.05", "2.5.05.10");
        grupo.AgregarTramo("T1", 3m, new DateOnly(2027, 1, 1), null, "4.1.01.15.05", "2.5.05.10");

        var ex = Assert.Throws<DomainException>(() =>
            grupo.CambiarTarifa("T2", 4m, new DateOnly(2026, 11, 20), Hoy));

        Assert.Contains("después del inicio de la vigente", ex.Message);
        Assert.Equal(2, grupo.Tramos.Count);
        Assert.Equal(new DateOnly(2026, 12, 31), grupo.Tramos.Single(t => t.Porcentaje == 2m).VigenteHasta);
        Assert.Null(grupo.Tramos.Single(t => t.Porcentaje == 3m).VigenteHasta);
    }

    [Theory]
    [InlineData(2026, 11, 15)]  // después de la fecha que se corrige
    [InlineData(2026, 10, 20)]  // antes de la fecha que se corrige, pero posterior a hoy
    public void CambiarTarifa_UnCambioProgramadoSeReemplazaAntesDeRegir(int anio, int mes, int dia)
    {
        // Se programó 20 % en lugar de 2 %: mientras no rija se puede corregir, y la tarifa errónea no queda en el historial.
        var grupo = GrupoRetencion(2m, new DateOnly(2024, 1, 1));
        grupo.CambiarTarifa("Retención 20%", 20m, new DateOnly(2026, 11, 1), Hoy);
        var inicio = new DateOnly(anio, mes, dia);

        grupo.CambiarTarifa("Retención 2,5%", 2.5m, inicio, Hoy);

        Assert.Equal(2, grupo.Tramos.Count);
        Assert.DoesNotContain(grupo.Tramos, t => t.Porcentaje == 20m);
        Assert.Equal(inicio.AddDays(-1), grupo.Tramos.Single(t => t.Porcentaje == 2m).VigenteHasta);
        Assert.Null(grupo.Tramos.Single(t => t.Porcentaje == 2.5m).VigenteHasta);
        Assert.Equal(2m, grupo.TasaEn(inicio.AddDays(-1)));
        Assert.Equal(2.5m, grupo.TasaEn(inicio));
        Assert.Equal(2.5m, grupo.TasaEn(new DateOnly(2026, 12, 31)));
    }

    [Fact]
    public void CambiarTarifa_UnaTarifaYaVigenteNoSeReemplaza_SeCierraYQuedaEnElHistorial()
    {
        var grupo = GrupoRetencion(2m, new DateOnly(2024, 1, 1));
        grupo.CambiarTarifa("Retención 3%", 3m, new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 1));

        // Con el 3 % ya rigiendo (hoy 2026-10-09) el siguiente cambio lo cierra: lo que ya aplicó es historia.
        grupo.CambiarTarifa("Retención 4%", 4m, new DateOnly(2026, 10, 20), Hoy);

        Assert.Equal(3, grupo.Tramos.Count);
        Assert.Equal(new DateOnly(2026, 10, 19), grupo.Tramos.Single(t => t.Porcentaje == 3m).VigenteHasta);
        Assert.Equal(3m, grupo.TasaEn(new DateOnly(2026, 10, 9)));
        Assert.Equal(4m, grupo.TasaEn(new DateOnly(2026, 10, 20)));
    }

    [Fact]
    public void CambiarTarifa_ElUnicoTramoProgramadoSeReemplazaPorElNuevo()
    {
        // Un grupo cuya primera tarifa aún no rige: no hay anterior que reabrir, el reemplazo es el único tramo.
        var grupo = GrupoRetencion(2m, new DateOnly(2027, 1, 1));

        grupo.CambiarTarifa("Retención 3%", 3m, new DateOnly(2026, 12, 1), Hoy);

        Assert.Single(grupo.Tramos);
        Assert.Equal(3m, grupo.Tramos[0].Porcentaje);
        Assert.Equal(new DateOnly(2026, 12, 1), grupo.Tramos[0].VigenteDesde);
        Assert.Null(grupo.Tramos[0].VigenteHasta);
    }

    [Fact]
    public void CambiarTarifa_ReemplazoInvalido_DejaIntactoElCambioProgramado()
    {
        var grupo = GrupoRetencion(2m, new DateOnly(2024, 1, 1));
        grupo.CambiarTarifa("Retención 20%", 20m, new DateOnly(2026, 11, 1), Hoy);

        var ex = Assert.Throws<DomainException>(() =>
            grupo.CambiarTarifa("Retención 120%", 120m, new DateOnly(2026, 11, 15), Hoy));

        // Ni se descartó el programado ni se reabrió/cerró el anterior: todo o nada.
        Assert.Contains("entre 0 y 100", ex.Message);
        Assert.Equal(2, grupo.Tramos.Count);
        Assert.Equal(20m, grupo.Tramos.Single(t => t.VigenteHasta is null).Porcentaje);
        Assert.Equal(new DateOnly(2026, 10, 31), grupo.Tramos.Single(t => t.Porcentaje == 2m).VigenteHasta);
    }

    [Fact]
    public void CambiarTarifa_SinTramoAbierto_Lanza()
    {
        var vacio = GrupoImpuesto.Crear("VACIO");
        Assert.Contains("no tiene un tramo abierto", Assert.Throws<DomainException>(() =>
            vacio.CambiarTarifa("Retención 3%", 3m, new DateOnly(2026, 11, 1), Hoy)).Message);

        var cerrado = GrupoRetencion();
        cerrado.CerrarTramo("Retención 2%", new DateOnly(2025, 12, 31));
        Assert.Contains("no tiene un tramo abierto", Assert.Throws<DomainException>(() =>
            cerrado.CambiarTarifa("Retención 3%", 3m, new DateOnly(2026, 11, 1), Hoy)).Message);
    }

    [Fact]
    public void CambiarTarifa_PorcentajeInvalido_NoDejaElGrupoAMedias()
    {
        var grupo = GrupoRetencion();

        var ex = Assert.Throws<DomainException>(() =>
            grupo.CambiarTarifa("Retención 120%", 120m, new DateOnly(2026, 11, 1), Hoy));

        Assert.Contains("entre 0 y 100", ex.Message);
        Assert.Single(grupo.Tramos);
        Assert.Null(grupo.Tramos[0].VigenteHasta);
    }

    // ---- Grupo usable ---------------------------------------------------------------

    [Fact]
    public void ExigirUsable_AceptaUnGrupoActivoConTramos()
    {
        Assert.Null(Record.Exception(() => GrupoRetencion().ExigirUsable()));
    }

    [Fact]
    public void ExigirUsable_RechazaUnGrupoSinTramos()
    {
        // Fineract: "validation.msg.at.least.one.tax.component.required".
        var ex = Assert.Throws<DomainException>(() => GrupoImpuesto.Crear("VACIO").ExigirUsable());

        Assert.Contains("ningún tramo", ex.Message);
    }

    [Fact]
    public void ExigirUsable_RechazaUnGrupoInactivo()
    {
        var grupo = GrupoRetencion();
        grupo.Desactivar();

        var ex = Assert.Throws<DomainException>(grupo.ExigirUsable);

        Assert.Contains("está inactivo", ex.Message);
    }

    private static TramoImpuesto TramoDe(decimal porcentaje)
    {
        var grupo = GrupoImpuesto.Crear("G");
        grupo.AgregarTramo($"T {porcentaje}", porcentaje, new DateOnly(2024, 1, 1), null, "4.1.01.15.05", "2.5.05.10");
        return grupo.Tramos[0];
    }
}
