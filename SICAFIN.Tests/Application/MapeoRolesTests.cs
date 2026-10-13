using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Mapeo rol → cuenta: reglas de la entidad, resolución con canal de pago y actividades, y validación al configurar.
/// Sin cuenta para un lado del asiento no hay asiento posible, así que estas pruebas cubren los huecos que lo impedirían.
/// </summary>
public sealed class MapeoRolesTests
{
    private static readonly Guid Ventanilla = Guid.CreateVersion7();

    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    private static ProductoAhorro Producto() =>
        ProductoAhorro.Crear("Ahorro vista", "AHOR", TipoProductoAhorro.PlazoFijo, 6m, 12, terminos: TerminosAhorro.Crear(saldoMinimoApertura: 100m));

    // ---- Entidad -------------------------------------------------------------

    [Fact]
    public void Canal_SoloSeAdmiteEnLaReferenciaDeFondos()
    {
        var ex = Assert.Throws<DomainException>(() =>
            MapeoRolProducto.Crear(Guid.CreateVersion7(), RolContableAhorro.Control, "2.1.01.35.05", Ventanilla));

        Assert.Contains("canal", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Canal_EnReferenciaDeFondosSeGuardaComoCanalDelRol()
    {
        var mapeo = MapeoRolProducto.Crear(Guid.CreateVersion7(), RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla);

        Assert.Equal(Ventanilla, mapeo.MedioPagoId);
        Assert.Equal(RolContableAhorro.ReferenciaFondos, mapeo.Rol);
    }

    [Fact]
    public void Rol_FueraDelEnum_SeRechazaEnLaEntidad()
    {
        Assert.Contains("El rol contable", Assert.Throws<DomainException>(() =>
            MapeoRolProducto.Crear(Guid.CreateVersion7(), (RolContableAhorro)99, "2.1.01.35.05")).Message);
    }

    [Fact]
    public void Actividad_FueraDelEnum_SeRechazaEnLaEntidad()
    {
        Assert.Contains("La actividad financiera", Assert.Throws<DomainException>(() =>
            MapeoActividadFinanciera.Crear((ActividadFinanciera)7, "1.1.01.05.05")).Message);
    }

    [Fact]
    public void CambiarCuenta_NormalizaYConservaElRolYElCanal()
    {
        var productoId = Guid.CreateVersion7();
        var mapeo = MapeoRolProducto.Crear(productoId, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla);

        mapeo.CambiarCuenta("1.1.01.10.05");

        Assert.Equal("1.1.01.10.05", mapeo.CuentaCodigo);
        Assert.Equal(RolContableAhorro.ReferenciaFondos, mapeo.Rol);
        Assert.Equal(Ventanilla, mapeo.MedioPagoId);
        Assert.Equal(productoId, mapeo.ProductoId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1..01")]
    [InlineData("abc")]
    public void CambiarCuenta_CodigoInvalido_Lanza(string codigo)
    {
        var mapeo = MapeoRolProducto.Crear(Guid.CreateVersion7(), RolContableAhorro.Control, "2.1.01.35.05");

        Assert.Contains("no es válida", Assert.Throws<DomainException>(() => mapeo.CambiarCuenta(codigo)).Message);
        Assert.Equal("2.1.01.35.05", mapeo.CuentaCodigo);
    }

    // ---- Resolución ----------------------------------------------------------

    [Fact]
    public async Task Resolucion_ReferenciaDeFondosUsaLaCuentaDelCanal()
    {
        var productoId = Guid.CreateVersion7();
        var mapeos = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(productoId, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Ventanilla),
            MapeoRolProducto.Crear(productoId, RolContableAhorro.ReferenciaFondos, "1.1.01.05.10"));

        var r = await Resolver(mapeos, productoId, RolContableAhorro.ReferenciaFondos, Ventanilla);

        Assert.True(r.EsExitoso);
        Assert.Equal("1.1.01.05.05", r.Valor);
    }

    [Fact]
    public async Task Resolucion_CanalSinMapeoCaeALaCuentaPorDefecto()
    {
        var productoId = Guid.CreateVersion7();
        var mapeos = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(productoId, RolContableAhorro.ReferenciaFondos, "1.1.01.05.10"));

        var r = await Resolver(mapeos, productoId, RolContableAhorro.ReferenciaFondos, Ventanilla);

        Assert.True(r.EsExitoso);
        Assert.Equal("1.1.01.05.10", r.Valor);
    }

    [Fact]
    public async Task Resolucion_RolSinCuentaRechazaLaOperacion()
    {
        var productoId = Guid.CreateVersion7();
        var mapeos = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(productoId, RolContableAhorro.ReferenciaFondos, "1.1.01.05.10"));

        var r = await Resolver(mapeos, productoId, RolContableAhorro.Control, Guid.Empty);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("depósitos de socios", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Resolucion_OtroProductoNoComparteLaCuenta()
    {
        var productoA = Guid.CreateVersion7();
        var productoB = Guid.CreateVersion7();
        var mapeos = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(productoA, RolContableAhorro.Control, "2.1.01.35.05"));

        var r = await Resolver(mapeos, productoB, RolContableAhorro.Control, Guid.Empty);

        Assert.False(r.EsExitoso, "un producto no debe heredar la cuenta de control de otro");
    }

    [Fact]
    public async Task Resolucion_ElCanalNoAplicaAOtrosRoles()
    {
        // Fineract solo consulta el canal de pago para SAVINGS_REFERENCE; el resto usa siempre la cuenta del producto.
        var productoId = Guid.CreateVersion7();
        var mapeos = ContabilidadPruebas.MapeosRol(
            MapeoRolProducto.Crear(productoId, RolContableAhorro.Control, "2.1.01.35.05"));

        var r = await Resolver(mapeos, productoId, RolContableAhorro.Control, Ventanilla);

        Assert.True(r.EsExitoso);
        Assert.Equal("2.1.01.35.05", r.Valor);
        await mapeos.DidNotReceive().ObtenerAsync(productoId, RolContableAhorro.Control, Ventanilla, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Resolucion_ActividadFinancieraUsaLaCuentaGlobal()
    {
        var actividades = ContabilidadPruebas.Actividades(
            MapeoActividadFinanciera.Crear(ActividadFinanciera.PasivoTransferencia, "2.5.90.90.10"));

        var r = await ResolvedorCuentaContable.ResolverAsync(
            ContabilidadPruebas.MapeosRol(), actividades, Guid.CreateVersion7(),
            ActividadFinanciera.PasivoTransferencia, Guid.Empty, CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal("2.5.90.90.10", r.Valor);
    }

    [Fact]
    public async Task Resolucion_ActividadSinCuentaRechazaLaOperacion()
    {
        var r = await ResolvedorCuentaContable.ResolverAsync(
            ContabilidadPruebas.MapeosRol(), ContabilidadPruebas.Actividades(), Guid.CreateVersion7(),
            ActividadFinanciera.PasivoTransferencia, Guid.Empty, CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("PasivoTransferencia", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Resolucion_LadoSinDefinir_EsErrorDeProgramacion()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => ResolvedorCuentaContable.ResolverAsync(
            ContabilidadPruebas.MapeosRol(), ContabilidadPruebas.Actividades(), Guid.CreateVersion7(),
            default, Guid.Empty, CancellationToken.None));
    }

    // ---- Configuración (comando) --------------------------------------------

    [Fact]
    public async Task Configurar_CuentaDeTipoIncorrectoSeRechaza()
    {
        var producto = Producto();
        var h = Handler(producto, mapeos: Substitute.For<IMapeoRolProductoRepositorio>());

        // 4.x es Gastos: la referencia de fondos es un activo.
        var r = await h.Handle(new CrearMapeoRolProducto(
            producto.Id, RolContableAhorro.ReferenciaFondos, "4.1.01", null, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Configurar_TransferenciasEnSuspensoExigePasivo()
    {
        // Fineract: TRANSFERS_SUSPENSE se guarda con saveSavingsToLiabilityAccountMapping (solo pasivo).
        var producto = Producto();
        var h = Handler(producto, mapeos: Substitute.For<IMapeoRolProductoRepositorio>());

        var comoActivo = await h.Handle(new CrearMapeoRolProducto(
            producto.Id, RolContableAhorro.TransferenciasEnSuspenso, "1.1.01.05.05", null, "T"), CancellationToken.None);
        var comoPasivo = await h.Handle(new CrearMapeoRolProducto(
            producto.Id, RolContableAhorro.TransferenciasEnSuspenso, "2.5.90.90.10", null, "T"), CancellationToken.None);

        Assert.False(comoActivo.EsExitoso, "una cuenta de activo no puede ser la de transferencias en suspenso");
        Assert.True(comoPasivo.EsExitoso, string.Join("; ", comoPasivo.Errores.Select(e => e.Mensaje)));
    }

    [Fact]
    public async Task Configurar_CanalEnRolQueNoLoAdmiteSeRechaza()
    {
        var producto = Producto();
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Caja ventanilla", esEfectivo: true));
        var h = Handler(producto, medios: medios, mapeos: Substitute.For<IMapeoRolProductoRepositorio>());

        var r = await h.Handle(new CrearMapeoRolProducto(
            producto.Id, RolContableAhorro.Control, "2.1.01.35.05", Ventanilla, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("INVALID", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Configurar_MapeoDuplicadoEsConflicto()
    {
        var producto = Producto();
        var mapeos = Substitute.For<IMapeoRolProductoRepositorio>();
        mapeos.ObtenerAsync(producto.Id, RolContableAhorro.Control, MapeoRolProducto.CanalPorDefecto, Arg.Any<CancellationToken>())
            .Returns(MapeoRolProducto.Crear(producto.Id, RolContableAhorro.Control, "2.1.01.35.05"));
        var h = Handler(producto, mapeos: mapeos);

        var r = await h.Handle(new CrearMapeoRolProducto(
            producto.Id, RolContableAhorro.Control, "2.1.01.35.05", null, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("CONFLICT", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Configurar_ProductoInexistenteEsNoEncontrado()
    {
        var productos = Substitute.For<IProductoAhorroRepositorio>();
        productos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((ProductoAhorro?)null);
        var h = new CrearMapeoRolProductoHandler(
            Substitute.For<IMapeoRolProductoRepositorio>(),
            ContabilidadPruebas.Plan(),
            productos,
            Substitute.For<IMedioPagoRepositorio>(),
            Uow());

        var r = await h.Handle(new CrearMapeoRolProducto(
            Guid.CreateVersion7(), RolContableAhorro.Control, "2.1.01.35.05", null, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Configurar_ActividadConTipoIncorrectoSeRechaza()
    {
        var h = new CrearMapeoActividadFinancieraHandler(
            Substitute.For<IMapeoActividadFinancieraRepositorio>(),
            ContabilidadPruebas.Plan(),
            Uow());

        // La caja de ventanilla es un activo; 2.x es pasivo.
        var r = await h.Handle(new CrearMapeoActividadFinanciera(
            ActividadFinanciera.EfectivoVentanilla, "2.1.01.35.05", "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Configurar_ActividadDuplicadaEsConflicto()
    {
        var mapeos = Substitute.For<IMapeoActividadFinancieraRepositorio>();
        mapeos.ObtenerAsync(ActividadFinanciera.EfectivoVentanilla, Arg.Any<CancellationToken>())
            .Returns(MapeoActividadFinanciera.Crear(ActividadFinanciera.EfectivoVentanilla, "1.1.01.05.05"));
        var h = new CrearMapeoActividadFinancieraHandler(mapeos, ContabilidadPruebas.Plan(), Uow());

        var r = await h.Handle(new CrearMapeoActividadFinanciera(
            ActividadFinanciera.EfectivoVentanilla, "1.1.01.05.10", "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("CONFLICT", r.Errores[0].Codigo);
    }

    // ---- Helpers -------------------------------------------------------------

    private static Task<Resultado<string>> Resolver(
        IMapeoRolProductoRepositorio mapeos, Guid productoId, RolContableAhorro rol, Guid medioPagoId) =>
        ResolvedorCuentaContable.ResolverAsync(
            mapeos, ContabilidadPruebas.Actividades(), productoId, rol, medioPagoId, CancellationToken.None);

    private static CrearMapeoRolProductoHandler Handler(
        ProductoAhorro producto,
        IMapeoRolProductoRepositorio mapeos,
        IMedioPagoRepositorio? medios = null)
    {
        var productos = Substitute.For<IProductoAhorroRepositorio>();
        productos.ObtenerPorIdAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(producto);

        return new CrearMapeoRolProductoHandler(
            mapeos,
            ContabilidadPruebas.Plan(),
            productos,
            medios ?? Substitute.For<IMedioPagoRepositorio>(),
            Uow());
    }
}
