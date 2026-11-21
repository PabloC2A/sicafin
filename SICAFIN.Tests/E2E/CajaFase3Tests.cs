using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.E2E;

public sealed class CajaFase3Tests : E2EJourneyTest
{
    [Fact]
    public async Task CierreConSaldoRevisadoObsoleto_ConservaElTurnoAbiertoHastaRevisarDeNuevo()
    {
        var mundo = await MundoLogueadoAsync("caja-arqueo-desactualizado");
        var id = await TurnoAbiertoAsync(mundo, 100m);
        var previo = await Send(mundo, new ObtenerTurnoDelOperador());
        Exitoso(previo, "Consultar el saldo para el arqueo");
        var cierre = new CerrarTurno(id, 100m, mundo.Usuario) { SaldoSistemaRevisado = previo.Valor!.SaldoSistema };
        Exitoso(await Send(mundo, new RegistrarMovimientoTurno(id, "Entrada", 20m, mundo.Usuario)), "Entrada posterior a la revisión");

        var rechazado = await Send(mundo, cierre);

        Assert.Contains(rechazado.Errores, e => e.Codigo == "CONFLICT");
        var consultaNueva = await Send(mundo, new ObtenerTurnoDelOperador());
        Exitoso(consultaNueva, "El turno sigue abierto tras el rechazo");
        var turno = Assert.IsType<TurnoCajaDto>(consultaNueva.Valor);
        Assert.Null(turno.SaldoConteo);
        Assert.Equal(120m, turno.SaldoSistema);
        Exitoso(await Send(mundo, cierre with { SaldoConteo = 120m, SaldoSistemaRevisado = turno.SaldoSistema }), "Cerrar tras revisar el nuevo saldo");
        var persistido = await Db(mundo, db => db.TurnosCaja.SingleAsync(t => t.Id == id));
        Assert.Equal(0m, persistido.Diferencia);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CierreYMovimientoEnDosContextos_RechazanLaEscrituraConTurnoRastreadoObsoleto(bool ganaCierre)
    {
        var mundo = await MundoLogueadoAsync("caja-arqueo-concurrencia");
        var id = await TurnoAbiertoAsync(mundo, 100.25m);
        using var primero = mundo.Boot.Services.CreateScope();
        var dbPrimero = primero.ServiceProvider.GetRequiredService<SicafinDbContext>();
        var turnoLeido = await dbPrimero.TurnosCaja.SingleAsync(t => t.Id == id);
        var cierre = new CerrarTurno(id, turnoLeido.SaldoSistema, mundo.Usuario) { SaldoSistemaRevisado = turnoLeido.SaldoSistema };
        var movimiento = new RegistrarMovimientoTurno(id, "Entrada", 20.09m, mundo.Usuario);
        IRequest<Resultado<Guid>> gana = ganaCierre ? cierre : movimiento;
        IRequest<Resultado<Guid>> pierde = ganaCierre ? movimiento : cierre;
        Exitoso(await Send(mundo, gana), "Guardar la primera operación desde otra conexión");

        var resultado = await primero.ServiceProvider.GetRequiredService<IMediator>().Send(pierde);

        Assert.Contains(resultado.Errores, e => e.Codigo == "CONFLICT");
        await Db(mundo, async db =>
        {
            var turno = await db.TurnosCaja.Include(t => t.Movimientos).SingleAsync(t => t.Id == id);
            Assert.Equal(!ganaCierre, turno.EstaAbierto);
            Assert.Equal(ganaCierre ? 100.25m : 120.34m, turno.SaldoSistema);
            Assert.Equal(ganaCierre ? 100.25m : (decimal?)null, turno.SaldoConteo);
            Assert.Equal(ganaCierre ? 1 : 2, turno.Movimientos.Count);
            var accionFallida = pierde.GetType().Name;
            var auditoria = await db.AuditoriaComandos.SingleAsync(a => a.Accion == accionFallida);
            Assert.False(auditoria.Exitoso);
            return true;
        });
    }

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

        var consultaHistorial = new ListarTurnos(cajaId);
        var sinPermisoCaja = await Send(mundo, consultaHistorial, mundo.Sesion with { Permisos = [Permisos.ReportesVer] });
        Assert.Contains(sinPermisoCaja.Errores, e => e.Codigo == "FORBIDDEN");
        var conPermisoCaja = await Send(mundo, consultaHistorial, mundo.Sesion with { Permisos = [Permisos.AhorrosOperar] });
        Exitoso(conPermisoCaja, "Historial con permiso de caja");
        Assert.Equal(id, Assert.Single(conPermisoCaja.Valor).Id);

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
