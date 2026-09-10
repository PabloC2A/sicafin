using SICAFIN.Domain.Clientes;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Cargos al cliente (m_client_charge): aplicar, pagar, exonerar, anular.
/// </summary>
public sealed class CargosClienteTests
{
    private static readonly Guid ClienteId = Guid.CreateVersion7();
    private static readonly Guid CargoId = Guid.CreateVersion7();
    private static readonly Guid MedioId = Guid.CreateVersion7();

    private static CargoCliente Aplicar(decimal monto = 5m) =>
        CargoCliente.Aplicar(ClienteId, CargoId, "Inscripción", monto, esMulta: false);

    [Fact]
    public void Aplicar_EmiteEventoYSaldo()
    {
        var cargo = Aplicar();

        Assert.True(cargo.EstaPendiente);
        Assert.Equal(5m, cargo.SaldoPendiente);
        Assert.IsType<SICAFIN.Domain.Clientes.Eventos.CargoAplicado>(Assert.Single(cargo.Eventos));
    }

    [Fact]
    public void Pagar_ParcialMantienePendiente()
    {
        var cargo = Aplicar();
        cargo.LimpiarEventos();

        cargo.Pagar(2m, MedioId, "CAJERO1");

        Assert.Equal(3m, cargo.SaldoPendiente);
        Assert.True(cargo.EstaPendiente);
        Assert.Empty(cargo.Eventos);
    }

    [Fact]
    public void Pagar_TotalMarcaPagado()
    {
        var cargo = Aplicar();
        cargo.LimpiarEventos();

        cargo.Pagar(5m, MedioId, "CAJERO1");

        Assert.Equal(EstadoCargoCliente.Pagado, cargo.Estado);
        Assert.IsType<SICAFIN.Domain.Clientes.Eventos.CargoPagado>(Assert.Single(cargo.Eventos));
    }

    [Fact]
    public void Pagar_Sobrepago_Lanza()
    {
        var cargo = Aplicar();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cargo.Pagar(6m, MedioId, "CAJERO1"));
    }

    [Fact]
    public void Exonerar_SinMotivo_Lanza()
    {
        var cargo = Aplicar();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cargo.Exonerar(5m, "  ", MedioId, "GERENTE1"));
    }

    [Fact]
    public void Exonerar_TotalMarcaExonerado()
    {
        var cargo = Aplicar();
        cargo.LimpiarEventos();

        cargo.Exonerar(5m, "Apoyo social", MedioId, "GERENTE1");

        Assert.Equal(EstadoCargoCliente.Exonerado, cargo.Estado);
        Assert.IsType<SICAFIN.Domain.Clientes.Eventos.CargoExonerado>(Assert.Single(cargo.Eventos));
    }

    [Fact]
    public void Anular_ConAbonos_Lanza()
    {
        var cargo = Aplicar();
        cargo.Pagar(1m, MedioId, "CAJERO1");

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cargo.Anular("Error"));
    }
}
