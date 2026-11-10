using SICAFIN.Application.Ahorros;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Tests.Application;

public sealed class CapitalizadorInteresTests
{
    [Fact]
    public void Retencion_MedioCentavo_RedondeaAlParMasCercano()
    {
        // Un año a 5 % sobre 250 devenga 12.50; con retención del 1 % son 0.125, un empate que HALF_EVEN (el modo de
        // redondeo del sistema) manda al centavo par, 0.12; HALF_UP daría 0.13.
        var cuenta = CuentaAhorro.Abrir("AHO-01-000050", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 5m, new DateOnly(2026, 1, 1));
        cuenta.Depositar(250m, cuenta.FechaApertura, "CAJERO1");
        var grupo = GrupoImpuesto.Crear("RETENCION_RENTA");
        grupo.AgregarTramo("Retención 1%", 1m, new DateOnly(2026, 1, 1), null, "2.5.04.05.10", "1.1.01.05.05");
        var tramo = grupo.TramoEn(new DateOnly(2026, 2, 1));
        var corte = new DateOnly(2027, 1, 1);

        cuenta.Devengar(corte);
        var abono = CapitalizadorInteres.Abonar(cuenta, corte, corte, tramo, "CAJERO1");

        Assert.NotNull(abono);
        Assert.Equal(12.50m, abono.Calculo.Bruto);
        Assert.Equal(0.12m, abono.Calculo.Retencion);
    }

    [Fact]
    public void SinInteresCausado_NoAbonaNada_YEElCorteAvanza()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000051", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 0m, new DateOnly(2026, 1, 1));
        cuenta.Depositar(250m, cuenta.FechaApertura, "CAJERO1");
        var corte = new DateOnly(2026, 2, 1);

        cuenta.Devengar(corte);
        var abono = CapitalizadorInteres.Abonar(cuenta, corte, corte, null, "CAJERO1");

        Assert.Null(abono);
        Assert.Equal(corte, cuenta.FechaUltimoInteres);
        Assert.Equal(250m, cuenta.Saldo);
    }
}
