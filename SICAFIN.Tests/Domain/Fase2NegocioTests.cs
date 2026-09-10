using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Tests.Domain;

public sealed class Fase2NegocioTests
{
    private static Credito CreditoActivo()
    {
        var c = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        c.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        c.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        return c;
    }

    [Fact]
    public void Reestructura_CuatroOjos_ExigeDistintoAprobador()
    {
        var sol = SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            3, 0, null, "Baja ventas", "OFICIAL1", new DateOnly(2026, 2, 1));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            sol.Aprobar("OFICIAL1", new DateOnly(2026, 2, 2)));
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
    public void Ahorro_Cargo_Y_Retencion_Descuentan()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 5m, new DateOnly(2026, 1, 1));
        cuenta.Depositar(100m, "CAJERO1");
        cuenta.AplicarCargo(2.50m, "CAJERO1", "Mantenimiento");
        cuenta.AplicarRetencion(0.50m, "CAJERO1");
        Assert.Equal(97m, cuenta.Saldo);
        Assert.Contains(cuenta.Movimientos, m => m.Tipo == TipoMovimientoAhorro.Cargo);
        Assert.Contains(cuenta.Movimientos, m => m.Tipo == TipoMovimientoAhorro.Retencion);
    }

    [Fact]
    public void Aporte_Dividendo_QuedaPorPagar()
    {
        var cuenta = CuentaAporte.Abrir("APO-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 10m, new DateOnly(2026, 1, 1));
        cuenta.Comprar(10, "CAJERO1");
        cuenta.AcreditarDividendo(25.50m, "GERENTE1");
        Assert.Equal(25.50m, cuenta.ExcedentePorPagar);
        var pagado = cuenta.PagarDividendo("CAJERO1");
        Assert.Equal(25.50m, pagado);
        Assert.Equal(0m, cuenta.ExcedentePorPagar);
    }

    [Fact]
    public void Notificacion_MarcarLeida()
    {
        var n = Notificacion.Crear(Guid.CreateVersion7(), TipoNotificacion.CuotaVencida,
            "Cuota vencida CRE-01-1", new DateOnly(2026, 2, 10));
        Assert.False(n.Leida);
        n.MarcarLeida();
        Assert.True(n.Leida);
    }

    [Fact]
    public void HistorialOficial_ExigeCambio()
    {
        var mismo = Guid.CreateVersion7();
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            HistorialOficialCredito.Crear(Guid.CreateVersion7(), mismo,
                mismo, new DateOnly(2026, 2, 1), "Rotación", "GERENTE1"));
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
