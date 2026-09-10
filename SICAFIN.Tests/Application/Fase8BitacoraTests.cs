using NSubstitute;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Tests.Application;

public sealed class Fase8BitacoraTests
{
    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    private static IFechaOperativa Fecha(DateOnly hoy)
    {
        var f = Substitute.For<IFechaOperativa>();
        f.Hoy.Returns(hoy);
        return f;
    }

    private static Credito CreditoVencido()
    {
        var c = Credito.Solicitar("CRE-01-000031", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        c.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        c.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        return c;
    }

    private static List<RangoMora> Rangos()
    {
        var canasta = Guid.CreateVersion7();
        return
        [
            RangoMora.Crear("A1", "Al día", 0, 0, 1m, canasta),
            RangoMora.Crear("A2", "De 1 a 15", 1, 15, 2m, canasta)
        ];
    }

    [Fact]
    public async Task MoraDiaria_RegistraBitacoraYAvisa()
    {
        var hoy = new DateOnly(2026, 2, 16);
        var credito = CreditoVencido();
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns([credito]);
        var rangos = Substitute.For<IRangoMoraRepositorio>();
        rangos.ListarAsync(Arg.Any<CancellationToken>()).Returns(Rangos());
        var mapas = Substitute.For<IMapeoProductoCanastaRepositorio>();
        var etiquetas = Substitute.For<IEtiquetaMoraRepositorio>();
        var pausas = Substitute.For<IPausaMoraRepositorio>();
        var buzon = Substitute.For<INotificacionRepositorio>();
        buzon.ExistePendienteAsync(Arg.Any<Guid>(), Arg.Any<TipoNotificacion>(), Arg.Any<CancellationToken>())
            .Returns(false);
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");
        procesos.ObtenerPorNombreAsync("MORA-DIARIA", Arg.Any<CancellationToken>()).Returns(proceso);
        var ejecuciones = Substitute.For<IEjecucionProcesoRepositorio>();

        var handler = new CalificarMoraDiariaHandler(creditos, rangos, mapas, etiquetas, pausas,
            Uow(), Fecha(hoy), buzon, procesos, ejecuciones);
        var r = await handler.Handle(new CalificarMoraDiaria("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        await etiquetas.Received(1).AgregarAsync(Arg.Any<EtiquetaMoraCredito>(), Arg.Any<CancellationToken>());
        await buzon.Received(1).AgregarAsync(Arg.Any<Notificacion>(), Arg.Any<CancellationToken>());
        await ejecuciones.Received(1).AgregarAsync(Arg.Any<EjecucionProceso>(), Arg.Any<CancellationToken>());
        Assert.NotNull(proceso.UltimaEjecucion);
    }

    [Fact]
    public async Task MoraDiaria_Fallo_QuedaEnBitacora()
    {
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ListarActivosAsync(Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<Credito>>>(_ => throw new InvalidOperationException("BD caída"));
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");
        procesos.ObtenerPorNombreAsync("MORA-DIARIA", Arg.Any<CancellationToken>()).Returns(proceso);
        var ejecuciones = Substitute.For<IEjecucionProcesoRepositorio>();

        var handler = new CalificarMoraDiariaHandler(
            creditos, Substitute.For<IRangoMoraRepositorio>(),
            Substitute.For<IMapeoProductoCanastaRepositorio>(), Substitute.For<IEtiquetaMoraRepositorio>(),
            Substitute.For<IPausaMoraRepositorio>(), Uow(), Fecha(new DateOnly(2026, 2, 16)),
            null, procesos, ejecuciones);
        var r = await handler.Handle(new CalificarMoraDiaria("SISTEMA"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        ejecuciones.Received(1).Actualizar(Arg.Is<EjecucionProceso>(e => e.Estado == EstadoEjecucion.Fallo));
    }

    [Fact]
    public async Task TableroProcesos_UnaFilaPorProceso()
    {
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        var p = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");
        procesos.ListarAsync(false, Arg.Any<CancellationToken>()).Returns([p]);
        var ejecuciones = Substitute.For<IEjecucionProcesoRepositorio>();
        ejecuciones.ListarPorProcesoAsync(p.Id, 1, Arg.Any<CancellationToken>())
            .Returns(new List<EjecucionProceso> { EjecucionProceso.Iniciar(p.Id) });

        var handler = new TableroProcesosHandler(procesos, ejecuciones);
        var r = await handler.Handle(new TableroProcesos(), CancellationToken.None);

        Assert.True(r.EsExitoso);
        var fila = Assert.Single(r.Valor);
        Assert.Equal("MORA-DIARIA", fila.Nombre);
        Assert.Equal("EnCurso", fila.UltimoEstado);
    }
}
