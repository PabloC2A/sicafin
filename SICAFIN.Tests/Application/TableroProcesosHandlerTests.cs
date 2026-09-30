using NSubstitute;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Handlers;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Tests.Application;

public sealed class TableroProcesosHandlerTests
{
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
