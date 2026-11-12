using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Ventanilla;

namespace SICAFIN.Tests.E2E;

public sealed class CajaFase3Tests : E2EJourneyTest
{
    [Theory]
    [InlineData(145, -5)]
    [InlineData(155, 5)]
    public async Task Movimiento_Arqueo_Cierre_HistorialConservanIdentidadYSigno(decimal contado, decimal diferencia)
    {
        var mundo = await MundoLogueadoAsync("caja-fase3");
        var id = await TurnoAbiertoAsync(mundo, 100m);
        using var scope = mundo.Boot.Services.CreateScope();
        var services = scope.ServiceProvider;
        var caja = services.GetRequiredService<VentanillaViewModel>();
        await caja.CargaActual;
        Assert.Equal(id, caja.TurnoAbierto!.Id);
        Assert.Equal(mundo.Usuario, caja.TurnoAbierto.OperadorUsuario);
        var cajaId = caja.TurnoAbierto.CajaId;
        var agencia = await Db(mundo, db => Task.FromResult(db.Cajas.Single(c => c.Id == cajaId).SucursalId));
        caja.MontoMovimiento = 50m;
        caja.DescripcionMovimiento = "Entrada fase 3";
        await caja.RegistrarMovimientoCommand.ExecuteAsync(null);
        Assert.Equal(150m, caja.TurnoAbierto.SaldoSistema);
        Assert.Equal(2, caja.Movimientos.Count);

        var arqueo = services.GetRequiredService<CajaArqueoViewModel>();
        await arqueo.CargaActual;
        arqueo.ConteoFisico = contado;
        Assert.Equal(id, arqueo.TurnoAbierto!.Id);
        Assert.Equal(diferencia, arqueo.Diferencia);
        var nav = services.GetRequiredService<NavigationStore>();
        var navegacion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        nav.NavegacionSolicitada += (_, _) => navegacion.TrySetResult();
        await arqueo.CerrarCommand.ExecuteAsync(null);
        Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
        await navegacion.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var historial = services.GetRequiredService<CajaHistorialViewModel>();
        await historial.CargaActual;
        var turno = Assert.Single(historial.Turnos);
        Assert.Equal(id, turno.Id);
        Assert.Equal(diferencia, turno.Diferencia);
        Assert.Equal(mundo.Usuario, turno.CerradoPor);
        Assert.Equal(agencia, await Db(mundo, db => Task.FromResult(db.Cajas.Single(c => c.Id == turno.CajaId).SucursalId)));
        await caja.RefrescarCommand.ExecuteAsync(null);
        Assert.Null(caja.TurnoAbierto);
        var denegado = await Send(mundo, new RegistrarMovimientoTurno(id, "Entrada", 1m, mundo.Usuario),
            mundo.Sesion with { Permisos = [] });
        Assert.False(denegado.EsExitoso);
        var actual = await Send(mundo, new ObtenerTurnoDelOperador());
        Exitoso(actual, "Turno cerrado");
        Assert.Null(actual.Valor);
    }
}
