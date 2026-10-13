using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Creditos.Eventos;

namespace SICAFIN.Tests.Domain;

public sealed class CreditoTests
{
    private static readonly Guid ClienteId = Guid.CreateVersion7();
    private static readonly Guid ProductoId = Guid.CreateVersion7();
    private static readonly Guid SucursalId = Guid.CreateVersion7();

    private static Credito Solicitar(decimal monto = 1200m, int plazo = 12) =>
        Credito.Solicitar("CRE-01-000001", ClienteId, ProductoId, SucursalId, null,
            18m, 6m, 100m, 5000m, 24, requiereGarante: true,
            monto, plazo, new DateOnly(2026, 1, 5));

    private static Credito CreditoAprobado(int baseMoraDias = 360)
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5), baseMoraDias);
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        return credito;
    }

    private static Credito CreditoActivo(bool conGarante = false)
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, conGarante,
            1200m, 12, new DateOnly(2026, 1, 5));
        if (conGarante)
            credito.AgregarGarante(Guid.CreateVersion7(), "Juan Pérez", "1712345675", 1200m);
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 7));
        return credito;
    }

    [Fact]
    public void TablaFrancesa_CapitalSumaMonto()
    {
        var tabla = CalculadoraCredito.TablaFrancesa(1200m, 18m, 12);

        Assert.Equal(12, tabla.Count);
        Assert.Equal(1200m, tabla.Sum(l => l.Capital));
        Assert.True(tabla.All(l => l.Total == tabla[0].Total || l.Numero == 12));
    }

    [Fact]
    public void CuotaMensual_TasaCero_RedondeaElEmpateAlPar()
    {
        // 10,05 / 2 = 5,025 y 10,15 / 2 = 5,075: el empate va al centavo par.
        Assert.Equal(5.02m, CalculadoraCredito.CuotaMensual(10.05m, 0m, 2));
        Assert.Equal(5.08m, CalculadoraCredito.CuotaMensual(10.15m, 0m, 2));
    }

    [Fact]
    public void TablaFrancesa_TasaCero_UltimaCuotaAbsorbeSinNegativos()
    {
        var tabla = CalculadoraCredito.TablaFrancesa(100m, 0m, 6);

        Assert.Equal(100m, tabla.Sum(l => l.Capital));
        Assert.All(tabla, l => Assert.Equal(0m, l.Interes));
    }

    [Fact]
    public void Solicitar_FueraDeRango_Lanza()
    {
        Assert.Contains("El monto debe estar entre", Assert.Throws<DomainException>(() =>
            Solicitar(monto: 50m)).Message);
    }

    [Fact]
    public void Solicitar_TasaTresDecimales_Lanza()
    {
        Assert.Contains("Las tasas admiten máximo", Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001",
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), null,
            18.125m, 6m, 100m, 5000m, 24, false, 1200m, 12, new DateOnly(2026, 1, 5))).Message);
    }

    [Fact]
    public void Aprobar_SinGaranteExigido_Lanza()
    {
        var credito = Solicitar();

        Assert.Contains("El producto exige al menos un garante activo", Assert.Throws<DomainException>(() =>
            credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6))).Message);
    }

    [Fact]
    public void Aprobar_ConGarante_GeneraTabla()
    {
        var credito = Solicitar();
        credito.AgregarGarante(Guid.CreateVersion7(), "Maria Lopez", "1701234567", 1200m);

        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));

        Assert.Equal(EstadoCredito.Aprobado, credito.Estado);
        Assert.Equal(12, credito.Cuotas.Count);
        Assert.Equal(1200m, credito.Cuotas.Sum(c => c.Capital));
        Assert.Equal(new DateOnly(2026, 2, 6), credito.Cuotas[0].Vencimiento);
    }

    [Fact]
    public void Garante_PropioSolicitante_Lanza()
    {
        var credito = Solicitar();

        Assert.Contains("El solicitante no puede ser su propio garante", Assert.Throws<DomainException>(() =>
            credito.AgregarGarante(ClienteId, "Juan Perez", "1101010104", 1200m)).Message);
    }

    [Fact]
    public void Desembolsar_SinAprobar_Lanza()
    {
        var credito = Solicitar();

        Assert.Contains("Solo se desembolsan créditos aprobados", Assert.Throws<DomainException>(() =>
            credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 7))).Message);
    }

    [Fact]
    public void MoraCuota_Base360_MayorQueBase365()
    {
        var c360 = CreditoAprobado(360);
        var c365 = CreditoAprobado(365);
        var fecha = new DateOnly(2026, 6, 6);

        var m360 = c360.MoraCuota(c360.Cuotas[0], fecha);
        var m365 = c365.MoraCuota(c365.Cuotas[0], fecha);

        Assert.True(m360 > 0m);
        Assert.True(m365 > 0m);
        Assert.True(m360 > m365);
    }

    [Fact]
    public void BaseMora_FueraDe360o365_Lanza()
    {
        Assert.Contains("La base anual de mora es", Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001",
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), null,
            18m, 6m, 100m, 5000m, 24, false, 1200m, 12, new DateOnly(2026, 1, 5), 300)).Message);
    }

    [Fact]
    public void PagoTotal_ConMora_CierraEnPagado()
    {
        var credito = CreditoAprobado(365);
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 7));
        var fecha = new DateOnly(2026, 2, 16);
        var total = credito.TotalAdeudado(fecha);

        credito.AplicarPagoConCargos(total, fecha, Guid.CreateVersion7(), "CAJERO1", true);

        Assert.Equal(EstadoCredito.Pagado, credito.Estado);
    }

    [Fact]
    public void EjecutarGarante_AmortizaDeudaConDesglose()
    {
        var credito = CreditoActivo(conGarante: true);

        var (indice, monto) = credito.EjecutarGarante(0, 500m, "CAJERO1", new DateOnly(2026, 1, 10));

        Assert.Equal(0, indice);
        Assert.Equal(500m, monto);
        Assert.True(credito.SaldoCapital < 1200m);
        Assert.Equal(500m, credito.Garantes[0].MontoEjecutado);
        var cobro = credito.Transacciones.Single(t => t.Tipo == TipoTransaccionCredito.EjecucionGarante);
        Assert.Equal(500m, cobro.Monto);
        Assert.Equal(cobro.Monto - credito.SaldoAFavor,
            cobro.ACapital + cobro.AInteres + cobro.AMora + cobro.ACargo);
    }

    [Fact]
    public void EjecutarGarante_DevuelveElDesgloseConLoQueSeAsienta_YElSobrepagoSeSeparaDelCobro()
    {
        var credito = CreditoActivo(conGarante: true);

        var ejecucion = credito.EjecutarGarante(0, 500m, "CAJERO1", new DateOnly(2026, 1, 10));

        var cobro = credito.Transacciones.Single(t => t.Tipo == TipoTransaccionCredito.EjecucionGarante);
        Assert.Equal(cobro.ACapital, ejecucion.ACapital);
        Assert.Equal(cobro.AInteres, ejecucion.AInteres);
        Assert.Equal(cobro.AMora, ejecucion.AMora);
        Assert.Equal(cobro.ACargo, ejecucion.ACargo);
        Assert.Equal(ejecucion.Monto,
            ejecucion.ACapital + ejecucion.AInteres + ejecucion.AMora + ejecucion.ACargo + ejecucion.Sobrepago);
        Assert.True(ejecucion.ACapital > 0, "El cobro del garante amortiza capital: debe acreditar la cartera.");
    }

    [Fact]
    public void Garante_Ejecutar_DescuentaSaldo()
    {
        var credito = Credito.Solicitar("CRE-01-000002", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: true,
            1000m, 12, new DateOnly(2026, 1, 5));
        credito.AgregarGarante(Guid.CreateVersion7(), "Juan Pérez", "1712345675", 500m);
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));

        credito.EjecutarGarante(0, 200m, "CAJERO1", new DateOnly(2026, 3, 1));

        Assert.Equal(300m, credito.Garantes[0].SaldoGarantia);
        Assert.Equal(EstadoGarante.Activo, credito.Garantes[0].Estado);
        credito.EjecutarGarante(0, 300m, "CAJERO1", new DateOnly(2026, 3, 2));
        Assert.Equal(EstadoGarante.Ejecutado, credito.Garantes[0].Estado);
    }

    [Fact]
    public void Garantia_Avaluo_CalculaCobertura()
    {
        var g = new GarantiaCredito("Moto", 2000m);
        g.RegistrarAvaluo(1500m, new DateOnly(2026, 1, 10), 1000m);
        Assert.Equal(150m, g.CoberturaPorcentaje);
    }

    [Fact]
    public void Desglose_ExcedeMonto_Lanza()
    {
        var tx = new TransaccionCredito(TipoTransaccionCredito.Pago, 100m,
            new DateOnly(2026, 1, 10), "CAJERO1");

        Assert.Contains("El desglose excede el monto de la transacción", Assert.Throws<DomainException>(() => tx.DefinirDesglose(60m, 50m, 0m, 0m)).Message);
    }

    [Fact]
    public void SolicitarReestructura_PublicaEvento()
    {
        var sol = SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            3, 0, null, "Apoyo", "OFICIAL1", new DateOnly(2026, 2, 1));
        Assert.Contains(sol.Eventos, e => e is ReestructuraSolicitada);
    }

    [Fact]
    public void Reestructura_CuatroOjos_ExigeDistintoAprobador()
    {
        var sol = SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            3, 0, null, "Baja ventas", "OFICIAL1", new DateOnly(2026, 2, 1));
        Assert.Contains("El aprobador debe ser distinto del solicitante", Assert.Throws<DomainException>(() =>
            sol.Aprobar("OFICIAL1", new DateOnly(2026, 2, 2))).Message);
    }

    [Fact]
    public void Reestructura_ConservaFotoDePendientes()
    {
        var credito = CreditoActivo();
        var solicitud = SolicitudReestructura.Solicitar(credito.Id, TipoReestructura.ExtensionPlazo,
            6, 0, null, "Alivio de cuota", "OFICIAL1", new DateOnly(2026, 2, 1));
        solicitud.Aprobar("GERENTE1", new DateOnly(2026, 2, 2));

        credito.AplicarReestructura(solicitud, new DateOnly(2026, 2, 3));
        solicitud.MarcarAplicada("GERENTE1");

        Assert.Equal(12, credito.CuotasRetiradas.Count);
        Assert.Equal(18, credito.Cuotas.Count);
        Assert.Equal(1200m, credito.Cuotas.Sum(c => c.Capital));
        Assert.Equal("GERENTE1", solicitud.ModificadoPor);
    }

    [Fact]
    public void Reestructura_RegeneraSoloPendientes()
    {
        var credito = CreditoActivo();
        credito.AplicarPago(credito.Cuotas[0].Total, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1");
        var pagadasAntes = credito.Cuotas.Count(c => c.Estado == EstadoCuota.Pagada);

        var sol = SolicitudReestructura.Solicitar(credito.Id, TipoReestructura.ExtensionPlazo,
            3, 1, null, "Apoyo socio", "OFICIAL1", new DateOnly(2026, 2, 7));
        sol.Aprobar("GERENTE1", new DateOnly(2026, 2, 8));
        credito.AplicarReestructura(sol, new DateOnly(2026, 2, 8));

        Assert.Equal(pagadasAntes, credito.Cuotas.Count(c => c.Estado == EstadoCuota.Pagada));
        Assert.Equal(1, credito.Reestructuras);
        Assert.Equal(EstadoSolicitudReestructura.Aprobada, sol.Estado);
        // 11 pendientes + 3 extra = 14 nuevas + 1 pagada = 15 cuotas.
        Assert.Equal(15, credito.Cuotas.Count);
        Assert.Contains(credito.Transacciones, t => t.Tipo == TipoTransaccionCredito.Reestructura);
    }

    [Fact]
    public void Rechazar_SinUsuario_LanzaDominio()
    {
        var solicitud = SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            6, 0, null, "Motivo", "OFICIAL1", new DateOnly(2026, 2, 1));

        Assert.Contains("El usuario que rechaza es obligatorio", Assert.Throws<DomainException>(() => solicitud.Rechazar("Motivo", "")).Message);
    }

    [Fact]
    public void HistorialOficial_ExigeCambio()
    {
        var mismo = Guid.CreateVersion7();
        Assert.Contains("El oficial no cambia", Assert.Throws<DomainException>(() =>
            HistorialOficialCredito.Crear(Guid.CreateVersion7(), mismo,
                mismo, new DateOnly(2026, 2, 1), "Rotación", "GERENTE1")).Message);
    }

    [Fact]
    public void Buro_ScoreBajo_ExigeGarante()
    {
        var v = VerificacionBuro.Registrar(Guid.CreateVersion7(), "EQUIFAX", 400,
            new DateOnly(2026, 2, 1), "{}", 600);
        Assert.True(v.ExigeGaranteAdicional);
        var ok = VerificacionBuro.Registrar(Guid.CreateVersion7(), "EQUIFAX", 700,
            new DateOnly(2026, 2, 1), "{}", 600);
        Assert.False(ok.ExigeGaranteAdicional);
    }
}
