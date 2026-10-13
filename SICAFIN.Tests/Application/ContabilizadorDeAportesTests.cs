using NSubstitute;
using SICAFIN.Application.Aportes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Asientos de los certificados y los excedentes: la compra y la devolución salen de los roles del producto de aporte y el
/// excedente de las actividades financieras de la organización. Sin cuenta no hay asiento.
/// </summary>
public sealed class ContabilizadorDeAportesTests
{
    private static readonly Guid Producto = Guid.CreateVersion7();
    private static readonly Guid Transferencia = Guid.CreateVersion7();
    private static readonly DateOnly Hoy = new(2026, 2, 6);

    private const string Fondos = "1.1.01.05.05";
    private const string FondosBanco = "1.1.01.10.05";
    private const string Capital = "3.1.03.05.05";
    private const string PorDistribuir = "3.6.01.05";
    private const string PorPagar = "2.5.90.90.30";

    private static MapeoRolAporte[] Completos() =>
    [
        MapeoRolAporte.Crear(Producto, RolContableAporte.ReferenciaFondos, Fondos),
        MapeoRolAporte.Crear(Producto, RolContableAporte.CapitalSocial, Capital),
    ];

    private static MapeoActividadFinanciera[] ActividadesCompletas() =>
    [
        MapeoActividadFinanciera.Crear(ActividadFinanciera.ExcedentesPorDistribuir, PorDistribuir),
        MapeoActividadFinanciera.Crear(ActividadFinanciera.DividendosPorPagar, PorPagar),
    ];

    private sealed record Armado(ContabilizadorDeAportes.Contexto Contexto, IAsientoRepositorio Asientos);

    private static Armado Armar(MapeoRolAporte[] roles, MapeoActividadFinanciera[]? actividades = null)
    {
        var asientos = ContabilidadPruebas.Asientos();
        var repoRoles = Substitute.For<IMapeoRolAporteRepositorio>();
        repoRoles.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<RolContableAporte>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => roles.FirstOrDefault(m =>
                m.ProductoAporteId == (Guid)call[0]! && m.Rol == (RolContableAporte)call[1]! &&
                m.MedioPagoId == (Guid)call[2]!));
        return new Armado(
            new ContabilizadorDeAportes.Contexto(
                asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), repoRoles,
                ContabilidadPruebas.Actividades(actividades ?? ActividadesCompletas()), null),
            asientos);
    }

    private static AsientoContable Guardado(Armado a)
    {
        var asientos = a.Asientos.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IAsientoRepositorio.AgregarAsync))
            .Select(c => (AsientoContable)c.GetArguments()[0]!)
            .ToList();
        return Assert.Single(asientos);
    }

    private static Task<Resultado<int?>> Compra(Armado a, Guid canal, decimal monto = 100m) =>
        ContabilizadorDeAportes.AsentarCompraAsync(
            a.Contexto, null, Producto, canal, monto, "Compra", "CAJERO", Guid.CreateVersion7(), Hoy, CancellationToken.None);

    [Fact]
    public async Task Compra_DebitaLosFondosYAcreditaElCapitalSocial()
    {
        var a = Armar(Completos());

        var r = await Compra(a, MapeoRolAporte.CanalPorDefecto);

        Assert.True(r.EsExitoso);
        var asiento = Guardado(a);
        Assert.Equal(ContabilizadorDeAportes.OrigenCompra, asiento.Origen);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Fondos && p.Debe == 100m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Capital && p.Haber == 100m);
    }

    [Fact]
    public async Task Compra_ConCanalConCuentaPropia_UsaLosFondosDelCanal()
    {
        var a = Armar([.. Completos(), MapeoRolAporte.Crear(
            Producto, RolContableAporte.ReferenciaFondos, FondosBanco, Transferencia)]);

        await Compra(a, Transferencia);

        var asiento = Guardado(a);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == FondosBanco && p.Debe == 100m);
        Assert.DoesNotContain(asiento.Partidas, p => p.CuentaCodigo == Fondos);
    }

    [Fact]
    public async Task Devolucion_DebitaElCapitalYAcreditaLosFondos()
    {
        var a = Armar(Completos());

        var r = await ContabilizadorDeAportes.AsentarDevolucionAsync(
            a.Contexto, null, Producto, MapeoRolAporte.CanalPorDefecto, 40m, "Devolución", "CAJERO",
            Guid.CreateVersion7(), Hoy, CancellationToken.None);

        Assert.True(r.EsExitoso);
        var asiento = Guardado(a);
        Assert.Equal(ContabilizadorDeAportes.OrigenDevolucion, asiento.Origen);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Capital && p.Debe == 40m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Fondos && p.Haber == 40m);
    }

    [Theory]
    [InlineData(RolContableAporte.CapitalSocial, "capital social")]
    [InlineData(RolContableAporte.ReferenciaFondos, "fondos de aportes")]
    public async Task Compra_SinUnRol_RechazaNombrandoloYNoDejaAsiento(RolContableAporte faltante, string texto)
    {
        var a = Armar(Completos().Where(m => m.Rol != faltante).ToArray());

        var r = await Compra(a, MapeoRolAporte.CanalPorDefecto);

        Assert.False(r.EsExitoso);
        Assert.Contains(texto, r.Errores[0].Mensaje);
        await a.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Declaracion_DebitaPatrimonioYAcreditaExcedentesPorPagar()
    {
        var a = Armar([]);

        var r = await ContabilizadorDeAportes.AsentarDeclaracionAsync(
            a.Contexto.Asientos, a.Contexto.Plan, a.Contexto.Periodos, a.Contexto.Actividades, null,
            null, 500m, "Excedentes 2025", "CONTADOR", Guid.CreateVersion7(), Hoy, CancellationToken.None);

        Assert.True(r.EsExitoso);
        var asiento = Guardado(a);
        Assert.Equal(ContabilizadorDeAportes.OrigenExcedenteDeclarado, asiento.Origen);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == PorDistribuir && p.Debe == 500m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == PorPagar && p.Haber == 500m);
    }

    [Theory]
    [InlineData(ActividadFinanciera.ExcedentesPorDistribuir)]
    [InlineData(ActividadFinanciera.DividendosPorPagar)]
    public async Task Declaracion_SinLaActividad_RechazaNombrandolaYNoDejaAsiento(ActividadFinanciera faltante)
    {
        var a = Armar([], ActividadesCompletas().Where(m => m.Actividad != faltante).ToArray());

        var r = await ContabilizadorDeAportes.AsentarDeclaracionAsync(
            a.Contexto.Asientos, a.Contexto.Plan, a.Contexto.Periodos, a.Contexto.Actividades, null,
            null, 500m, "Excedentes", "CONTADOR", Guid.CreateVersion7(), Hoy, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains(faltante.ToString(), r.Errores[0].Mensaje);
        await a.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PagoDeExcedente_DebitaElPasivoYAcreditaLosFondosDelProducto()
    {
        var a = Armar(Completos());

        var r = await ContabilizadorDeAportes.AsentarPagoExcedenteAsync(
            a.Contexto, null, Producto, MapeoRolAporte.CanalPorDefecto, 25m, "Pago", "CAJERO",
            Guid.CreateVersion7(), Hoy, CancellationToken.None);

        Assert.True(r.EsExitoso);
        var asiento = Guardado(a);
        Assert.Equal(ContabilizadorDeAportes.OrigenExcedentePagado, asiento.Origen);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == PorPagar && p.Debe == 25m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == Fondos && p.Haber == 25m);
    }

    [Fact]
    public async Task PagoDeExcedente_ProductoSinFondos_Rechaza()
    {
        var a = Armar([]);

        var r = await ContabilizadorDeAportes.AsentarPagoExcedenteAsync(
            a.Contexto, null, Producto, MapeoRolAporte.CanalPorDefecto, 25m, "Pago", "CAJERO",
            Guid.CreateVersion7(), Hoy, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("El producto de aporte no tiene cuenta contable", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Compra_EnUnDiaCerradoParaLaAgencia_RechazaSinAsiento()
    {
        var a = Armar(Completos());
        var sucursal = Guid.CreateVersion7();
        var cierres = Substitute.For<ICierreContableRepositorio>();
        cierres.UltimoCierreAsync(sucursal, Arg.Any<CancellationToken>())
            .Returns(CierreContable.Crear(sucursal, Hoy, "CONTADOR"));
        var contexto = a.Contexto with { Cierres = cierres };

        var r = await ContabilizadorDeAportes.AsentarCompraAsync(
            contexto, sucursal, Producto, MapeoRolAporte.CanalPorDefecto, 100m, "Compra", "CAJERO",
            Guid.CreateVersion7(), Hoy, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("bloqueada por el cierre contable", r.Errores[0].Mensaje);
        await a.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MontoCero_NoAsientaNada()
    {
        var a = Armar([]);

        var r = await Compra(a, MapeoRolAporte.CanalPorDefecto, monto: 0m);

        Assert.True(r.EsExitoso);
        Assert.Null(r.Valor);
        await a.Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }
}
