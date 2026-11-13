using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.E2E;

public sealed class IntegracionFase11Tests : E2EJourneyTest
{
    [Fact]
    public async Task AhorroAporteDividendoCreditoCajaCierreYConsulta_ConservanIdentidadYSaldos()
    {
        var mundo = await MundoLogueadoAsync("integracion-fase11");
        var socio = await SocioActivoAsync(mundo, "1101010104"); var otro = await SocioActivoAsync(mundo, "1710034065");
        var turno = await TurnoAbiertoAsync(mundo, 1000m);
        var inicio = DateOnly.FromDateTime((await Send(mundo, new ObtenerTurnoDelOperador())).Valor!.AperturaEn);
        FijarFecha(mundo, inicio);
        var medio = await Db(mundo, db => db.MediosPago.Where(p => p.EsEfectivo).Select(p => p.Id).FirstAsync());
        var agencia = await Db(mundo, db => db.Clientes.Where(c => c.Id == socio).Select(c => c.SucursalId).SingleAsync());
        var ahorroProducto = await Send(mundo, new CrearProductoAhorro("Ahorro integrado", "Vista", 0m, mundo.Usuario, RetieneImpuesto: false, NombreCorto: "F110")); Exitoso(ahorroProducto, "Producto de ahorro");
        var aporteProducto = await Send(mundo, new CrearProductoAporte("Aporte integrado", 10m, mundo.Usuario)); Exitoso(aporteProducto, "Producto de aporte");
        var creditoProducto = await Send(mundo, new CrearProductoCredito("Crédito integrado", 12m, 100m, 5000m, 24, mundo.Usuario, DevengaInteres: true)); Exitoso(creditoProducto, "Producto de crédito");
        var ahorro = await Send(mundo, new AbrirCuentaAhorro(socio, ahorroProducto.Valor, mundo.Usuario, 100m, medio, turno)); Exitoso(ahorro, "Apertura con depósito");
        var aislado = await Send(mundo, new AbrirCuentaAhorro(otro, ahorroProducto.Valor, mundo.Usuario)); Exitoso(aislado, "Cuenta de control");
        var aporte = await Send(mundo, new AbrirCuentaAporte(socio, aporteProducto.Valor, mundo.Usuario)); Exitoso(aporte, "Apertura de aporte");
        Exitoso(await Send(mundo, new ComprarCertificados(aporte.Valor, 2, medio, mundo.Usuario, turno)), "Compra de certificados");
        var credito = await Send(mundo, new SolicitarCredito(socio, creditoProducto.Valor, 100m, 6, mundo.Usuario)); Exitoso(credito, "Solicitud de crédito");
        Exitoso(await Send(mundo, new RegistrarVerificacionBuro(credito.Valor, "Revisión integrada", 720, null, 650, mundo.Usuario)), "Buró");
        Exitoso(await Send(mundo, new AprobarCredito(credito.Valor, mundo.Usuario)), "Aprobación");
        Exitoso(await Send(mundo, new DesembolsarCredito(credito.Valor, medio, mundo.Usuario, turno)), "Desembolso");
        using var scope = mundo.Boot.Services.CreateScope(); var services = scope.ServiceProvider; var nav = services.GetRequiredService<NavigationStore>();
        async Task Confirmar(ViewModelBase vm) => await ContabilidadFase8Datos.Confirmar(Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel), () => vm.Ocupado);
        var cobro = services.GetRequiredService<CreditoCobranzaViewModel>(); cobro.Inicializar(new(credito.Valor)); await cobro.CargaActual;
        cobro.MontoCobro = 10m; await cobro.ConfirmarCobroCommand.ExecuteAsync(null); await Confirmar(cobro); Assert.True(cobro.DatosReciboDisponibles);
        var cuentaAporte = (await Send(mundo, new ListarCuentasAporte(socio))).Valor.Single();
        var mantenimiento = services.GetRequiredService<AporteMantenimientoViewModel>(); mantenimiento.Inicializar(new(cuentaAporte.NumeroCuenta, socio)); await mantenimiento.CargaActual;
        mantenimiento.Ejercicio = 2025; mantenimiento.MontoTotalExcedentes = 5m;
        await mantenimiento.DistribuirExcedentesCommand.ExecuteAsync(null); await Confirmar(mantenimiento);
        mantenimiento.PrepararPagoEnAhorroCommand.Execute(Assert.Single(mantenimiento.CuentasConExcedente)); await mantenimiento.CargaActual;
        mantenimiento.CuentaAhorroDividendoSeleccionada = mantenimiento.CuentasAhorroParaDividendo.Single(c => c.Id == ahorro.Valor);
        await mantenimiento.PagarDividendoEnAhorroCommand.ExecuteAsync(null); await Confirmar(mantenimiento);
        Assert.Equal(105m, mantenimiento.UltimoAhorroAcreditado!.Saldo);
        Assert.Equal(0m, mantenimiento.Cuenta!.ExcedentePorPagar);
        FijarFecha(mundo, inicio.AddDays(1));
        var procesos = services.GetRequiredService<ConfiguracionCatalogosViewModel>(); await procesos.CargaActual;
        procesos.EjecutarCierreCommand.Execute(null); await Confirmar(procesos); Assert.Null(procesos.ErrorCierre);
        await procesos.AbrirHistorialProcesoCommand.ExecuteAsync(procesos.Tablero.Elementos.Single(p => p.Nombre == "CIERRE-DIARIO"));
        Assert.Equal("Ok", Assert.Single(procesos.Historial.Elementos).Estado);
        var pendientes = await Send(mundo, new ListarPendientes(agencia)); Exitoso(pendientes, "Avisos de la agencia");
        var aviso = Assert.Single(pendientes.Valor, a => a.Tipo == "TurnoSinCerrar" && a.ReferenciaId == turno); Assert.Equal(agencia, aviso.SucursalId);
        var destino = await new ResolvedorDestinoNotificacion(services.GetRequiredService<IMediator>(), services.GetRequiredService<SesionActual>().Tiene).ResolverAsync(aviso, default);
        Assert.True(destino.EsExitoso);
        var caja = await Send(mundo, new ObtenerTurnoDelOperador()); Exitoso(caja, "Caja consolidada");
        Assert.Equal(turno, caja.Valor!.Id); Assert.Equal(1030m, caja.Valor.SaldoSistema); Assert.Equal(mundo.Usuario, caja.Valor.OperadorUsuario);
        var cuentas = await Send(mundo, new ListarCuentasAhorro(socio)); Exitoso(cuentas, "Ahorro consolidado"); Assert.Equal(105m, Assert.Single(cuentas.Valor).Saldo);
        var control = await Db(mundo, db => db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == aislado.Valor)); Assert.Equal(0m, control.Saldo); Assert.Empty(control.Movimientos);
        var asientos = await Db(mundo, db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync());
        Assert.True(asientos.Count >= 6); Assert.All(asientos, a => { Assert.True(a.EstaBalanceado); Assert.Equal(agencia, a.SucursalId); });
        var diario = await Send(mundo, new ConsultarLibroDiario(inicio, inicio.AddDays(1))); Exitoso(diario, "Diario integrado"); Assert.NotEmpty(diario.Valor);
        var balance = await Send(mundo, new ConsultarBalanceComprobacion(inicio.Year, inicio.Month)); Exitoso(balance, "Balance integrado"); Assert.NotEmpty(balance.Valor);
        procesos.Desactivar(); mantenimiento.Desactivar(); cobro.Desactivar();
    }
}
