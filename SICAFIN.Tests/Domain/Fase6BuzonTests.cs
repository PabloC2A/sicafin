using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Tests.Domain;

public sealed class Fase6BuzonTests
{
    [Fact]
    public void Solicitar_PublicaEvento()
    {
        var sol = SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            3, 0, null, "Apoyo", "OFICIAL1", new DateOnly(2026, 2, 1));
        Assert.Contains(sol.Eventos, e => e is SICAFIN.Domain.Creditos.Eventos.ReestructuraSolicitada);
    }

    [Fact]
    public void Dividendo_PublicaEventoConEjercicio()
    {
        var cuenta = CuentaAporte.Abrir("APO-01-000011", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 10m, new DateOnly(2026, 1, 1));
        cuenta.Comprar(10, "CAJERO1");
        cuenta.AcreditarDividendo(12.50m, "GERENTE1", 2025);
        var ev = Assert.IsType<SICAFIN.Domain.Aportes.Eventos.DividendoAcreditado>(
            cuenta.Eventos.OfType<SICAFIN.Domain.Aportes.Eventos.DividendoAcreditado>().Single());
        Assert.Equal(2025, ev.Ejercicio);
        Assert.Equal(12.50m, ev.Monto);
    }

    [Fact]
    public void Notificacion_Atajos_ArmanMensaje()
    {
        var suc = Guid.CreateVersion7();
        var n1 = Notificacion.CuotaVencida(suc, "CRE-01-1", 5, new DateOnly(2026, 3, 1));
        var n2 = Notificacion.CreditoPorAprobar(suc, "CRE-01-2", new DateOnly(2026, 3, 1));
        var n3 = Notificacion.TurnoSinCerrar(suc, new DateOnly(2026, 3, 1));
        Assert.Equal(TipoNotificacion.CuotaVencida, n1.Tipo);
        Assert.Equal(TipoNotificacion.CreditoPorAprobar, n2.Tipo);
        Assert.Equal(TipoNotificacion.TurnoSinCerrar, n3.Tipo);
        Assert.Contains("CRE-01-1", n1.Mensaje);
    }
}
