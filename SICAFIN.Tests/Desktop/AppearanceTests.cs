using NSubstitute;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Tests.Desktop;

public sealed class AppearanceTests
{
    [Theory]
    [InlineData(false, Avalonia.Platform.PlatformThemeVariant.Light, false)]
    [InlineData(true, Avalonia.Platform.PlatformThemeVariant.Dark, true)]
    [InlineData(null, Avalonia.Platform.PlatformThemeVariant.Dark, false)]
    [InlineData(null, Avalonia.Platform.PlatformThemeVariant.Light, true)]
    public void Sistema_UsaTemaDeAplicacionesYRecurrenciaDePlataforma(bool? appsLight, Avalonia.Platform.PlatformThemeVariant platform, bool expectedLight)
    {
        Assert.Equal(expectedLight ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark,
            AppearanceService.ResolveSystemTheme(appsLight, platform));
    }
    [Theory]
    [InlineData(AppearanceMode.Light)]
    [InlineData(AppearanceMode.Dark)]
    [InlineData(AppearanceMode.System)]
    public void Preferencia_SeConservaAlCrearOtraInstancia(AppearanceMode mode)
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var directory = Path.Combine(Path.GetTempPath(), "sicafin-appearance-test-" + Guid.NewGuid().ToString("N"));
            var path = Path.Combine(directory, "appearance.json");
            try
            {
                using var service = new AppearanceService(path);
                Assert.Null(service.SetMode(mode));
                Assert.Equal(mode, new AppearanceService(path).Mode);
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }

        });
    }

    [Fact]
    public void Preferencia_Danada_UsaClaroSinFallar()
    {
        var path = Path.Combine(Path.GetTempPath(), "sicafin-appearance-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, "{invalid json");
            Assert.Equal(AppearanceMode.Light, new AppearanceService(path).Mode);
            File.WriteAllText(path, "{\"Mode\":\"99\"}");
            Assert.Equal(AppearanceMode.Light, new AppearanceService(path).Mode);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SinPermisoDeGuardar_ConservaTemaElegidoYAvisa()
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var path = Path.Combine(Path.GetTempPath(), "sicafin-appearance-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path); // Un directorio no puede sustituirse por el archivo de preferencias.
            try
            {
                using var service = new AppearanceService(path);
                Assert.NotNull(service.SetMode(AppearanceMode.Dark));
                Assert.Equal(AppearanceMode.Dark, service.Mode);
            }
            finally { Directory.Delete(path); File.Delete(path + ".tmp"); }

        });
    }

    [Fact]
    public void Dialogo_NoAplicaOpcionesDesmarcadasYCierraModal()
    {
        using var navigation = new NavigationStore();
        var service = Substitute.For<IAppearanceService>();
        service.Mode.Returns(AppearanceMode.Light);
        var dialog = new AppearanceDialogViewModel(navigation, service);
        navigation.ShowModal(dialog);
        dialog.IsDark = false;
        service.DidNotReceive().SetMode(Arg.Any<AppearanceMode>());
        dialog.IsDark = true;
        service.Received(1).SetMode(AppearanceMode.Dark);
        dialog.CloseCommand.Execute(null);
        Assert.False(navigation.IsModalOpen);
    }
}
