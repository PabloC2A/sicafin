using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Inicio;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Application.Reporting;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Desktop.ViewModels.Navigation;
using SICAFIN.Desktop.ViewModels.Reportes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class InicioShellCalidadFase12Datos
{
    public static MainShellViewModel Shell(IMediator m, NavigationStore nav, SesionActual sesion)
    {
        var home = new InicioViewModel(InicioFinancieroViewModelTests.Mediador(), nav, FechaFija.Defecto, sesion);
        var factory = Substitute.For<IViewModelFactory>(); factory.Crear<InicioViewModel>().Returns(home);
        m.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([ContabilidadFase8Datos.Agencia()]));
        m.Send(Arg.Any<ListarPendientes>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<NotificacionDto>>.Exitoso([]));
        return new(nav, m, sesion, factory, FechaFija.Defecto);
    }
    public static NotificacionDto Aviso() => new(Guid.NewGuid(), "CuotaVencida", "Cuota pendiente de pago", new(2026, 11, 15), Guid.NewGuid());
}

public sealed class InicioShellCalidadFase12Tests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Inicio_ResumenDeOtraSesionNoPublicaDatosNiError(bool excepcion)
    {
        var m = InicioFinancieroViewModelTests.Mediador(); using var nav = new NavigationStore(); var s = InicioFinancieroViewModelTests.SesionCompleta();
        var pendiente = new TaskCompletionSource<Resultado<ResumenInicioDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ObtenerResumenInicio>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new InicioViewModel(m, nav, FechaFija.Defecto, s); s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("resumen anterior")); else pendiente.SetResult(Resultado<ResumenInicioDto>.Exitoso(InicioFinancieroViewModelTests.Foto()));
        await vm.CargaActual; Assert.Equal("—", vm.Complementarios.AhorroTotal); Assert.Empty(vm.Complementarios.MayoresAhorros); Assert.Null(vm.ErrorConsulta); Assert.False(nav.HayNotificacionAbierta);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Inicio_PadronDeOtraSesionNoPublicaTotalesNiError(bool excepcion)
    {
        var m = InicioFinancieroViewModelTests.Mediador(); using var nav = new NavigationStore(); var s = InicioFinancieroViewModelTests.SesionCompleta();
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<GrupoSociosInicioDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ObtenerAltasSociosInicio>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new InicioViewModel(m, nav, FechaFija.Defecto, s); s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("padrón anterior")); else pendiente.SetResult(Resultado<IReadOnlyList<GrupoSociosInicioDto>>.Exitoso([new(new DateOnly(2026, 1, 5), SICAFIN.Domain.Clientes.EstadoCliente.Activo, 1)]));
        await vm.CargaActual; Assert.Equal("0", vm.SociosActivos); Assert.Null(vm.ErrorConsulta); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData("libro-pdf", false)] [InlineData("libro-pdf", true)]
    [InlineData("libro-excel", false)] [InlineData("libro-excel", true)]
    [InlineData("balance-pdf", false)] [InlineData("balance-pdf", true)]
    [InlineData("balance-excel", false)] [InlineData("balance-excel", true)]
    [InlineData("cartera", false)] [InlineData("cartera", true)]
    public async Task Reporte_DeOtraSesionNoRenderizaNiGuardaNiNotifica(string tipo, bool excepcion)
    {
        var m = Substitute.For<IMediator>(); var reportes = Substitute.For<IServicioReportes>(); using var nav = new NavigationStore(); var s = ReportesViewModelTests.SesionConReportes();
        var libro = new TaskCompletionSource<Resultado<IReadOnlyList<LineaDiarioDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var balance = new TaskCompletionSource<Resultado<IReadOnlyList<BalanceLineaDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cartera = new TaskCompletionSource<Resultado<IReadOnlyList<FilaCarteraDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>()).Returns(libro.Task);
        m.Send(Arg.Any<ConsultarBalanceComprobacion>(), Arg.Any<CancellationToken>()).Returns(balance.Task);
        m.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>()).Returns(cartera.Task);
        var vm = new ReportesViewModel(m, reportes, nav, FechaFija.Defecto, s);
        var generacion = tipo switch { "libro-pdf" => vm.GenerarLibroPdfCommand.ExecuteAsync(null), "libro-excel" => vm.GenerarLibroExcelCommand.ExecuteAsync(null), "balance-pdf" => vm.GenerarBalancePdfCommand.ExecuteAsync(null), "balance-excel" => vm.GenerarBalanceExcelCommand.ExecuteAsync(null), _ => vm.GenerarCarteraPdfCommand.ExecuteAsync(null) };
        s.Iniciar(s.Sesion! with { });
        if (tipo.StartsWith("libro", StringComparison.Ordinal))
        { if (excepcion) libro.SetException(new InvalidOperationException("libro anterior")); else libro.SetResult(Resultado<IReadOnlyList<LineaDiarioDto>>.Exitoso([ContabilidadCalidadFase11Datos.Linea()])); }
        else if (tipo.StartsWith("balance", StringComparison.Ordinal))
        { if (excepcion) balance.SetException(new InvalidOperationException("balance anterior")); else balance.SetResult(Resultado<IReadOnlyList<BalanceLineaDto>>.Exitoso([new("1", "Activo", 1m, 0m, 1m, 0m)])); }
        else
        { if (excepcion) cartera.SetException(new InvalidOperationException("cartera anterior")); else cartera.SetResult(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso([new(Guid.NewGuid(), "CRE-01-000042", Guid.NewGuid(), 100m, 31, "31–60", 105m)])); }
        await generacion; Assert.Empty(reportes.ReceivedCalls()); Assert.Null(vm.ErrorGeneracion); Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task Reportes_NoEjecutanDosGeneracionesDistintasAlMismoTiempo()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<LineaDiarioDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new ReportesViewModel(m, Substitute.For<IServicioReportes>(), nav, FechaFija.Defecto, ReportesViewModelTests.SesionConReportes());
        var primera = vm.GenerarLibroPdfCommand.ExecuteAsync(null); await vm.GenerarBalanceExcelCommand.ExecuteAsync(null);
        pendiente.SetResult(Resultado<IReadOnlyList<LineaDiarioDto>>.Fallido(DomainError.Invalid("Sin conexión"))); await primera;
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is ConsultarBalanceComprobacion);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Bandeja_ConsultaDeOtraSesionNoPublicaAvisosNiError(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = ContabilidadFase8Datos.Sesion(); using var shell = InicioShellCalidadFase12Datos.Shell(m, nav, s);
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<NotificacionDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarPendientes>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var carga = shell.ActualizarNotificacionesCommand.ExecuteAsync(null); s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("avisos anteriores")); else pendiente.SetResult(Resultado<IReadOnlyList<NotificacionDto>>.Exitoso([InicioShellCalidadFase12Datos.Aviso()]));
        await carga; Assert.Empty(shell.Notificaciones); Assert.Equal(0, shell.CantidadNoLeidas); Assert.Empty(shell.ErrorNotificaciones); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task LecturaDeOtraSesionNoRetiraElAvisoNiNotifica(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = ContabilidadFase8Datos.Sesion(); using var shell = InicioShellCalidadFase12Datos.Shell(m, nav, s);
        var aviso = InicioShellCalidadFase12Datos.Aviso(); shell.Notificaciones.Add(aviso); shell.CantidadNoLeidas = 1;
        var pendiente = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<MarcarNotificacionLeida>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var lectura = shell.MarcarUnaLeidaCommand.ExecuteAsync(aviso); s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("lectura anterior")); else pendiente.SetResult(Resultado<Guid>.Exitoso(aviso.Id));
        await lectura; Assert.Equal(aviso, Assert.Single(shell.Notificaciones)); Assert.Equal(1, shell.CantidadNoLeidas); Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task LecturaEnCurso_NoReenviaElMismoAviso()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); using var shell = InicioShellCalidadFase12Datos.Shell(m, nav, ContabilidadFase8Datos.Sesion());
        var aviso = InicioShellCalidadFase12Datos.Aviso(); shell.Notificaciones.Add(aviso); shell.CantidadNoLeidas = 1;
        var pendiente = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<MarcarNotificacionLeida>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var primera = shell.MarcarUnaLeidaCommand.ExecuteAsync(aviso); Assert.True(shell.NotificacionesOcupadas);
        await shell.MarcarUnaLeidaCommand.ExecuteAsync(aviso); await shell.MarcarTodasLeidasCommand.ExecuteAsync(null);
        pendiente.SetResult(Resultado<Guid>.Exitoso(aviso.Id)); await primera;
        await m.Received(1).Send(Arg.Any<MarcarNotificacionLeida>(), Arg.Any<CancellationToken>());
        // Una invocación directa repetida cancela el token anterior del comando; no se confirma una lectura sin respuesta vigente.
        Assert.Equal(aviso, Assert.Single(shell.Notificaciones)); Assert.Equal(1, shell.CantidadNoLeidas); Assert.False(shell.NotificacionesOcupadas);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Resolver_NoConsultaLaSolicitudDesdeUnaRespuestaDeSesionAnterior(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); var s = ContabilidadFase8Datos.Sesion(); var pendiente = new TaskCompletionSource<Resultado<CreditoDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ObtenerCredito>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var resolver = new ResolvedorDestinoNotificacion(m, _ => true, s); var tarea = resolver.ResolverAsync(InicioShellCalidadFase12Datos.Aviso() with { Tipo = "CreditoPorAprobar" }, CancellationToken.None);
        s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("referencia anterior")); else pendiente.SetResult(Resultado<CreditoDto>.Fallido(new DomainError("NOT_FOUND", "No existe")));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tarea);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is ObtenerCreditoDeSolicitud);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task DesbloqueoTardio_NoAutenticaSobreOtraSesionOVida(bool cambiarSesion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = ContabilidadFase8Datos.Sesion(); using var shell = InicioShellCalidadFase12Datos.Shell(m, nav, s);
        var anterior = s.Sesion!; var pendiente = new TaskCompletionSource<Resultado<SesionDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<AutenticarUsuario>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        shell.SesionBloqueada = true; shell.ClaveDesbloqueo = "clave-sintetica"; var desbloqueo = shell.DesbloquearSesionCommand.ExecuteAsync(null);
        var vigente = anterior with { Nombres = "Camila Mendoza" };
        if (cambiarSesion) s.Iniciar(vigente); else shell.Dispose();
        pendiente.SetResult(Resultado<SesionDto>.Exitoso(anterior)); await desbloqueo;
        Assert.Same(cambiarSesion ? vigente : anterior, s.Sesion); Assert.Empty(shell.ClaveDesbloqueo); Assert.Empty(shell.ErrorDesbloqueo);
    }

    [Fact]
    public void PortadaInactiva_NoNavegaDesdeAccionesAntiguas()
    {
        using var nav = new NavigationStore(); var vm = new SociosLandingViewModel(nav); var destinos = new List<string>(); nav.NavegacionSolicitada += (ruta, _) => destinos.Add(ruta);
        vm.Desactivar(); vm.NavegarCommand.Execute("Socios"); vm.NavegarRutaCommand.Execute("Inicio"); Assert.Empty(destinos);
        vm.Activar(); vm.NavegarCommand.Execute("Socios"); Assert.Equal("Socios", Assert.Single(destinos)); Assert.Equal("Inicio › Socios", vm.Breadcrumb);
    }
    [Fact]
    public async Task LecturaIndividualEnCurso_NoSeDuplicaDesdeMarcarTodas()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); using var shell = InicioShellCalidadFase12Datos.Shell(m, nav, ContabilidadFase8Datos.Sesion());
        var aviso = InicioShellCalidadFase12Datos.Aviso(); shell.Notificaciones.Add(aviso); shell.CantidadNoLeidas = 1;
        var pendiente = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<MarcarNotificacionLeida>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var primera = shell.MarcarUnaLeidaCommand.ExecuteAsync(aviso); await shell.MarcarTodasLeidasCommand.ExecuteAsync(null);
        pendiente.SetResult(Resultado<Guid>.Exitoso(aviso.Id)); await primera;
        await m.Received(1).Send(Arg.Any<MarcarNotificacionLeida>(), Arg.Any<CancellationToken>());
        Assert.Empty(shell.Notificaciones); Assert.Equal(0, shell.CantidadNoLeidas); Assert.False(shell.NotificacionesOcupadas);
    }

}
