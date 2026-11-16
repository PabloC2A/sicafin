using System.ComponentModel;
using Avalonia.Platform.Storage;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Common;
using SICAFIN.Tests.Desktop.ViewModels;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop;

public sealed class ServiciosCalidadFase13Tests : IDisposable
{
    private readonly string carpeta = CarpetasPrueba.NuevoCaso("servicios-desktop-fase13");

    [Theory]
    [InlineData("pdf", true)] [InlineData("pdf", false)]
    [InlineData("xlsx", true)] [InlineData("xlsx", false)]
    public async Task Reporte_GuardaBytesAntesDeSolicitarApertura_YConservaRutaSinVisor(string extension, bool visor)
    {
        byte[] bytes = extension == "pdf" ? "%PDF-1.7 reporte"u8.ToArray() : [0x50, 0x4B, 0x03, 0x04, 42];
        var aperturas = 0;
        var servicio = new ExportadorReportes(() => carpeta, ruta =>
        {
            Assert.Equal(bytes, File.ReadAllBytes(ruta));
            aperturas++;
            return Task.FromResult(visor);
        });
        var guardada = await servicio.GuardarYAbrirAsync(bytes, "balance." + extension, default);
        Assert.Equal(Path.Combine(carpeta, "balance." + extension), guardada);
        Assert.Equal(1, aperturas);
        Assert.Empty(Directory.GetFiles(carpeta, "*.tmp"));
    }

    [Fact]
    public async Task Reporte_VisorNoAsociado_ConservaArchivoYDevuelveRuta()
    {
        var servicio = new ExportadorReportes(() => carpeta, _ => throw new Win32Exception("Sin visor"));
        var ruta = await servicio.GuardarYAbrirAsync("%PDF-1.7"u8.ToArray(), "libro.pdf", default);
        Assert.True(File.Exists(ruta));
    }

    [Theory]
    [InlineData("../fuera.pdf", "%PDF-1.7")]
    [InlineData("reporte.txt", "%PDF-1.7")]
    [InlineData("reporte.pdf", "PK archivo")]
    [InlineData("reporte.xlsx", "%PDF-1.7")]
    [InlineData("reporte.pdf", "")]
    public async Task Reporte_Invalido_NoEscribeNiConsultaDestinoNiAbre(string nombre, string contenido)
    {
        var servicio = new ExportadorReportes(() => throw new Xunit.Sdk.XunitException("No debe consultar destino"),
            _ => throw new Xunit.Sdk.XunitException("No debe abrir"));
        var error = await Record.ExceptionAsync(() => servicio.GuardarYAbrirAsync(System.Text.Encoding.UTF8.GetBytes(contenido), nombre, default));
        Assert.True(error is ArgumentException or InvalidDataException, error?.ToString());
        Assert.Empty(Directory.GetFiles(carpeta));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Reporte_CanceladoAntesDeEscribir_NoDejaArchivosNiAbre(bool cancelarAlResolverCarpeta)
    {
        using var cancelacion = new CancellationTokenSource();
        if (!cancelarAlResolverCarpeta) cancelacion.Cancel();
        var servicio = new ExportadorReportes(() => { cancelacion.Cancel(); return carpeta; },
            _ => throw new Xunit.Sdk.XunitException("No debe abrir"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => servicio.GuardarYAbrirAsync("%PDF-1.7"u8.ToArray(), "libro.pdf", cancelacion.Token));
        Assert.Empty(Directory.GetFiles(carpeta));
    }

    [Fact]
    public async Task Reporte_NombreExistente_NoSobrescribeNiAbre_YLimpiaSuTemporal()
    {
        var ruta = Path.Combine(carpeta, "libro.pdf");
        await File.WriteAllTextAsync(ruta, "reporte anterior");
        var servicio = new ExportadorReportes(() => carpeta, _ => throw new Xunit.Sdk.XunitException("No debe abrir"));
        await Assert.ThrowsAsync<IOException>(() => servicio.GuardarYAbrirAsync("%PDF-1.7"u8.ToArray(), "libro.pdf", default));
        Assert.Equal("reporte anterior", await File.ReadAllTextAsync(ruta));
        Assert.Single(Directory.GetFiles(carpeta));
    }

    [Theory]
    [InlineData("apariencia")] [InlineData("atajos")] [InlineData("guia")]
    public void Preferencias_FalloAlReemplazar_NoDejaTemporales_YRespetaPoliticaEnMemoria(string tipo)
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var usuario = Guid.NewGuid();
            var ruta = Path.Combine(carpeta, tipo == "guia" ? usuario.ToString("N") + ".json" : "preferencia.json");
            Directory.CreateDirectory(ruta);
            var ajeno = ruta + ".ajeno.tmp";
            File.WriteAllText(ajeno, "otra escritura");
            if (tipo == "apariencia")
            {
                using var s = new ServicioApariencia(ruta);
                Assert.NotNull(s.EstablecerModo(ModoApariencia.Dark));
                Assert.Equal(ModoApariencia.Dark, s.Modo);
            }
            else if (tipo == "atajos")
            {
                var s = new ServicioAtajosTeclado(ruta);
                Assert.NotNull(s.Guardar(ServicioAtajosTeclado.Predeterminados, true));
                Assert.False(s.EnterAvanza);
            }
            else
            {
                var s = new GuideProgressService(usuario, carpeta);
                s.Visit("principal", "caja");
                Assert.NotNull(s.Warning);
                Assert.Equal("caja", s.Get("principal")!.LastStep);
            }
            Assert.Equal(ajeno, Assert.Single(Directory.GetFiles(carpeta)));
            Assert.Equal("otra escritura", File.ReadAllText(ajeno));
        });
    }

    [Fact]
    public void Preferencias_ActualizacionesSucesivas_NoPierdenElUltimoValorNiDejanTemporales()
    {
        var ruta = Path.Combine(carpeta, "keyboard.json");
        var s = new ServicioAtajosTeclado(ruta);
        Assert.Null(s.Guardar(ServicioAtajosTeclado.Predeterminados, true));
        Assert.Null(s.Guardar(ServicioAtajosTeclado.Predeterminados, false));
        Assert.False(new ServicioAtajosTeclado(ruta).EnterAvanza);
        Assert.Single(Directory.GetFiles(carpeta));
        using var json = JsonDocument.Parse(File.ReadAllText(ruta));
        Assert.False(json.RootElement.GetProperty("EnterAdvances").GetBoolean());
    }

    [Fact]
    public void Apariencia_Dispuesta_NoReanudaObservadoresNiModificaPreferencia()
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var s = new ServicioApariencia(Path.Combine(carpeta, "appearance.json"));
            s.Dispose(); s.Dispose(); s.Aplicar();
            Assert.Throws<ObjectDisposedException>(() => s.EstablecerModo(ModoApariencia.System));
            Assert.Empty(Directory.GetFiles(carpeta));
        });
    }

    [Fact]
    public async Task Planificador_DisposeCancelaTambienRevisionManualPendiente_YNoReclamaProceso()
    {
        var procesos = Substitute.For<IProcesosProgramados>();
        var respuesta = new TaskCompletionSource<Resultado<IReadOnlyList<ProcesoProgramadoDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken recibido = default;
        procesos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns(call => { recibido = call.Arg<CancellationToken>(); return respuesta.Task; });
        var planificador = new PlanificadorProcesos(procesos, AhorroFase5Datos.Sesion(), NullLogger<PlanificadorProcesos>.Instance, Path.Combine(carpeta, "copia.db"));
        var revision = planificador.RevisarAsync(new DateTimeOffset(2026, 11, 15, 10, 0, 0, TimeSpan.Zero));
        planificador.Dispose(); planificador.Dispose();
        Assert.True(recibido.IsCancellationRequested);
        respuesta.SetResult(Resultado<IReadOnlyList<ProcesoProgramadoDto>>.Exitoso([new(Guid.NewGuid(), "BALANCE-DIARIO", null, "* * * * *", true, null, null, [])]));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => revision);
        await procesos.DidNotReceive().EjecutarAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        Assert.Empty(Directory.GetFileSystemEntries(carpeta));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => planificador.RevisarAsync(DateTimeOffset.Now));
    }

    [Theory]
    [InlineData("cancelar")] [InlineData("local")] [InlineData("remoto")]
    public async Task SelectorRespaldo_DistingueCancelacionYArchivoLocal_YLiberaTodosLosElementos(string seleccion)
    {
        var storage = Substitute.For<IStorageProvider>();
        var primero = Substitute.For<IStorageFile>();
        var adicional = Substitute.For<IStorageFile>();
        primero.Path.Returns(seleccion == "remoto" ? new Uri("https://storage.invalid/respaldo.db") : new Uri("file:///C:/respaldos/respaldo.db"));
        storage.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>()).Returns(Task.FromResult<IReadOnlyList<IStorageFile>>(seleccion == "cancelar" ? [] : [primero, adicional]));
        if (seleccion == "remoto")
            await Assert.ThrowsAsync<NotSupportedException>(() => SelectorRespaldo.SeleccionarAsync(storage));
        else
        {
            var ruta = await SelectorRespaldo.SeleccionarAsync(storage);
            if (seleccion == "cancelar") Assert.Null(ruta);
            else Assert.Equal(Path.GetFullPath("C:/respaldos/respaldo.db"), ruta);
        }
        await storage.Received(1).OpenFilePickerAsync(Arg.Is<FilePickerOpenOptions>(o => !o.AllowMultiple && o.FileTypeFilter![0].Patterns!.Contains("*.db")));
        if (seleccion != "cancelar") { primero.Received(1).Dispose(); adicional.Received(1).Dispose(); }
    }

    public void Dispose() => CarpetasPrueba.Liberar(carpeta);
}
