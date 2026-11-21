using SICAFIN.Desktop.Presentation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Seguridad;
using MediatR;

namespace SICAFIN.Tests.E2E;

public sealed class CreditoFase7Tests : E2EJourneyTest
{
    private static async Task Confirmar(NavigationStore nav, Func<bool> ocupado)
    {
        Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
        for (var i = 0; i < 1000 && ocupado(); i++) await Task.Delay(10);
        Assert.False(ocupado()); Assert.Null(nav.CurrentModalViewModel);
    }
    [Fact]
    public async Task SolicitudGarantesRetiroAprobacionDesembolsoCobroReversoReestructuraYFavor_Persisten()
    {
        var mundo = await MundoLogueadoAsync("credito-fase7"); var admin = mundo.Sesion;
        var producto = await Send(mundo, new CrearProductoCredito("Crédito fase 7", 12m, 100m, 5000m, 24, mundo.Usuario)); Exitoso(producto, "Producto");
        var socio = await SocioActivoAsync(mundo, "1101010104"); var turnoId = await TurnoAbiertoAsync(mundo, 1000m);
        var titular = await Send(mundo, new ConsultarCliente(socio)); Exitoso(titular, "Titular");
        var rolGerente = await Db(mundo, db => Task.FromResult(db.Roles.Single(r => r.Nombre == "Gerente").Id));
        Exitoso(await Send(mundo, new RegistrarUsuario("revisor7", "Revisor fase 7", ClaveAdmin, rolGerente, mundo.Usuario)), "Crear revisor");
        using var scope = mundo.Boot.Services.CreateScope(); var services = scope.ServiceProvider; var nav = services.GetRequiredService<NavigationStore>();
        var solicitud = services.GetRequiredService<CreditoSolicitudViewModel>(); await solicitud.CargaActual;
        solicitud.SocioSolicitante = titular.Valor.AOperativo(); solicitud.ProductoId = producto.Valor; solicitud.MontoSolicitado = 100m; solicitud.PlazoMeses = 6;
        await solicitud.RegistrarCommand.ExecuteAsync(null); Assert.False(solicitud.RegistrarCommand.CanExecute(null));
        var cuentas = await Send(mundo, new ListarCreditos(socio)); Exitoso(cuentas, "Consulta solicitud"); var credito = Assert.Single(cuentas.Valor);
        var cartera = services.GetRequiredService<CreditoCarteraViewModel>(); await cartera.CargaActual;
        cartera.Inicializar(new(credito.Id)); await cartera.CargaActual; Assert.False(cartera.HayErrorCredito);
        async Task Agregar(string nombre, string documento, decimal monto)
        {
            cartera.Garantes.GaranteExterno = true; cartera.Garantes.NombresGaranteExterno = nombre;
            cartera.Garantes.CedulaGaranteExterno = documento; cartera.Garantes.MontoNuevaGarantia = monto;
            await cartera.Garantes.AgregarGaranteCommand.ExecuteAsync(null); await Confirmar(nav, () => cartera.IsBusy);
        }
        await Agregar("Zulu garante", "1710034065", 100m); await Agregar("Ana garante", "1701234567", 75m);
        var ana = cartera.Garantes.FilasGarantes.First(); Assert.Equal("Ana garante", ana.Nombres);
        var anaIndice = ana.IndiceReal;
        await cartera.Garantes.RetirarGaranteCommand.ExecuteAsync(ana); await Confirmar(nav, () => cartera.IsBusy);
        Assert.Equal(2, cartera.Credito!.Garantes.Count);
        Assert.Equal("Retirado", cartera.Credito.Garantes.Single(g => g.Nombres == "Ana garante").Estado);
        Assert.Equal(anaIndice, cartera.Credito.Garantes.Single(g => g.Nombres == "Ana garante").IndiceOriginal);
        Assert.Equal("Activo", cartera.Credito.Garantes.Single(g => g.Nombres == "Zulu garante").Estado);
        cartera.GestionCredito.BuroFuente = "Evaluación fase 7"; cartera.GestionCredito.BuroScore = 720; cartera.GestionCredito.BuroScoreMinimo = 650;
        await cartera.GestionCredito.RegistrarBuroCommand.ExecuteAsync(null);
        Assert.Equal(720, Assert.Single(cartera.GestionCredito.Gestion!.VerificacionesBuro).Score);
        var aprobacion = services.GetRequiredService<CreditoAprobacionViewModel>(); aprobacion.Inicializar(new(credito.Id)); await aprobacion.CargaActual;
        await aprobacion.AprobarCommand.ExecuteAsync(null); await Confirmar(nav, () => aprobacion.IsBusy);
        aprobacion.Inicializar(new(credito.Id)); await aprobacion.CargaActual;
        Assert.NotEmpty(aprobacion.Credito!.Cuotas);
        await aprobacion.DesembolsarCommand.ExecuteAsync(null); await Confirmar(nav, () => aprobacion.IsBusy);
        var cobro = services.GetRequiredService<CreditoCobranzaViewModel>(); cobro.Inicializar(new(credito.Id)); await cobro.CargaActual; cobro.MontoCobro = 20m;
        await cobro.ConfirmarCobroCommand.ExecuteAsync(null); await Confirmar(nav, () => cobro.IsBusy);
        Assert.True(cobro.DatosReciboDisponibles); Assert.True(cobro.UltimoCobro!.Secuencia > 0); Assert.Equal(Guid.Empty, cobro.IdUltimoCobro);
        cobro.MotivoReversion = "Cobro digitado por error"; await cobro.ReversarCommand.ExecuteAsync(null); await Confirmar(nav, () => cobro.IsBusy);
        cartera.Inicializar(new(credito.Id)); await cartera.CargaActual;
        cartera.Reestructura.MesesExtra = 3; cartera.Reestructura.MotivoReestructura = "Extensión de plazo acordada";
        await cartera.Reestructura.SolicitarReestructuraCommand.ExecuteAsync(null);
        var reestructura = Assert.Single(cartera.Reestructura.Solicitudes); Assert.Equal("Solicitada", reestructura.Estado);
        // La UI impide que el mismo operador apruebe su propia solicitud.
        await cartera.Reestructura.AprobarSolicitudCommand.ExecuteAsync(reestructura.Id);
        Assert.Equal("Solicitada", Assert.Single(cartera.Reestructura.Solicitudes).Estado);
        var login = new LoginViewModel(services.GetRequiredService<IMediator>(), services.GetRequiredService<SesionActual>()) { CodigoCajero = "revisor7", Password = ClaveAdmin };
        SesionDto? revisor = null; login.LoginSucceeded += s => revisor = s; await login.LoginCommand.ExecuteAsync(null); Assert.NotNull(revisor);
        mundo.Sesion = revisor!;
        await cartera.Reestructura.AprobarSolicitudCommand.ExecuteAsync(reestructura.Id); Assert.Equal("Aprobada", Assert.Single(cartera.Reestructura.Solicitudes).Estado);
        await cartera.Reestructura.AplicarSolicitudCommand.ExecuteAsync(reestructura.Id);
        Assert.Equal("Aplicada", Assert.Single(cartera.Reestructura.Solicitudes).Estado); Assert.False(cartera.HayErrorCredito);
        mundo.Sesion = admin; services.GetRequiredService<SesionActual>().Iniciar(admin);
        cobro.Inicializar(new(credito.Id)); await cobro.CargaActual; cobro.NuevoCobroCommand.Execute(null);
        var deuda = cobro.Credito!.TotalAdeudado!.Value; cobro.MontoCobro = deuda + 10m; cobro.PermitirExcedente = true;
        await cobro.ConfirmarCobroCommand.ExecuteAsync(null); await Confirmar(nav, () => cobro.IsBusy);
        Assert.Equal(10m, cobro.Credito!.SaldoAFavor); Assert.Equal(10m, cobro.SobrepagoRecibo); Assert.Equal("Pagado", cobro.Credito.Estado);
        cobro.MontoReembolso = 10m; await cobro.ReembolsarFavorCommand.ExecuteAsync(null); await Confirmar(nav, () => cobro.IsBusy);
        var ficha = services.GetRequiredService<CreditoFichaViewModel>(); ficha.CargarPorId(credito.Id); await ficha.CargaActual;
        Assert.Equal("Pagado", ficha.Credito!.Estado); Assert.Equal(0m, ficha.Credito.SaldoAFavor); Assert.Equal(0m, ficha.Credito.SaldoCapital);
        Assert.Contains(ficha.Garantes, g => g.Nombres == "Ana garante" && g.Estado == "Retirado");
        var persistido = await Send(mundo, new ObtenerCredito(credito.Id)); Exitoso(persistido, "Crédito final"); Assert.Equal("Pagado", persistido.Valor.Estado);
        var caja = await Send(mundo, new ObtenerTurnoDelOperador()); Assert.Equal(turnoId, caja.Valor!.Id); Assert.Equal(1000m + deuda - 100m, caja.Valor.SaldoSistema);
        var asientos = await Db(mundo, db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync());
        Assert.True(asientos.Count >= 6); Assert.All(asientos, a => Assert.True(a.EstaBalanceado));
        var otra = services.GetRequiredService<CreditoSolicitudViewModel>(); await otra.CargaActual;
        otra.SocioSolicitante = titular.Valor.AOperativo(); otra.ProductoId = producto.Valor; otra.MontoSolicitado = 100m; otra.PlazoMeses = 6;
        await otra.RegistrarCommand.ExecuteAsync(null);
        var operaciones = await Send(mundo, new ListarCreditos(socio)); Exitoso(operaciones, "Consultar otra solicitud");
        var solicitudParaRechazar = operaciones.Valor.Single(c => c.PuedeAprobarse);
        var rechazo = services.GetRequiredService<CreditoAprobacionViewModel>(); rechazo.Inicializar(new(solicitudParaRechazar.Id)); await rechazo.CargaActual;
        rechazo.MotivoRechazo = "Documentación insuficiente"; await rechazo.RechazarCommand.ExecuteAsync(null); await Confirmar(nav, () => rechazo.IsBusy);
        var rechazada = await Send(mundo, new ObtenerCredito(solicitudParaRechazar.Id)); Exitoso(rechazada, "Rechazo persistido");
        Assert.Equal("Rechazado", rechazada.Valor.Estado);
        Assert.Equal(asientos.Count, await Db(mundo, db => db.AsientosContables.CountAsync()));
    }
}
