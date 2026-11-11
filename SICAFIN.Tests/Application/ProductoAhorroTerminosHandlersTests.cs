using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Application.Productos.Handlers;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Alta y actualización de un producto de ahorro con sus términos: valores por defecto, nombre corto único,
/// actualización parcial (un dato nulo no cambia nada) y que un dato inválido no deje el producto a medio cambiar.
/// </summary>
public sealed class ProductoAhorroTerminosHandlersTests
{
    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    private sealed class Entorno
    {
        public IProductoAhorroRepositorio Productos { get; } = Substitute.For<IProductoAhorroRepositorio>();
        public IUnitOfWork Uow { get; } = ProductoAhorroTerminosHandlersTests.Uow();
        public ProductoAhorro? Creado { get; private set; }

        public Entorno(params ProductoAhorro[] existentes)
        {
            Productos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(call => existentes.FirstOrDefault(p => p.Id == (Guid)call[0]!));
            Productos.ObtenerPorNombreAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => existentes.FirstOrDefault(p => p.Nombre == (string)call[0]!));
            Productos.ObtenerPorNombreCortoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => existentes.FirstOrDefault(p => string.Equals(
                    p.NombreCorto, ((string)call[0]!).Trim(), StringComparison.OrdinalIgnoreCase)));
            Productos.AgregarAsync(Arg.Do<ProductoAhorro>(p => Creado = p), Arg.Any<CancellationToken>())
                .Returns(Task.CompletedTask);
        }

        public CrearProductoAhorroHandler Alta() =>
            new(Productos, Substitute.For<IGrupoImpuestoRepositorio>(), Uow);

        public IGrupoImpuestoRepositorio Grupos { get; } = Substitute.For<IGrupoImpuestoRepositorio>();
        public ActualizarProductoAhorroHandler Actualizacion() => new(Productos, Grupos, Uow);
    }

    private static CrearProductoAhorro Alta(
        string nombre = "Vista libre", string? corto = "VLIB", TerminosAhorroDto? terminos = null,
        InactividadAhorroDto? inactividad = null, decimal saldoMinimo = 0m, string tipo = "Vista",
        int? plazoMeses = null, decimal tasa = 2m) =>
        new(nombre, tipo, tasa, "gerente", SaldoMinimoApertura: saldoMinimo, PlazoMeses: plazoMeses,
            RetieneImpuesto: false, NombreCorto: corto, Terminos: terminos, Inactividad: inactividad);

    private static ProductoAhorro Existente(
        string nombre = "Vista", string corto = "VIST", TerminosAhorro? terminos = null,
        InactividadAhorro? inactividad = null) =>
        ProductoAhorro.Crear(nombre, corto, TipoProductoAhorro.Vista, 2m, terminos: terminos, inactividad: inactividad);

    [Fact]
    public async Task Actualizar_GrupoDeRetencionInvalido_NoModificaNingunDato()
    {
        var producto = Existente();
        var entorno = new Entorno(producto);
        var resultado = await entorno.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", Nombre: "Nuevo", RetieneImpuesto: true),
            CancellationToken.None);
        Assert.False(resultado.EsExitoso);
        Assert.Equal("Vista", producto.Nombre);
        Assert.False(producto.RetieneImpuesto);
        await entorno.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Actualizar_DatosYDesactivarRetencion_SeGuardanJuntos()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
            retieneImpuesto: true, grupoImpuestoId: Guid.NewGuid());
        var entorno = new Entorno(producto);
        var resultado = await entorno.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", Nombre: "Nuevo", RetieneImpuesto: false),
            CancellationToken.None);
        Assert.True(resultado.EsExitoso);
        Assert.Equal("Nuevo", producto.Nombre);
        Assert.False(producto.RetieneImpuesto);
        Assert.Null(producto.GrupoImpuestoId);
        await entorno.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Actualizar_EliminarDescripcion_GuardaCampoVacio()
    {
        var producto = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m, descripcion: "Antes");
        var entorno = new Entorno(producto);
        var resultado = await entorno.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", EliminarDescripcion: true), CancellationToken.None);
        Assert.True(resultado.EsExitoso);
        Assert.Null(producto.Descripcion);
        await entorno.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // ---- Alta ---------------------------------------------------------------------------

    [Fact]
    public async Task Alta_SinTerminos_TomaLosPorDefectoYElSaldoMinimoDelComando()
    {
        var e = new Entorno();

        var r = await e.Alta().Handle(Alta(saldoMinimo: 25m), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        var p = e.Creado!;
        Assert.Equal("VLIB", p.NombreCorto);
        Assert.Equal(25m, p.SaldoMinimoApertura);
        Assert.Equal(TerminosAhorro.Crear(saldoMinimoApertura: 25m), p.Terminos);
        Assert.Equal(InactividadAhorro.Ninguna, p.Inactividad);
        await e.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Alta_ConTodosLosTerminos_LosGuarda()
    {
        var e = new Entorno();
        var terminos = new TerminosAhorroDto(
            Capitalizacion: "Diaria", Abono: "AniversarioTrimestral", MetodoSaldo: "SaldoPromedioDiario", DiasDelAnio: 360,
            BloqueoFrecuencia: 3, BloqueoUnidad: "Meses", ComisionRetiroEnTransferencias: true,
            PermiteSobregiro: true, LimiteSobregiro: 200m, TasaSobregiroAnual: 18m, SaldoMinimoInteresSobregiro: 10m,
            ExigeSaldoMinimo: true, SaldoMinimoRequerido: 20m, PermiteGravamen: true, LimiteGravamen: 500m,
            SaldoMinimoParaInteres: 5m);

        var r = await e.Alta().Handle(
            Alta(terminos: terminos, inactividad: new InactividadAhorroDto(true, 90, 180, 365), saldoMinimo: 50m),
            CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        var t = e.Creado!.Terminos;
        Assert.Equal(PeriodoCapitalizacion.Diaria, t.Capitalizacion);
        Assert.Equal(PeriodoAbono.AniversarioTrimestral, t.Abono);
        Assert.Equal(MetodoSaldoInteres.SaldoPromedioDiario, t.MetodoSaldo);
        Assert.Equal(360, t.DiasDelAnio);
        Assert.Equal((3, UnidadBloqueo.Meses), (t.BloqueoFrecuencia, t.BloqueoUnidad));
        Assert.True(t.ComisionRetiroEnTransferencias);
        Assert.Equal((true, 200m, 18m, 10m),
            (t.PermiteSobregiro, t.LimiteSobregiro, t.TasaSobregiroAnual, t.SaldoMinimoInteresSobregiro));
        Assert.Equal((true, 20m), (t.ExigeSaldoMinimo, t.SaldoMinimoRequerido));
        Assert.Equal((true, 500m), (t.PermiteGravamen, t.LimiteGravamen));
        Assert.Equal(5m, t.SaldoMinimoParaInteres);
        Assert.Equal(50m, t.SaldoMinimoApertura);
        Assert.Equal((true, 90, 180, 365),
            (e.Creado.Inactividad.SeguimientoActivo, e.Creado.Inactividad.DiasAInactiva,
                e.Creado.Inactividad.DiasADormida, e.Creado.Inactividad.DiasAAbandono));
    }

    [Fact]
    public async Task Alta_ConNombreCortoDeOtroProducto_EsConflictoSinImportarLasMayusculas()
    {
        var e = new Entorno(Existente());

        var r = await e.Alta().Handle(Alta(nombre: "Otra vista", corto: "vist"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("CONFLICT", r.Errores[0].Codigo);
        Assert.Contains("nombre corto", r.Errores[0].Mensaje);
        Assert.Null(e.Creado);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Alta_ConNombreDeOtroProducto_EsConflicto()
    {
        var e = new Entorno(Existente());

        var r = await e.Alta().Handle(Alta(nombre: "Vista", corto: "OTRA"), CancellationToken.None);

        Assert.Equal("CONFLICT", r.Errores[0].Codigo);
        Assert.Null(e.Creado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Alta_SinNombreCorto_SeRechazaAunSinElPipelineDeValidacion(string? corto)
    {
        var e = new Entorno();

        var r = await e.Alta().Handle(Alta(corto: corto), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("nombre corto", r.Errores[0].Mensaje);
        Assert.Null(e.Creado);
    }

    [Fact]
    public async Task Alta_ConSobregiroMayorQueElGravamen_EsInvalida()
    {
        var e = new Entorno();
        var terminos = new TerminosAhorroDto(
            PermiteSobregiro: true, LimiteSobregiro: 600m, PermiteGravamen: true, LimiteGravamen: 500m);

        var r = await e.Alta().Handle(Alta(terminos: terminos), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("INVALID", r.Errores[0].Codigo);
        Assert.Contains("límite de sobregiro no puede superar", r.Errores[0].Mensaje);
        Assert.Null(e.Creado);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Alta_ConSeguimientoSinPlazos_EsInvalida()
    {
        var e = new Entorno();

        var r = await e.Alta().Handle(
            Alta(inactividad: new InactividadAhorroDto(SeguimientoActivo: true)), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("inactiva", r.Errores[0].Mensaje);
        Assert.Null(e.Creado);
    }

    [Fact]
    public async Task Alta_DePlazoFijoConTerminosDeLibreta_EsInvalidaYNoGuardaNada()
    {
        var e = new Entorno();
        var terminos = new TerminosAhorroDto(PermiteSobregiro: true, LimiteSobregiro: 100m);

        var r = await e.Alta().Handle(
            Alta(corto: "DPF1", tipo: "PlazoFijo", plazoMeses: 12, tasa: 6m, terminos: terminos),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("INVALID", r.Errores[0].Codigo);
        Assert.Contains("no admite sobregiro", r.Errores[0].Mensaje);
        Assert.Null(e.Creado);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Alta_DePlazoFijoConAbonoDiario_EsInvalida()
    {
        var e = new Entorno();

        var r = await e.Alta().Handle(
            Alta(corto: "DPF1", tipo: "PlazoFijo", plazoMeses: 12, tasa: 6m,
                terminos: new TerminosAhorroDto(Abono: "Diario", Capitalizacion: "Diaria")),
            CancellationToken.None);

        Assert.Equal("INVALID", r.Errores[0].Codigo);
        Assert.Contains("no se abona a diario", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Alta_DePlazoFijoConLosTerminosDeUnDeposito_Vale()
    {
        var e = new Entorno();
        var terminos = new TerminosAhorroDto(
            Capitalizacion: "Mensual", Abono: "Trimestral", DiasDelAnio: 360, BloqueoFrecuencia: 12,
            BloqueoUnidad: "Meses");

        var r = await e.Alta().Handle(
            Alta(corto: "DPF1", tipo: "PlazoFijo", plazoMeses: 12, tasa: 6m, saldoMinimo: 100m, terminos: terminos),
            CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        Assert.Equal(100m, e.Creado!.SaldoMinimoApertura);
        Assert.Equal(PeriodoAbono.Trimestral, e.Creado.Terminos.Abono);
    }

    // ---- Actualización --------------------------------------------------------------------

    [Fact]
    public async Task Actualizar_PlazoFijoConGravamen_EsInvalidaYNoCambiaNada()
    {
        var deposito = ProductoAhorro.Crear("DPF", "DPF1", TipoProductoAhorro.PlazoFijo, 6m, 12);
        var e = new Entorno(deposito);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(deposito.Id, "gerente", TasaInteresAnual: 8m,
                Terminos: new TerminosAhorroDto(PermiteGravamen: true, LimiteGravamen: 100m)),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("INVALID", r.Errores[0].Codigo);
        Assert.Contains("no admite gravamen", r.Errores[0].Mensaje);
        Assert.Equal(6m, deposito.TasaInteresAnual);
        Assert.False(deposito.Terminos.PermiteGravamen);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Actualizar_PlazoFijoSoloLaTasaYElBloqueo_Vale()
    {
        var deposito = ProductoAhorro.Crear("DPF", "DPF1", TipoProductoAhorro.PlazoFijo, 6m, 12);
        var e = new Entorno(deposito);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(deposito.Id, "gerente", TasaInteresAnual: 7m,
                Terminos: new TerminosAhorroDto(BloqueoFrecuencia: 30, BloqueoUnidad: "Dias")),
            CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        Assert.Equal(7m, deposito.TasaInteresAnual);
        Assert.Equal((30, UnidadBloqueo.Dias), (deposito.Terminos.BloqueoFrecuencia, deposito.Terminos.BloqueoUnidad));
    }

    [Fact]
    public async Task Actualizar_Parcial_SoloCambiaLoQueSeEnvia()
    {
        var original = TerminosAhorro.Crear(
            capitalizacion: PeriodoCapitalizacion.Diaria, abono: PeriodoAbono.Mensual, diasDelAnio: 360,
            saldoMinimoApertura: 40m, bloqueoFrecuencia: 2, bloqueoUnidad: UnidadBloqueo.Semanas);
        var producto = Existente(terminos: original);
        var e = new Entorno(producto);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", Terminos: new TerminosAhorroDto(Abono: "Trimestral")),
            CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        Assert.Equal(PeriodoAbono.Trimestral, producto.Terminos.Abono);
        Assert.Equal(PeriodoCapitalizacion.Diaria, producto.Terminos.Capitalizacion);
        Assert.Equal(360, producto.Terminos.DiasDelAnio);
        Assert.Equal(40m, producto.SaldoMinimoApertura);
        Assert.Equal((2, UnidadBloqueo.Semanas), (producto.Terminos.BloqueoFrecuencia, producto.Terminos.BloqueoUnidad));
        Assert.Equal("Vista", producto.Nombre);
        Assert.Equal("VIST", producto.NombreCorto);
        Assert.Equal(2m, producto.TasaInteresAnual);
        await e.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Actualizar_NombreCortoYSaldoMinimoYTasa_LosCambia()
    {
        var producto = Existente();
        var e = new Entorno(producto);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", NombreCorto: "vip", TasaInteresAnual: 3.25m,
                SaldoMinimoApertura: 75m, Descripcion: "Para socios"),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal("VIP", producto.NombreCorto);
        Assert.Equal(3.25m, producto.TasaInteresAnual);
        Assert.Equal(75m, producto.SaldoMinimoApertura);
        Assert.Equal("Para socios", producto.Descripcion);
    }

    [Fact]
    public async Task Actualizar_ConElMismoNombreCortoDelPropioProducto_NoEsConflicto()
    {
        var producto = Existente();
        var e = new Entorno(producto);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", Nombre: "Vista", NombreCorto: "vist"),
            CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
    }

    [Fact]
    public async Task Actualizar_ConElNombreCortoDeOtroProducto_EsConflictoYNoCambiaNada()
    {
        var producto = Existente();
        var otro = Existente("Plazo", "PLZO");
        var e = new Entorno(producto, otro);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", NombreCorto: "plzo", TasaInteresAnual: 9m),
            CancellationToken.None);

        Assert.Equal("CONFLICT", r.Errores[0].Codigo);
        Assert.Equal("VIST", producto.NombreCorto);
        Assert.Equal(2m, producto.TasaInteresAnual);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Actualizar_ConUnTerminoInvalido_NoCambiaNingunDato()
    {
        var producto = Existente();
        var e = new Entorno(producto);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", Nombre: "Nuevo nombre", TasaInteresAnual: 5m,
                Terminos: new TerminosAhorroDto(BloqueoFrecuencia: 3)),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("INVALID", r.Errores[0].Codigo);
        Assert.Equal("Vista", producto.Nombre);
        Assert.Equal(2m, producto.TasaInteresAnual);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Actualizar_FrecuenciaDeBloqueoEnCero_QuitaElBloqueo()
    {
        var producto = Existente(terminos: TerminosAhorro.Crear(bloqueoFrecuencia: 6, bloqueoUnidad: UnidadBloqueo.Meses));
        var e = new Entorno(producto);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", Terminos: new TerminosAhorroDto(BloqueoFrecuencia: 0)),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Null(producto.Terminos.BloqueoFrecuencia);
        Assert.Null(producto.Terminos.BloqueoUnidad);
    }

    [Fact]
    public async Task Actualizar_ApagarElSobregiro_DejaSusImportesEnCero()
    {
        var producto = Existente(terminos: TerminosAhorro.Crear(
            permiteSobregiro: true, limiteSobregiro: 300m, tasaSobregiroAnual: 20m));
        var e = new Entorno(producto);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", Terminos: new TerminosAhorroDto(PermiteSobregiro: false)),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.False(producto.Terminos.PermiteSobregiro);
        Assert.Equal(0m, producto.Terminos.LimiteSobregiro);
        Assert.Equal(0m, producto.Terminos.TasaSobregiroAnual);
    }

    [Fact]
    public async Task Actualizar_ApagarElSeguimientoDeInactividad_DescartaLosPlazos()
    {
        var producto = Existente(inactividad: InactividadAhorro.Crear(true, 90, 180, 365));
        var e = new Entorno(producto);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", Inactividad: new InactividadAhorroDto(SeguimientoActivo: false)),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(InactividadAhorro.Ninguna, producto.Inactividad);
    }

    [Fact]
    public async Task Actualizar_CambiarSoloUnPlazoDeInactividad_ConservaLosOtros()
    {
        var producto = Existente(inactividad: InactividadAhorro.Crear(true, 90, 180, 365));
        var e = new Entorno(producto);

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(producto.Id, "gerente", Inactividad: new InactividadAhorroDto(DiasAAbandono: 720)),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal((90, 180, 720),
            (producto.Inactividad.DiasAInactiva, producto.Inactividad.DiasADormida, producto.Inactividad.DiasAAbandono));
    }

    [Fact]
    public async Task Actualizar_ProductoInexistente_EsNoEncontrado()
    {
        var e = new Entorno();

        var r = await e.Actualizacion().Handle(
            new ActualizarProductoAhorro(Guid.CreateVersion7(), "gerente", Nombre: "X"), CancellationToken.None);

        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }
}
