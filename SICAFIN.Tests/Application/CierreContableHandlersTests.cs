using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Cierre contable por agencia frente a GLClosure de Fineract: no admite fecha futura (createGLClosure) y solo el último
/// cierre de la agencia se puede deshacer (deleteGLClosure). Un cierre mal puesto sin forma de deshacerlo bloquearía
/// toda la contabilidad de la agencia.
/// </summary>
public sealed class CierreContableHandlersTests
{
    private static readonly DateOnly Hoy = new(2026, 10, 9);

    private sealed class Mundo
    {
        public Sucursal Sucursal { get; } = Sucursal.Crear("Matriz", "01");
        public ICierreContableRepositorio Cierres { get; } = Substitute.For<ICierreContableRepositorio>();
        public IAuditoriaRepositorio Auditoria { get; } = Substitute.For<IAuditoriaRepositorio>();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
        public ISucursalRepositorio Sucursales { get; } = Substitute.For<ISucursalRepositorio>();
        public IFechaOperativa Fecha { get; } = Substitute.For<IFechaOperativa>();

        public Mundo(CierreContable? ultimo = null)
        {
            Sucursales.ObtenerPorIdAsync(Sucursal.Id, Arg.Any<CancellationToken>()).Returns(Sucursal);
            Fecha.Hoy.Returns(Hoy);
            Cierres.UltimoCierreAsync(Sucursal.Id, Arg.Any<CancellationToken>()).Returns(ultimo);
        }

        public RegistrarCierreContableHandler Registrar() => new(Cierres, Sucursales, Auditoria, Fecha, Uow);

        public EliminarCierreContableHandler Eliminar() => new(Cierres, Sucursales, Auditoria, Fecha, Uow);

        public CierreContable Cierre(DateOnly fecha) => CierreContable.Crear(Sucursal.Id, fecha, "T");
    }

    // ---- Registrar -----------------------------------------------------------

    [Fact]
    public async Task Registrar_FechaFutura_SeRechazaSinGuardarNada()
    {
        var mundo = new Mundo();

        var r = await mundo.Registrar().Handle(
            new RegistrarCierreContable(mundo.Sucursal.Id, Hoy.AddDays(1), "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("futura", r.Errores[0].Mensaje);
        await mundo.Cierres.DidNotReceive().AgregarAsync(Arg.Any<CierreContable>(), Arg.Any<CancellationToken>());
        await mundo.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Registrar_FechaDeHoy_SeAcepta()
    {
        var mundo = new Mundo();

        var r = await mundo.Registrar().Handle(
            new RegistrarCierreContable(mundo.Sucursal.Id, Hoy, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
        await mundo.Cierres.Received(1).AgregarAsync(
            Arg.Is<CierreContable>(c => c.FechaCierre == Hoy && c.SucursalId == mundo.Sucursal.Id), Arg.Any<CancellationToken>());
        await mundo.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(-1)] // anterior al último cierre
    [InlineData(0)]  // misma fecha: Fineract lo rechaza como duplicado
    public async Task Registrar_NoRetrocedeNiRepiteElUltimoCierre(int diasRespectoAlUltimo)
    {
        var mundo = new Mundo();
        mundo.Cierres.UltimoCierreAsync(mundo.Sucursal.Id, Arg.Any<CancellationToken>())
            .Returns(mundo.Cierre(Hoy.AddDays(-3)));

        var r = await mundo.Registrar().Handle(
            new RegistrarCierreContable(mundo.Sucursal.Id, Hoy.AddDays(-3 + diasRespectoAlUltimo), "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("posterior", r.Errores[0].Mensaje);
        await mundo.Cierres.DidNotReceive().AgregarAsync(Arg.Any<CierreContable>(), Arg.Any<CancellationToken>());
    }

    // ---- Eliminar ------------------------------------------------------------

    [Fact]
    public async Task Eliminar_ElUltimoCierre_SeQuitaYQuedaAuditado()
    {
        var mundo = new Mundo();
        var ultimo = mundo.Cierre(Hoy.AddDays(-1));
        mundo.Cierres.UltimoCierreAsync(mundo.Sucursal.Id, Arg.Any<CancellationToken>()).Returns(ultimo);
        mundo.Cierres.ObtenerPorIdAsync(ultimo.Id, Arg.Any<CancellationToken>()).Returns(ultimo);

        var r = await mundo.Eliminar().Handle(new EliminarCierreContable(ultimo.Id, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
        mundo.Cierres.Received(1).Eliminar(ultimo);
        await mundo.Auditoria.Received(1).AgregarAsync(
            Arg.Is<AuditoriaComando>(a => a.Accion == "CierreContable.Eliminar" && a.EntidadId == ultimo.Id.ToString() && a.AgenciaCodigo == "01"),
            Arg.Any<CancellationToken>());
        await mundo.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Eliminar_UnCierreQueNoEsElUltimo_SeRechaza()
    {
        var mundo = new Mundo();
        var antiguo = mundo.Cierre(Hoy.AddDays(-5));
        var ultimo = mundo.Cierre(Hoy.AddDays(-1));
        mundo.Cierres.UltimoCierreAsync(mundo.Sucursal.Id, Arg.Any<CancellationToken>()).Returns(ultimo);
        mundo.Cierres.ObtenerPorIdAsync(antiguo.Id, Arg.Any<CancellationToken>()).Returns(antiguo);

        var r = await mundo.Eliminar().Handle(new EliminarCierreContable(antiguo.Id, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        mundo.Cierres.DidNotReceive().Eliminar(Arg.Any<CierreContable>());
        await mundo.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Eliminar_CierreInexistente_EsNoEncontrado()
    {
        var mundo = new Mundo();
        mundo.Cierres.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((CierreContable?)null);

        var r = await mundo.Eliminar().Handle(new EliminarCierreContable(Guid.CreateVersion7(), "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }
}
