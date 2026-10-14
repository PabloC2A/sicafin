using SICAFIN.Domain.Seguridad;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Cargos al cliente: aplicar, pagar, exonerar, anular.
/// </summary>
public sealed class CargoClienteTests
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

    private static CargoCliente NuevoCargo(decimal monto = 50m) =>
        CargoCliente.Aplicar(Guid.CreateVersion7(), Guid.CreateVersion7(), "Afiliación", monto, false);

    [Fact]
    public void Cargo_Aplicar_Validaciones_Lanza()
    {
        Assert.Contains("El cliente es obligatorio", Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.Empty,
            Guid.CreateVersion7(), "X", 10m, false)).Message);
        Assert.Contains("El cargo del catálogo es obligatorio", Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.Empty, "X", 10m, false)).Message);
        Assert.Contains("El nombre del cargo es obligatorio", Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.CreateVersion7(), "  ", 10m, false)).Message);
        Assert.Contains("El monto debe ser mayor a cero", Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.CreateVersion7(), "X", 0m, false)).Message);
        Assert.Contains("El monto admite máximo", Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.CreateVersion7(), "X", 10.001m, false)).Message);
    }

    [Fact]
    public void Cargo_Abonos_Expuestos()
    {
        var c = NuevoCargo();
        c.Pagar(20m, Guid.CreateVersion7(), "CAJERO1");
        Assert.Single(c.Abonos);
        Assert.Equal(30m, c.SaldoPendiente);
    }

    [Fact]
    public void Cargo_PagarEnPagado_Lanza()
    {
        var c = NuevoCargo(10m);
        c.Pagar(10m, Guid.CreateVersion7(), "CAJERO1");
        Assert.Equal(EstadoCargoCliente.Pagado, c.Estado);
        Assert.Contains("El cargo está Pagado; no admite pagos", Assert.Throws<DomainException>(() => c.Pagar(1m, Guid.CreateVersion7(), "CAJERO1")).Message);
        Assert.Contains("El cargo está Pagado; no admite exoneración", Assert.Throws<DomainException>(() => c.Exonerar(1m, "M", Guid.CreateVersion7(), "CAJERO1")).Message);
    }

    [Fact]
    public void Cargo_Exonerar_MontoCero_Lanza()
    {
        var c = NuevoCargo();
        Assert.Contains("La exoneración debe estar entre", Assert.Throws<DomainException>(() => c.Exonerar(0m, "M", Guid.CreateVersion7(), "CAJERO1")).Message);
    }

    [Fact]
    public void Cargo_Anular_Errores_Lanza()
    {
        var pagado = NuevoCargo(10m);
        pagado.Pagar(10m, Guid.CreateVersion7(), "CAJERO1");
        Assert.Contains("El cargo está Pagado; no se puede anular", Assert.Throws<DomainException>(() => pagado.Anular("M")).Message);
        var abonado = NuevoCargo();
        abonado.Pagar(10m, Guid.CreateVersion7(), "CAJERO1");
        Assert.Contains("El cargo tiene abonos; no se puede anular", Assert.Throws<DomainException>(() => abonado.Anular("M")).Message);
        Assert.Contains("La anulación exige motivo", Assert.Throws<DomainException>(() => NuevoCargo().Anular("  ")).Message);
    }
}
