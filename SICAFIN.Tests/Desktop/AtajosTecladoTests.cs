using Avalonia.Input;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop;
public sealed class AtajosTecladoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModificadorPrincipal_RespetaPlataformaYPreferenciasExistentes(bool mac)
    {
        var path = Path.Combine(CarpetasPrueba.Raiz, Guid.NewGuid() + ".json");
        try
        {
            var servicio = new ServicioAtajosTeclado(path, mac);
            var esperado = mac ? KeyModifiers.Meta : KeyModifiers.Control;
            Assert.Equal("Search", servicio.Resolver(new KeyEventArgs { Key = Key.K, KeyModifiers = esperado }));
            Assert.Null(servicio.Resolver(new KeyEventArgs { Key = Key.K, KeyModifiers = mac ? KeyModifiers.Control : KeyModifiers.Meta }));
            Assert.Contains(mac ? "Cmd" : "Ctrl", servicio.Mostrar(servicio.Atajos["Search"]), StringComparison.Ordinal);
            var valores = new Dictionary<string, string>(ServicioAtajosTeclado.Predeterminados) { ["Search"] = mac ? "Cmd+Shift+B" : "Ctrl+Shift+B" };
            Assert.Null(servicio.Guardar(valores, false));
            var recargado = new ServicioAtajosTeclado(path, mac);
            Assert.Equal("Search", recargado.Resolver(new KeyEventArgs { Key = Key.B, KeyModifiers = esperado | KeyModifiers.Shift }));
            if (mac)
            {
                valores["Socios"] = "Ctrl+Shift+B";
                Assert.NotNull(servicio.Guardar(valores, false));
                valores["Socios"] = "Cmd+Shift+C";
                Assert.NotNull(servicio.Guardar(valores, false));
            }
        }
        finally { File.Delete(path); File.Delete(path + ".tmp"); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Lectura_DistingueArchivoAusenteDeJsonCorrupto(bool corrupto)
    {
        var path = Path.Combine(CarpetasPrueba.Raiz, Guid.NewGuid() + ".json");
        var logger = Substitute.For<ILogger<ServicioAtajosTeclado>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        try
        {
            if (corrupto) File.WriteAllText(path, "{json corrupto");
            var servicio = new ServicioAtajosTeclado(path, logger);
            Assert.Equal(ServicioAtajosTeclado.Predeterminados["Search"], servicio.Atajos["Search"]);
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
    public void Mac_InterpretaPreferenciaCtrlExistenteComoCommand()
    {
        var path = Path.Combine(CarpetasPrueba.Raiz, Guid.NewGuid() + ".json");
        try
        {
            var anterior = new ServicioAtajosTeclado(path, false);
            var valores = new Dictionary<string, string>(ServicioAtajosTeclado.Predeterminados) { ["Search"] = "Ctrl+Shift+B" };
            Assert.Null(anterior.Guardar(valores, false));
            var mac = new ServicioAtajosTeclado(path, true);
            Assert.Equal("Search", mac.Resolver(new KeyEventArgs { Key = Key.B, KeyModifiers = KeyModifiers.Meta | KeyModifiers.Shift }));
            Assert.Contains("Cmd", mac.Mostrar(mac.Atajos["Search"]), StringComparison.Ordinal);
        }
        finally { File.Delete(path); File.Delete(path + ".tmp"); }
    }

    [Fact]
    public void DuplicadosYTeclasDeEdicion_NoSeGuardan()
    {
        var values=new Dictionary<string,string>(ServicioAtajosTeclado.Predeterminados);
        values["Socios"]=values["Search"];
        Assert.NotNull(ServicioAtajosTeclado.Validar(values));
        foreach(var reserved in new[]{"Enter","Tab","Escape","Ctrl+C","Alt+F4","Ctrl+Shift+Z","Win+S"})
        {
            values=new(ServicioAtajosTeclado.Predeterminados) { ["Search"]=reserved };
            Assert.NotNull(ServicioAtajosTeclado.Validar(values));
        }
    }
    [Fact]
    public void Preferencias_SeGuardanYSeAplicanAlReiniciar()
    {
        var path=Path.Combine(CarpetasPrueba.Raiz,Guid.NewGuid()+".json");
        try
        {
            var values=new Dictionary<string,string>(ServicioAtajosTeclado.Predeterminados) { ["Search"]="Ctrl+Shift+B" };
            Assert.Null(new ServicioAtajosTeclado(path).Guardar(values,true));
            var reloaded=new ServicioAtajosTeclado(path);
            Assert.True(reloaded.EnterAvanza);
            Assert.Equal(KeyGesture.Parse("Ctrl+Shift+B").ToString(),reloaded.Atajos["Search"]);
            Assert.Equal("Search",reloaded.Resolver(new KeyEventArgs {Key=Key.B,KeyModifiers=KeyModifiers.Control|KeyModifiers.Shift}));
            Assert.Null(reloaded.Resolver(new KeyEventArgs {Key=Key.B}));
            File.WriteAllText(path,"{bad json");
            Assert.False(new ServicioAtajosTeclado(path).EnterAvanza);
        }
        finally { File.Delete(path); File.Delete(path+".tmp"); }
    }
    [Fact]
    public void FalloAlGuardar_NoCambiaLasPreferenciasActivas()
    {
        var path=Path.Combine(CarpetasPrueba.Raiz,Guid.NewGuid().ToString());Directory.CreateDirectory(path);
        try
        {
            var service=new ServicioAtajosTeclado(path);
            Assert.NotNull(service.Guardar(ServicioAtajosTeclado.Predeterminados,true));
            Assert.False(service.EnterAvanza);
        }
        finally { Directory.Delete(path);File.Delete(path+".tmp"); }
    }
    [Fact]
    public void Captura_EscapeCancelaYRestaurarNoGuardaHastaConfirmar()
    {
        var path=Path.Combine(CarpetasPrueba.Raiz,Guid.NewGuid()+".json");
        try
        {
            using var nav=new NavigationStore();var service=new ServicioAtajosTeclado(path);
            var vm=new AtajosTecladoDialogViewModel(nav,service);
            var item=vm.Elementos[0];var before=item.Gesto;
            vm.CapturarCommand.Execute(item);vm.CapturarGesto(Key.Escape,KeyModifiers.None);
            Assert.Null(vm.ElementoEnCaptura);Assert.Equal(before,item.Gesto);
            vm.CapturarCommand.Execute(item);vm.CapturarGesto(Key.B,KeyModifiers.Control|KeyModifiers.Shift);
            vm.EnterAvanza=true;vm.GuardarCommand.Execute(null);
            Assert.True(service.EnterAvanza);
            vm.RestaurarCommand.Execute(null);
            Assert.True(service.EnterAvanza);
            vm.GuardarCommand.Execute(null);
            Assert.False(service.EnterAvanza);
        }
        finally {File.Delete(path);File.Delete(path+".tmp");}
    }
}
