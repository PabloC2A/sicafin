using CommunityToolkit.Mvvm.Input;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Reportes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ExportacionesCalidadFase13Tests
{
    private static readonly byte[] Contenido = "%PDF-1.7 bytes del generador"u8.ToArray();

    private static (IMediator, IServicioReportes) Dependencias()
    {
        var m = Substitute.For<IMediator>();
        m.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<LineaDiarioDto>>.Exitoso([ContabilidadCalidadFase11Datos.Linea()]));
        m.Send(Arg.Any<ConsultarBalanceComprobacion>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<BalanceLineaDto>>.Exitoso([new("1", "Activo", 125m, 0m, 125m, 0m)]));
        m.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([]));
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        var r = Substitute.For<IServicioReportes>();
        r.LibroDiarioPdf(default!, default!).ReturnsForAnyArgs(Contenido);
        r.LibroExcel(default!).ReturnsForAnyArgs(Contenido);
        r.BalancePdf(default!, default!).ReturnsForAnyArgs(Contenido);
        r.BalanceExcel(default!).ReturnsForAnyArgs(Contenido);
        r.CarteraVencidaPdf(default!, default!).ReturnsForAnyArgs(Contenido);
        r.TablaAmortizacionPdf(default!).ReturnsForAnyArgs(Contenido);
        return (m, r);
    }

    private static IAsyncRelayCommand Reporte(ReportesViewModel vm, string formato) => formato switch
    {
        "libro-pdf" => vm.GenerarLibroPdfCommand,
        "libro-excel" => vm.GenerarLibroExcelCommand,
        "balance-pdf" => vm.GenerarBalancePdfCommand,
        "balance-excel" => vm.GenerarBalanceExcelCommand,
        _ => vm.GenerarCarteraPdfCommand
    };

    [Theory]
    [InlineData("libro-pdf", ".pdf")] [InlineData("libro-excel", ".xlsx")]
    [InlineData("balance-pdf", ".pdf")] [InlineData("balance-excel", ".xlsx")]
    [InlineData("cartera-pdf", ".pdf")]
    public async Task Catalogo_EntregaBytesYExtensionAlExportadorInyectado_YPublicaRutaConfirmada(string formato, string extension)
    {
        var (m, r) = Dependencias(); using var nav = new NavigationStore();
        var exportador = Substitute.For<IExportadorReportes>();
        exportador.GuardarYAbrirAsync(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("C:/reportes/archivo" + extension);
        var vm = new ReportesViewModel(m, r, nav, FechaFija.Defecto, ContabilidadFase8Datos.Sesion(), exportador);
        await Reporte(vm, formato).ExecuteAsync(null);
        await exportador.Received(1).GuardarYAbrirAsync(Contenido, Arg.Is<string>(n => n.EndsWith(extension, StringComparison.Ordinal)), Arg.Any<CancellationToken>());
        Assert.Contains("C:/reportes/archivo" + extension, nav.MensajeNotificacion, StringComparison.Ordinal);
        Assert.Null(vm.ErrorGeneracion);
        Assert.False(vm.IsBusy);
    }

    private static async Task<(ViewModelBase, IAsyncRelayCommand)> Pantalla(string pantalla, IMediator m, IServicioReportes r, NavigationStore nav, SesionActual sesion, IExportadorReportes exportador)
    {
        switch (pantalla)
        {
            case "balance":
                var balance = new BalanceViewModel(m, sesion, r, nav, FechaFija.Defecto, exportador);
                await balance.CargaActual;
                return (balance, balance.ExportarExcelCommand);
            case "diario":
                var diario = new LibroDiarioViewModel(m, sesion, r, nav, FechaFija.Defecto, exportador);
                await diario.CargaActual;
                return (diario, diario.ExportarPdfCommand);
            case "ficha":
                var ficha = new CreditoFichaViewModel(m, sesion, r, nav, Substitute.For<IDialogService>(), exportador) { Credito = CreditoFase7Datos.Credito("Activo") };
                return (ficha, ficha.ExportarTablaPdfCommand);
            case "cartera":
                var cartera = new CreditoCarteraViewModel(m, sesion, r, nav, exportador: exportador);
                await cartera.CargaActual;
                cartera.CarteraVencida.Add(new(Guid.NewGuid(), "CRE-01-000042", Guid.NewGuid(), 100m, 31, "31–60", 105m, "María Vera"));
                return (cartera, cartera.ExportarCarteraPdfCommand);
            default:
                var reportes = new ReportesViewModel(m, r, nav, FechaFija.Defecto, sesion, exportador);
                return (reportes, reportes.GenerarLibroPdfCommand);
        }
    }

    [Theory]
    [InlineData("balance", false)] [InlineData("balance", true)]
    [InlineData("diario", false)] [InlineData("diario", true)]
    [InlineData("ficha", false)] [InlineData("ficha", true)]
    [InlineData("cartera", false)] [InlineData("cartera", true)]
    [InlineData("reportes", false)] [InlineData("reportes", true)]
    public async Task Pantalla_RespuestaOErrorDelGuardadoAnterior_NoNotificaEnNuevaSesion(string pantalla, bool excepcion)
    {
        var (m, r) = Dependencias(); using var nav = new NavigationStore(); var sesion = ContabilidadFase8Datos.Sesion();
        var exportador = Substitute.For<IExportadorReportes>();
        var pendiente = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        exportador.GuardarYAbrirAsync(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var (vm, comando) = await Pantalla(pantalla, m, r, nav, sesion, exportador);
        Assert.True(comando.CanExecute(null));
        var operacion = comando.ExecuteAsync(null);
        await exportador.Received(1).GuardarYAbrirAsync(Contenido, Arg.Any<string>(), Arg.Any<CancellationToken>());
        sesion.Iniciar(sesion.Sesion! with { });
        if (excepcion) pendiente.SetException(new IOException("Error técnico anterior")); else pendiente.SetResult("C:/reportes/anterior.pdf");
        await operacion;
        Assert.False(nav.HayNotificacionAbierta);
        Assert.False(vm.IsBusy);
    }

    [Theory]
    [InlineData("balance")] [InlineData("diario")] [InlineData("ficha")] [InlineData("cartera")] [InlineData("reportes")]
    public async Task Pantalla_DesactivadaCancelaGuardado_YNoPublicaExitoAlReactivarse(string pantalla)
    {
        var (m, r) = Dependencias(); using var nav = new NavigationStore();
        var exportador = Substitute.For<IExportadorReportes>();
        var pendiente = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        exportador.GuardarYAbrirAsync(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call => { token = call.Arg<CancellationToken>(); return pendiente.Task; });
        var (vm, comando) = await Pantalla(pantalla, m, r, nav, ContabilidadFase8Datos.Sesion(), exportador);
        var operacion = comando.ExecuteAsync(null);
        Assert.True(token.CanBeCanceled);
        vm.Desactivar(); vm.Activar();
        Assert.True(token.IsCancellationRequested);
        pendiente.SetCanceled(token);
        await operacion;
        Assert.False(nav.HayNotificacionAbierta);
        Assert.False(vm.IsBusy);
    }
}
