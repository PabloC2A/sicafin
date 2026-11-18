using NSubstitute;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop;

public sealed class AparienciaTests
{
    [Theory]
    [InlineData(false, Avalonia.Platform.PlatformThemeVariant.Light, false)]
    [InlineData(true, Avalonia.Platform.PlatformThemeVariant.Dark, true)]
    [InlineData(null, Avalonia.Platform.PlatformThemeVariant.Dark, false)]
    [InlineData(null, Avalonia.Platform.PlatformThemeVariant.Light, true)]
    public void Sistema_UsaTemaDeAplicacionesYRecurrenciaDePlataforma(bool? appsLight, Avalonia.Platform.PlatformThemeVariant platform, bool expectedLight)
    {
        Assert.Equal(expectedLight ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark,
            ServicioApariencia.ResolverTemaSistema(appsLight, platform));
    }
    [Theory]
    [InlineData(ModoApariencia.Light)]
    [InlineData(ModoApariencia.Dark)]
    [InlineData(ModoApariencia.System)]
    public void Preferencia_SeConservaAlCrearOtraInstancia(ModoApariencia modo)
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var app = Avalonia.Application.Current;
            var temaOriginal = app?.RequestedThemeVariant;
            var directory = Path.Combine(CarpetasPrueba.Raiz, "sicafin-appearance-test-" + Guid.NewGuid().ToString("N"));
            var path = Path.Combine(directory, "appearance.json");
            try
            {
                using var service = new ServicioApariencia(path);
                Assert.Null(service.EstablecerModo(modo));
                Assert.Equal(modo, new ServicioApariencia(path).Modo);
            }
            finally
            {
                if (app is not null) app.RequestedThemeVariant = temaOriginal;
                if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
            }

        });
    }

    [Fact]
    public void Preferencia_Danada_UsaClaroSinFallar()
    {
        var path = Path.Combine(CarpetasPrueba.Raiz, "sicafin-appearance-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, "{invalid json");
            Assert.Equal(ModoApariencia.Light, new ServicioApariencia(path).Modo);
            File.WriteAllText(path, "{\"Mode\":\"99\"}");
            Assert.Equal(ModoApariencia.Light, new ServicioApariencia(path).Modo);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SinPermisoDeGuardar_ConservaTemaElegidoYAvisa()
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var app = Avalonia.Application.Current;
            var temaOriginal = app?.RequestedThemeVariant;
            var path = Path.Combine(CarpetasPrueba.Raiz, "sicafin-appearance-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path); // Un directorio no puede sustituirse por el archivo de preferencias.
            try
            {
                using var service = new ServicioApariencia(path);
                Assert.NotNull(service.EstablecerModo(ModoApariencia.Dark));
                Assert.Equal(ModoApariencia.Dark, service.Modo);
            }
            finally
            {
                if (app is not null) app.RequestedThemeVariant = temaOriginal;
                Directory.Delete(path);
                File.Delete(path + ".tmp");
            }

        });
    }

    [Fact]
    public void Dialogo_NoAplicaOpcionesDesmarcadasYCierraModal()
    {
        using var navigation = new NavigationStore();
        var service = Substitute.For<IServicioApariencia>();
        service.Modo.Returns(ModoApariencia.Light);
        var dialog = new AparienciaDialogViewModel(navigation, service);
        navigation.ShowModal(dialog);
        dialog.EsOscuro = false;
        service.DidNotReceive().EstablecerModo(Arg.Any<ModoApariencia>());
        dialog.EsOscuro = true;
        service.Received(1).EstablecerModo(ModoApariencia.Dark);
        dialog.CerrarCommand.Execute(null);
        Assert.False(navigation.IsModalOpen);
    }
}
