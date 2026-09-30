using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Tests.Application;

public sealed class CatalogosHandlersTests
{
    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    [Fact]
    public async Task CrearMoneda_Duplicada_Conflicto()
    {
        var monedas = Substitute.For<IMonedaRepositorio>();
        monedas.ObtenerPorCodigoAsync("USD", Arg.Any<CancellationToken>())
            .Returns(Moneda.Crear("USD", "Dólar"));
        var handler = new CrearMonedaHandler(monedas, Uow());

        var r = await handler.Handle(new CrearMoneda("USD", "Dólar", 2, 0.01m, "admin"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("CONFLICT", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task CrearMoneda_Ok()
    {
        var monedas = Substitute.For<IMonedaRepositorio>();
        var handler = new CrearMonedaHandler(monedas, Uow());

        var r = await handler.Handle(new CrearMoneda("USD", "Dólar", 2, 0.01m, "admin"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        await monedas.Received(1).AgregarAsync(Arg.Any<Moneda>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CrearRangoMora_CanastaInexistente_NotFound()
    {
        var rangos = Substitute.For<IRangoMoraRepositorio>();
        var canastas = Substitute.For<ICanastaMoraRepositorio>();
        var handler = new CrearRangoMoraHandler(rangos, canastas, Uow());

        var r = await handler.Handle(
            new CrearRangoMora("A2", "De 1 a 15", 1, 15, 2m, Guid.CreateVersion7(), "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task CrearRangoMora_Traslapado_ReglaNegocio()
    {
        var canastaId = Guid.CreateVersion7();
        var canasta = CanastaMora.Crear("NORMAL", "Normal", 1);
        var rangos = Substitute.For<IRangoMoraRepositorio>();
        rangos.ListarPorCanastaAsync(canastaId, Arg.Any<CancellationToken>())
            .Returns([RangoMora.Crear("A2", "De 1 a 15", 1, 15, 2m, canastaId)]);
        var canastas = Substitute.For<ICanastaMoraRepositorio>();
        canastas.ObtenerPorIdAsync(canastaId, Arg.Any<CancellationToken>()).Returns(canasta);
        var handler = new CrearRangoMoraHandler(rangos, canastas, Uow());

        var r = await handler.Handle(
            new CrearRangoMora("AX", "Traslapado", 10, 20, 3m, canastaId, "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task AgregarTramo_Traslapado_ReglaNegocio()
    {
        var grupo = GrupoImpuesto.Crear("IVA");
        grupo.AgregarTramo("IVA 12%", 12m, new DateOnly(2023, 1, 1), new DateOnly(2024, 3, 31), "1.1.01.05.05",
            "2.5.05.05");
        var grupos = Substitute.For<IGrupoImpuestoRepositorio>();
        grupos.ObtenerPorIdAsync(grupo.Id, Arg.Any<CancellationToken>()).Returns(grupo);
        var cuentas = Substitute.For<SICAFIN.Domain.Contabilidad.ICuentaContableRepositorio>();
        cuentas.ObtenerPorCodigoAsync("1.1.01.05.05", Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Contabilidad.CuentaContable.Crear("1.1.01.05.05", "Efectivo", true));
        cuentas.ObtenerPorCodigoAsync("2.5.05.05", Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Contabilidad.CuentaContable.Crear("2.5.05.05", "IVA por pagar", true));
        var handler = new AgregarTramoImpuestoHandler(grupos, cuentas, Uow());

        var r = await handler.Handle(
            new AgregarTramoImpuesto(grupo.Id, "IVA 15%", 15m, new DateOnly(2024, 1, 1), null, "1.1.01.05.05",
                "2.5.05.05", "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task AgregarTramo_CuentaNoDetalle_ReglaNegocio()
    {
        var grupo = GrupoImpuesto.Crear("IVA");
        var grupos = Substitute.For<IGrupoImpuestoRepositorio>();
        grupos.ObtenerPorIdAsync(grupo.Id, Arg.Any<CancellationToken>()).Returns(grupo);
        var cuentas = Substitute.For<SICAFIN.Domain.Contabilidad.ICuentaContableRepositorio>();
        cuentas.ObtenerPorCodigoAsync("2.5", Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Contabilidad.CuentaContable.Crear("2.5", "Cuentas por pagar", false));
        cuentas.ObtenerPorCodigoAsync("2.5.05.05", Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Contabilidad.CuentaContable.Crear("2.5.05.05", "IVA por pagar", true));
        var handler = new AgregarTramoImpuestoHandler(grupos, cuentas, Uow());

        var r = await handler.Handle(
            new AgregarTramoImpuesto(grupo.Id, "IVA 15%", 15m, new DateOnly(2024, 4, 1), null, "2.5", "2.5.05.05",
                "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task RegistrarEjecucion_ProcesoDesactivado_ReglaNegocio()
    {
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");
        proceso.Desactivar();
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        procesos.ObtenerPorIdAsync(proceso.Id, Arg.Any<CancellationToken>()).Returns(proceso);
        var handler = new RegistrarEjecucionProcesoHandler(
            Substitute.For<IEjecucionProcesoRepositorio>(), procesos, Uow());

        var r = await handler.Handle(
            new RegistrarEjecucionProceso(proceso.Id, null, "admin"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task FinalizarEjecucion_Ok_RegistraCorridaEnProceso()
    {
        var procesoId = Guid.CreateVersion7();
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");
        var ejecucion = EjecucionProceso.Iniciar(procesoId, "{\"loanIds\":[101]}");
        var ejecuciones = Substitute.For<IEjecucionProcesoRepositorio>();
        ejecuciones.ObtenerPorIdAsync(ejecucion.Id, Arg.Any<CancellationToken>()).Returns(ejecucion);
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        procesos.ObtenerPorIdAsync(procesoId, Arg.Any<CancellationToken>()).Returns(proceso);
        var handler = new FinalizarEjecucionProcesoHandler(ejecuciones, procesos, Uow());

        var r = await handler.Handle(
            new FinalizarEjecucionProceso(ejecucion.Id, true, null, "admin"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(EstadoEjecucion.Ok, ejecucion.Estado);
        Assert.NotNull(proceso.UltimaEjecucion);
    }

    [Fact]
    public async Task RegistrarResumen_MonedaInhabilitada_ReglaNegocio()
    {
        var resumenes = Substitute.For<IResumenAnualRepositorio>();
        var monedas = Substitute.For<IMonedaRepositorio>();
        var handler = new RegistrarResumenAnualHandler(resumenes, monedas, Uow());

        var r = await handler.Handle(
            new RegistrarResumenAnual(2025, "2.1.01", "01", "COP", 100m, 40m, "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task RegistrarResumen_Duplicado_Conflicto()
    {
        var resumenes = Substitute.For<IResumenAnualRepositorio>();
        resumenes.ObtenerAsync(2025, "2.1.01", "01", Arg.Any<CancellationToken>())
            .Returns(ResumenAnual.Crear(2025, "2.1.01", "01", "USD", 100m, 40m));
        var monedas = Substitute.For<IMonedaRepositorio>();
        monedas.ObtenerPorCodigoAsync("USD", Arg.Any<CancellationToken>())
            .Returns(Moneda.Crear("USD", "Dólar"));
        var handler = new RegistrarResumenAnualHandler(resumenes, monedas, Uow());

        var r = await handler.Handle(
            new RegistrarResumenAnual(2025, "2.1.01", "01", "USD", 100m, 40m, "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("CONFLICT", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task ActualizarCalendario_SinExistente_Crea()
    {
        var calendarios = Substitute.For<ICalendarioRepositorio>();
        var handler = new ActualizarCalendarioHandler(calendarios, Uow());

        var r = await handler.Handle(
            new ActualizarCalendario(true, true, true, true, true, false, false, true, "admin"),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        await calendarios.Received(1).AgregarAsync(Arg.Any<CalendarioLaboral>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CrearServicioExterno_TipoInvalido_Error()
    {
        var handler = new CrearServicioExternoHandler(
            Substitute.For<IServicioExternoRepositorio>(), Uow());

        var r = await handler.Handle(
            new CrearServicioExterno("SMS-X", "Paloma", "http://x", null, "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("INVALID", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task CrearProceso_CronInvalido_Error()
    {
        var handler = new CrearProcesoProgramadoHandler(
            Substitute.For<IProcesoProgramadoRepositorio>(), Uow());

        var r = await handler.Handle(
            new CrearProcesoProgramado("MAL", "cada noche", null, "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("INVALID", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task DefinirPropiedad_ServicioInexistente_NotFound()
    {
        var handler = new DefinirPropiedadServicioHandler(
            Substitute.For<IServicioExternoRepositorio>(), Uow());

        var r = await handler.Handle(
            new DefinirPropiedadServicio(Guid.CreateVersion7(), "host", "x", false, "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task DefinirPropiedad_Ok_Guarda()
    {
        var servicio = ServicioExterno.Crear("SMTP-CAJA", TipoServicioExterno.Correo, "smtp://x:587");
        var servicios = Substitute.For<IServicioExternoRepositorio>();
        servicios.ObtenerPorIdAsync(servicio.Id, Arg.Any<CancellationToken>()).Returns(servicio);
        var handler = new DefinirPropiedadServicioHandler(servicios, Uow());

        var r = await handler.Handle(
            new DefinirPropiedadServicio(servicio.Id, "password", "clave123", true, "admin"),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal("clave123", servicio.ValorPropiedad("PASSWORD"));
    }

    [Fact]
    public async Task QuitarParametro_Inexistente_ReglaNegocio()
    {
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        procesos.ObtenerPorIdAsync(proceso.Id, Arg.Any<CancellationToken>()).Returns(proceso);
        var handler = new QuitarParametroProcesoHandler(procesos, Uow());

        var r = await handler.Handle(
            new QuitarParametroProceso(proceso.Id, "moneda", "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task ReactivarFeriado_Ok()
    {
        var feriado = Feriado.Crear("Navidad", new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 25));
        feriado.Desactivar();
        var repos = Substitute.For<IFeriadoRepositorio>();
        repos.ObtenerPorIdAsync(feriado.Id, Arg.Any<CancellationToken>()).Returns(feriado);

        var r = await new ReactivarFeriadoHandler(repos, Uow())
            .Handle(new ReactivarFeriado(feriado.Id, "ADMIN"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(feriado.Activo);
    }

    [Fact]
    public async Task ReactivarFeriado_Inexistente_NotFound()
    {
        var repos = Substitute.For<IFeriadoRepositorio>();
        var r = await new ReactivarFeriadoHandler(repos, Uow())
            .Handle(new ReactivarFeriado(Guid.CreateVersion7(), "ADMIN"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }
}
