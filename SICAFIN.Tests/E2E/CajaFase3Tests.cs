using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.E2E;

public sealed class CajaFase3Tests : E2EJourneyTest
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AperturasPreparadasEnDosContextos_SoloPersisteLaPrimera(bool mismaCaja)
    {
        var mundo = await MundoLogueadoAsync("caja-apertura-concurrencia");
        var rol = await Send(mundo, new CrearRol("Operador para concurrencia", null, [Permisos.AhorrosOperar], mundo.Usuario));
        Exitoso(rol, "crear rol de caja");
        var operador = await Send(mundo, new RegistrarUsuario("operador.segundo", "Operador de prueba",
            "Clave-prueba-2026!", rol.Valor, mundo.Usuario));
        Exitoso(operador, "registrar segundo operador");

        var (cajaA, cajaB, personalA, personalB) = await Db(mundo, async db =>
        {
            var sucursalId = await db.Sucursales.Select(s => s.Id).SingleAsync();
            var primeraCaja = Caja.Crear("Caja primera", sucursalId);
            var segundaCaja = Caja.Crear("Caja segunda", sucursalId);
            var primerCajero = Personal.Crear("Ana", "Prueba", "1710034065", "0990000001", sucursalId, false,
                usuarioId: mundo.Sesion.UsuarioId);
            var segundoCajero = Personal.Crear("Luis", "Prueba", "1101010104", "0990000002", sucursalId, false,
                usuarioId: operador.Valor);
            db.Cajas.AddRange(primeraCaja, segundaCaja);
            db.Personal.AddRange(primerCajero, segundoCajero);
            await db.SaveChangesAsync();
            return (primeraCaja.Id, segundaCaja.Id, primerCajero.Id, segundoCajero.Id);
        });

        var cajaSeleccionada = mismaCaja ? cajaA : cajaB;
        var cajeroSeleccionado = mismaCaja ? personalB : personalA;
        var operadorSeleccionado = mismaCaja ? "operador.segundo" : mundo.Usuario;
        var fecha = mundo.Boot.Services.GetRequiredService<IFechaOperativa>();
        var apertura = fecha.Ahora.AddMinutes(-1).ToUniversalTime();
        var primera = TurnoCaja.Abrir(cajaA, personalA, 100m, mundo.Usuario,
            aperturaEn: apertura, fechaOperativa: fecha.Hoy);
        var segunda = TurnoCaja.Abrir(cajaSeleccionada, cajeroSeleccionado, 200m, mundo.Usuario,
            aperturaEn: apertura, operadorUsuario: operadorSeleccionado, fechaOperativa: fecha.Hoy);
        using var ambitoA = mundo.Boot.Services.CreateScope();
        using var ambitoB = mundo.Boot.Services.CreateScope();
        var repoA = ambitoA.ServiceProvider.GetRequiredService<ITurnoCajaRepositorio>();
        var repoB = ambitoB.ServiceProvider.GetRequiredService<ITurnoCajaRepositorio>();
        Assert.Empty(await repoA.ListarAsync(soloAbiertos: true));
        Assert.Empty(await repoB.ListarAsync(soloAbiertos: true));
        await repoA.AgregarAsync(primera);
        await repoB.AgregarAsync(segunda);

        await GuardarAutorizadoAsync(ambitoA.ServiceProvider);
        var rechazo = await Assert.ThrowsAsync<DomainException>(() => GuardarAutorizadoAsync(ambitoB.ServiceProvider));
        Assert.Contains(mismaCaja ? "caja ya tiene" : "operador ya tiene", rechazo.Message, StringComparison.Ordinal);
        var persistido = await Db(mundo, db => db.TurnosCaja.Include(t => t.Movimientos).SingleAsync());
        Assert.Equal(primera.Id, persistido.Id);
        Assert.Equal(100m, persistido.SaldoSistema);
        Assert.Single(persistido.Movimientos);

        Exitoso(await Send(mundo, new CerrarTurno(primera.Id, 100m, mundo.Usuario)), "cerrar primera apertura");
        Exitoso(await Send(mundo, new AbrirTurno(cajaSeleccionada, cajeroSeleccionado, 200m, mundo.Usuario)), "abrir tras el cierre");

        static Task<int> GuardarAutorizadoAsync(IServiceProvider servicios)
        {
            var validador = servicios.GetRequiredService<IValidacionSesionActual>();
            var captura = Assert.IsType<AutorizacionDeEscritura>(validador.CapturarEscritura(validador.Version));
            var contexto = servicios.GetRequiredService<ContextoAutorizacionDeEscritura>();
            var uow = servicios.GetRequiredService<IUnitOfWork>();
            return contexto.EjecutarAsync(captura, () => uow.GuardarCambiosAsync());
        }
    }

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
