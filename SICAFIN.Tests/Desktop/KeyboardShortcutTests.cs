using Avalonia.Input;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
namespace SICAFIN.Tests.Desktop;
public sealed class KeyboardShortcutTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Lectura_DistingueArchivoAusenteDeJsonCorrupto(bool corrupto)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var logger = Substitute.For<ILogger<KeyboardShortcutService>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        try
        {
            if (corrupto) File.WriteAllText(path, "{json corrupto");
            var servicio = new KeyboardShortcutService(path, logger);
            Assert.Equal(KeyboardShortcutService.Defaults["Search"], servicio.Bindings["Search"]);
            var registros = logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == "Log").ToArray();
            if (corrupto)
            {
                var registro = Assert.Single(registros);
                Assert.Equal(LogLevel.Warning, registro.GetArguments()[0]);
                Assert.IsType<System.Text.Json.JsonException>(registro.GetArguments()[3]);
            }
            else Assert.Empty(registros);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void DuplicadosYTeclasDeEdicion_NoSeGuardan()
    {
        var values=new Dictionary<string,string>(KeyboardShortcutService.Defaults);
        values["Socios"]=values["Search"];
        Assert.NotNull(KeyboardShortcutService.Validate(values));
        foreach(var reserved in new[]{"Enter","Tab","Escape","Ctrl+C","Alt+F4","Ctrl+Shift+Z","Win+S"})
        {
            values=new(KeyboardShortcutService.Defaults) { ["Search"]=reserved };
            Assert.NotNull(KeyboardShortcutService.Validate(values));
        }
    }
    [Fact]
    public void Preferencias_SeGuardanYSeAplicanAlReiniciar()
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try
        {
            var values=new Dictionary<string,string>(KeyboardShortcutService.Defaults) { ["Search"]="Ctrl+Shift+B" };
            Assert.Null(new KeyboardShortcutService(path).Save(values,true));
            var reloaded=new KeyboardShortcutService(path);
            Assert.True(reloaded.EnterAdvances);
            Assert.Equal(KeyGesture.Parse("Ctrl+Shift+B").ToString(),reloaded.Bindings["Search"]);
            Assert.Equal("Search",reloaded.Match(new KeyEventArgs {Key=Key.B,KeyModifiers=KeyModifiers.Control|KeyModifiers.Shift}));
            Assert.Null(reloaded.Match(new KeyEventArgs {Key=Key.B}));
            File.WriteAllText(path,"{bad json");
            Assert.False(new KeyboardShortcutService(path).EnterAdvances);
        }
        finally { File.Delete(path); File.Delete(path+".tmp"); }
    }
    [Fact]
    public void FalloAlGuardar_NoCambiaLasPreferenciasActivas()
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());Directory.CreateDirectory(path);
        try
        {
            var service=new KeyboardShortcutService(path);
            Assert.NotNull(service.Save(KeyboardShortcutService.Defaults,true));
            Assert.False(service.EnterAdvances);
        }
        finally { Directory.Delete(path);File.Delete(path+".tmp"); }
    }
    [Fact]
    public void Captura_EscapeCancelaYRestaurarNoGuardaHastaConfirmar()
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try
        {
            using var nav=new NavigationStore();var service=new KeyboardShortcutService(path);
            var vm=new KeyboardShortcutsDialogViewModel(nav,service);
            var item=vm.Items[0];var before=item.Gesture;
            vm.RecordCommand.Execute(item);vm.Capture(Key.Escape,KeyModifiers.None);
            Assert.Null(vm.RecordingItem);Assert.Equal(before,item.Gesture);
            vm.RecordCommand.Execute(item);vm.Capture(Key.B,KeyModifiers.Control|KeyModifiers.Shift);
            vm.EnterAdvances=true;vm.SaveCommand.Execute(null);
            Assert.True(service.EnterAdvances);
            vm.RestoreCommand.Execute(null);
            Assert.True(service.EnterAdvances);
            vm.SaveCommand.Execute(null);
            Assert.False(service.EnterAdvances);
        }
        finally {File.Delete(path);File.Delete(path+".tmp");}
    }
}
