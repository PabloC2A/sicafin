using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Handlers;
using SICAFIN.Application.Catalogos.Validadores;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Handlers;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Configuración de la retención de impuesto: producto (alta y actualización), cuenta (encender o apagar) y cambio de
/// tarifa del impuesto. Reglas de Fineract: si retiene el grupo es obligatorio y debe tener al menos un componente; si no
/// retiene se borra el grupo; una cuenta sin grupo no puede retener; la tarifa solo se cambia hacia adelante.
/// </summary>
public sealed class RetencionHandlersTests
{
    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    private static GrupoImpuesto GrupoUsable(string nombre = "RETENCION_10", decimal porcentaje = 10m)
    {
        var grupo = GrupoImpuesto.Crear(nombre);
        grupo.AgregarTramo($"{nombre} {porcentaje}%", porcentaje, new DateOnly(2024, 1, 1), null, "4.1.01.15.05", "2.5.05.10");
        return grupo;
    }

    private static IGrupoImpuestoRepositorio Grupos(params GrupoImpuesto[] existentes)
    {
        var grupos = Substitute.For<IGrupoImpuestoRepositorio>();
        grupos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => existentes.FirstOrDefault(g => g.Id == (Guid)call[0]!));
        grupos.ObtenerPorNombreAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => existentes.FirstOrDefault(g => g.Nombre == (string)call[0]!));
        return grupos;
    }

    // ---- Alta de producto --------------------------------------------------------------

    private static (CrearProductoAhorroHandler Handler, IProductoAhorroRepositorio Productos, IUnitOfWork Uow, Func<ProductoAhorro?> Creado)
        HandlerAlta(IGrupoImpuestoRepositorio grupos)
    {
        ProductoAhorro? creado = null;
        var productos = Substitute.For<IProductoAhorroRepositorio>();
        productos.ObtenerPorNombreAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((ProductoAhorro?)null);
        productos.AgregarAsync(Arg.Do<ProductoAhorro>(p => creado = p), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        var uow = Uow();
        return (new CrearProductoAhorroHandler(productos, grupos, uow), productos, uow, () => creado);
    }

    private static CrearProductoAhorro Alta(bool retiene = true, Guid? grupo = null) =>
        new("Vista retención", "Vista", 2m, "T", RetieneImpuesto: retiene, GrupoImpuestoId: grupo, NombreCorto: "VRET");

    [Fact]
    public async Task Alta_SinIndicarLaRetencion_RetieneConElGrupoDeRenta()
    {
        // Antes de configurarlo por producto toda cuenta retenía: un producto creado sin indicarlo sigue reteniendo.
        // Se prueba el comportamiento (producto creado con retención y grupo), no el valor por defecto del record.
        var renta = GrupoUsable(GrupoImpuesto.NombreRetencionRenta, 2m);
        var (handler, _, _, creado) = HandlerAlta(Grupos(renta));

        var r = await handler.Handle(new CrearProductoAhorro("Vista", "Vista", 2m, "T", NombreCorto: "T001"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.True(creado()!.RetieneImpuesto);
        Assert.Equal(renta.Id, creado()!.GrupoImpuestoId);
    }

    [Fact]
    public async Task Alta_ConGrupoExplicito_GuardaLaRetencion()
    {
        var grupo = GrupoUsable();
        var (handler, _, uow, creado) = HandlerAlta(Grupos(grupo));

        var r = await handler.Handle(Alta(grupo: grupo.Id), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.True(creado()!.RetieneImpuesto);
        Assert.Equal(grupo.Id, creado()!.GrupoImpuestoId);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Alta_SinGrupo_ProponeElGrupoDeRetencionDeRenta()
    {
        var renta = GrupoUsable(GrupoImpuesto.NombreRetencionRenta, 2m);
        var (handler, _, _, creado) = HandlerAlta(Grupos(renta));

        var r = await handler.Handle(Alta(), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.Equal(renta.Id, creado()!.GrupoImpuestoId);
    }

    [Fact]
    public async Task Alta_RetieneSinGrupoYSinGrupoPorDefecto_RechazaSinGuardar()
    {
        var (handler, productos, uow, _) = HandlerAlta(Grupos());

        var r = await handler.Handle(Alta(), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains(GrupoImpuesto.NombreRetencionRenta, r.Errores[0].Mensaje);
        await productos.DidNotReceive().AgregarAsync(Arg.Any<ProductoAhorro>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Alta_GrupoInexistente_EsNoEncontrado()
    {
        var (handler, _, _, _) = HandlerAlta(Grupos());

        var r = await handler.Handle(Alta(grupo: Guid.CreateVersion7()), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Alta_GrupoInactivo_Rechaza()
    {
        var grupo = GrupoUsable();
        grupo.Desactivar();
        var (handler, _, _, creado) = HandlerAlta(Grupos(grupo));

        var r = await handler.Handle(Alta(grupo: grupo.Id), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("inactivo", r.Errores[0].Mensaje);
        Assert.Null(creado());
    }

    [Fact]
    public async Task Alta_GrupoSinTramos_Rechaza()
    {
        // Fineract: un grupo necesita al menos un componente (validation.msg.at.least.one.tax.component.required).
        var vacio = GrupoImpuesto.Crear("VACIO");
        var (handler, _, _, creado) = HandlerAlta(Grupos(vacio));

        var r = await handler.Handle(Alta(grupo: vacio.Id), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("ningún tramo", r.Errores[0].Mensaje);
        Assert.Null(creado());
    }

    [Fact]
    public async Task Alta_SinRetencion_NoGuardaGrupoAunqueSeIndiqueNiLoConsulta()
    {
        var grupos = Grupos(GrupoUsable());
        var (handler, _, _, creado) = HandlerAlta(grupos);

        var r = await handler.Handle(Alta(retiene: false, grupo: Guid.CreateVersion7()), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.False(creado()!.RetieneImpuesto);
        Assert.Null(creado()!.GrupoImpuestoId);
        await grupos.DidNotReceive().ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    // ---- Actualización de producto -------------------------------------------------------

    private static ProductoAhorro ProductoQueRetiene(Guid grupo) =>
        ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m, retieneImpuesto: true, grupoImpuestoId: grupo);

    private static ActualizarRetencionProductoAhorroHandler HandlerActualizar(
        ProductoAhorro? producto, IGrupoImpuestoRepositorio grupos, IUnitOfWork uow)
    {
        var productos = Substitute.For<IProductoAhorroRepositorio>();
        productos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(producto);
        return new ActualizarRetencionProductoAhorroHandler(productos, grupos, uow);
    }

    [Fact]
    public async Task ActualizarProducto_CambiaDeGrupo()
    {
        var viejo = GrupoUsable("RETENCION_2", 2m);
        var nuevo = GrupoUsable("RETENCION_10", 10m);
        var producto = ProductoQueRetiene(viejo.Id);
        var uow = Uow();

        var r = await HandlerActualizar(producto, Grupos(viejo, nuevo), uow).Handle(
            new ActualizarRetencionProductoAhorro(producto.Id, true, nuevo.Id, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.Equal(nuevo.Id, producto.GrupoImpuestoId);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActualizarProducto_DejarDeRetener_BorraElGrupo()
    {
        var grupo = GrupoUsable();
        var producto = ProductoQueRetiene(grupo.Id);

        var r = await HandlerActualizar(producto, Grupos(grupo), Uow()).Handle(
            new ActualizarRetencionProductoAhorro(producto.Id, false, grupo.Id, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.False(producto.RetieneImpuesto);
        Assert.Null(producto.GrupoImpuestoId);
    }

    [Fact]
    public async Task ActualizarProducto_ConGrupoInvalido_NoCambiaNada()
    {
        var grupo = GrupoUsable();
        var producto = ProductoQueRetiene(grupo.Id);
        var uow = Uow();

        var r = await HandlerActualizar(producto, Grupos(grupo), uow).Handle(
            new ActualizarRetencionProductoAhorro(producto.Id, true, Guid.CreateVersion7(), "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal(grupo.Id, producto.GrupoImpuestoId);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActualizarProducto_Inexistente_EsNoEncontrado()
    {
        var r = await HandlerActualizar(null, Grupos(), Uow()).Handle(
            new ActualizarRetencionProductoAhorro(Guid.CreateVersion7(), false, null, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    // ---- Retención de una cuenta ---------------------------------------------------------

    private static CuentaAhorro CuentaCon(bool retiene, Guid? grupo) =>
        CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            5m, new DateOnly(2026, 1, 1), retieneImpuesto: retiene, grupoImpuestoId: grupo);

    private static ActualizarRetencionCuentaAhorroHandler HandlerCuenta(
        CuentaAhorro? cuenta, IGrupoImpuestoRepositorio grupos, IUnitOfWork uow)
    {
        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(cuenta);
        return new ActualizarRetencionCuentaAhorroHandler(cuentas, grupos, uow);
    }

    [Fact]
    public async Task Cuenta_SeApagaYSeVuelveAEncender()
    {
        var grupo = GrupoUsable();
        var cuenta = CuentaCon(true, grupo.Id);
        var uow = Uow();
        var handler = HandlerCuenta(cuenta, Grupos(grupo), uow);

        var apagar = await handler.Handle(new ActualizarRetencionCuentaAhorro(cuenta.Id, false, "T"), CancellationToken.None);
        Assert.True(apagar.EsExitoso);
        Assert.False(cuenta.RetieneImpuesto);

        var encender = await handler.Handle(new ActualizarRetencionCuentaAhorro(cuenta.Id, true, "T"), CancellationToken.None);
        Assert.True(encender.EsExitoso);
        Assert.True(cuenta.RetieneImpuesto);
        await uow.Received(2).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cuenta_SinGrupo_NoSePuedeEncender()
    {
        var cuenta = CuentaCon(false, null);
        var uow = Uow();

        var r = await HandlerCuenta(cuenta, Grupos(), uow).Handle(
            new ActualizarRetencionCuentaAhorro(cuenta.Id, true, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.False(cuenta.RetieneImpuesto);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cuenta_ConGrupoInactivo_NoSePuedeEncender()
    {
        var grupo = GrupoUsable();
        var cuenta = CuentaCon(true, grupo.Id);
        cuenta.ConfigurarRetencion(false);
        grupo.Desactivar();

        var r = await HandlerCuenta(cuenta, Grupos(grupo), Uow()).Handle(
            new ActualizarRetencionCuentaAhorro(cuenta.Id, true, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("inactivo", r.Errores[0].Mensaje);
        Assert.False(cuenta.RetieneImpuesto);
    }

    [Fact]
    public async Task Cuenta_ApagarNoConsultaElGrupo()
    {
        // Apagar siempre se puede, aunque el grupo ya no exista: es la salida cuando algo quedó mal configurado.
        var cuenta = CuentaCon(true, Guid.CreateVersion7());
        var grupos = Grupos();

        var r = await HandlerCuenta(cuenta, grupos, Uow()).Handle(
            new ActualizarRetencionCuentaAhorro(cuenta.Id, false, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.False(cuenta.RetieneImpuesto);
        await grupos.DidNotReceive().ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cuenta_Inexistente_EsNoEncontrada()
    {
        var r = await HandlerCuenta(null, Grupos(), Uow()).Handle(
            new ActualizarRetencionCuentaAhorro(Guid.CreateVersion7(), false, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    // La regla (una cuenta cerrada no cambia su retención) la prueba el dominio; aquí solo la orquestación: el manejador
    // la traduce a una regla de negocio y no guarda nada.
    [Fact]
    public async Task Cuenta_Cerrada_SeRechazaComoReglaDeNegocioSinGuardar()
    {
        var grupo = GrupoUsable();
        var cuenta = CuentaCon(true, grupo.Id);
        cuenta.Cerrar(cuenta.FechaApertura, "T");
        var uow = Uow();

        var r = await HandlerCuenta(cuenta, Grupos(grupo), uow).Handle(
            new ActualizarRetencionCuentaAhorro(cuenta.Id, false, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // ---- Cambio de tarifa --------------------------------------------------------------------

    private static readonly DateOnly Hoy = new(2026, 10, 9);

    private static CambiarTarifaImpuestoHandler HandlerTarifa(
        IGrupoImpuestoRepositorio grupos, ICuentaContableRepositorio cuentas, IUnitOfWork uow)
    {
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(Hoy);
        return new CambiarTarifaImpuestoHandler(grupos, cuentas, fecha, uow);
    }

    [Fact]
    public async Task CambiarTarifa_CierraLaVigenteYAbreLaNueva()
    {
        var grupo = GrupoUsable("RETENCION", 2m);
        var uow = Uow();
        var inicio = new DateOnly(2026, 11, 1);

        var r = await HandlerTarifa(Grupos(grupo), ContabilidadPruebas.Plan(), uow).Handle(
            new CambiarTarifaImpuesto(grupo.Id, "RETENCION 3%", 3m, inicio, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.Equal(2m, grupo.TasaEn(inicio.AddDays(-1)));
        Assert.Equal(3m, grupo.TasaEn(inicio));
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CambiarTarifa_DesdeHoyOAntes_SeRechazaYElGrupoNoCambia()
    {
        var grupo = GrupoUsable("RETENCION", 2m);
        var uow = Uow();

        var r = await HandlerTarifa(Grupos(grupo), ContabilidadPruebas.Plan(), uow).Handle(
            new CambiarTarifaImpuesto(grupo.Id, "RETENCION 3%", 3m, Hoy, "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Single(grupo.Tramos);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CambiarTarifa_GrupoInexistente_EsNoEncontrado()
    {
        var r = await HandlerTarifa(Grupos(), ContabilidadPruebas.Plan(), Uow()).Handle(
            new CambiarTarifaImpuesto(Guid.CreateVersion7(), "X", 3m, new DateOnly(2026, 11, 1), "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task CambiarTarifa_CuentaQueNoExiste_SeRechaza()
    {
        var grupo = GrupoUsable("RETENCION", 2m);
        var plan = Substitute.For<ICuentaContableRepositorio>();
        plan.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((CuentaContable?)null);

        var r = await HandlerTarifa(Grupos(grupo), plan, Uow()).Handle(
            new CambiarTarifaImpuesto(grupo.Id, "RETENCION 3%", 3m, new DateOnly(2026, 11, 1), "T",
                CuentaHaberCodigo: "2.9.99.99.99"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("2.9.99.99.99", r.Errores[0].Mensaje);
        Assert.Single(grupo.Tramos);
    }

    [Theory]
    [InlineData(false, true)]   // agrupadora: no se postea sobre ella
    [InlineData(true, false)]   // de detalle pero inactiva
    public async Task CambiarTarifa_CuentaAgrupadoraOInactiva_SeRechazaSinTocarElGrupo(bool posteable, bool activa)
    {
        var grupo = GrupoUsable("RETENCION", 2m);
        var cuenta = CuentaContable.Crear("2.9.99.99.99", "Cuenta", posteable);
        if (!activa)
            cuenta.Desactivar();
        var plan = Substitute.For<ICuentaContableRepositorio>();
        plan.ObtenerPorCodigoAsync("2.9.99.99.99", Arg.Any<CancellationToken>()).Returns(cuenta);
        var uow = Uow();

        var r = await HandlerTarifa(Grupos(grupo), plan, uow).Handle(
            new CambiarTarifaImpuesto(grupo.Id, "RETENCION 3%", 3m, new DateOnly(2026, 11, 1), "T",
                CuentaDebeCodigo: "2.9.99.99.99"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Single(grupo.Tramos);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CambiarTarifa_CuentaDeDetalleActiva_SeAceptaYQuedaEnElTramoNuevo()
    {
        var grupo = GrupoUsable("RETENCION", 2m);
        var inicio = new DateOnly(2026, 11, 1);

        var r = await HandlerTarifa(Grupos(grupo), ContabilidadPruebas.Plan(), Uow()).Handle(
            new CambiarTarifaImpuesto(grupo.Id, "RETENCION 3%", 3m, inicio, "T",
                CuentaHaberCodigo: "2.5.05.20"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.Equal("2.5.05.20", grupo.TramoEn(inicio)!.CuentaHaberCodigo);
    }

    [Fact]
    public void CambiarTarifa_ElValidadorExigeNombreYPorcentajeEnRango()
    {
        var validador = new CambiarTarifaImpuestoValidator();
        var inicio = new DateOnly(2026, 11, 1);

        Assert.True(validador.Validate(new CambiarTarifaImpuesto(Guid.CreateVersion7(), "T 3%", 3m, inicio, "T")).IsValid);
        Assert.False(validador.Validate(new CambiarTarifaImpuesto(Guid.CreateVersion7(), "", 3m, inicio, "T")).IsValid);
        Assert.False(validador.Validate(new CambiarTarifaImpuesto(Guid.CreateVersion7(), "T", 101m, inicio, "T")).IsValid);
        Assert.False(validador.Validate(new CambiarTarifaImpuesto(Guid.Empty, "T", 3m, inicio, "T")).IsValid);
    }
}
