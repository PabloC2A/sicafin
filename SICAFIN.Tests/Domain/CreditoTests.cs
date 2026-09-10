using SICAFIN.Domain.Creditos;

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

    [Fact]
    public void TablaFrancesa_CapitalSumaMonto()
    {
        var tabla = CalculadoraCredito.TablaFrancesa(1200m, 18m, 12);

        Assert.Equal(12, tabla.Count);
        Assert.Equal(1200m, tabla.Sum(l => l.Capital));
        Assert.True(tabla.All(l => l.Total == tabla[0].Total || l.Numero == 12));
    }

    [Fact]
    public void Solicitar_FueraDeRango_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            Solicitar(monto: 50m));
    }

    [Fact]
    public void Aprobar_SinGaranteExigido_Lanza()
    {
        var credito = Solicitar();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6)));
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

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            credito.AgregarGarante(ClienteId, "Juan Perez", "1101010104", 1200m));
    }

    [Fact]
    public void Desembolsar_SinAprobar_Lanza()
    {
        var credito = Solicitar();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 7)));
    }
}
