using SICAFIN.Application.Ahorros;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Tests.Application;

public sealed class CapitalizadorInteresTests
{
    [Fact]
    public void Retencion_MedioCentavo_SeRedondeaComoEnTodoElSistema()
    {
        // Bruto 12.50 con retención del 1 %: 0.125 debe quedar en 0.13 (AwayFromZero),
        // no en 0.12 (redondeo bancario de Math.Round por defecto).
        var cuenta = CuentaAhorro.Abrir("AHO-01-000050", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 5m, new DateOnly(2026, 1, 1));
        cuenta.Depositar(250m, "CAJERO1");
        var grupo = GrupoImpuesto.Crear("RETENCION_RENTA");
        grupo.AgregarTramo("Retención 1%", 1m, new DateOnly(2026, 1, 1), null, "2.5.04.05.10", "1.1.01.05.05");
        var tramo = grupo.TramoEn(new DateOnly(2026, 2, 1));

        var calculo = CapitalizadorInteres.Calcular(cuenta, 365, tramo);

        Assert.Equal(12.50m, calculo.Bruto);
        Assert.Equal(0.13m, calculo.Retencion);
    }
}
