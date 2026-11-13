using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.E2E;

public sealed class AuxiliaresFase10Tests : E2EJourneyTest
{
    [Fact]
    public async Task ResumenAnualPersistidoSeConsultaPorAnioYUsuarioRestringidoNoPuedeLeerlo()
    {
        var mundo = await MundoLogueadoAsync("auxiliares-fase10");
        var id = await Send(mundo, new RegistrarResumenAnual(2025, "1.1.01.05.01", "01", "USD", 125m, 25m, mundo.Usuario)); Exitoso(id, "Registrar dato anual de prueba");
        using var scope = mundo.Boot.Services.CreateScope(); var vm = scope.ServiceProvider.GetRequiredService<ResumenesAnualesViewModel>(); await vm.CargaActual;
        Assert.True(vm.MostrarVacio); vm.Anio = 2025; await vm.ConsultarCommand.ExecuteAsync(null);
        var fila = Assert.Single(vm.Paginador.Elementos); Assert.Equal(id.Valor, fila.Id); Assert.Equal(100m, fila.SaldoCierre);
        vm.Busqueda = "01"; Assert.True(vm.MostrarResultados); vm.Busqueda = "EUR"; Assert.True(vm.MostrarVacio);
        vm.VolverCommand.Execute(null);
        var restringido = mundo.Sesion with { Permisos = [Permisos.ClientesConsultar] };
        var rechazo = await Send(mundo, new ListarResumenesAnuales(2025), restringido);
        Assert.False(rechazo.EsExitoso); Assert.Contains(rechazo.Errores, e => e.Codigo == "FORBIDDEN");
        vm.Desactivar();
    }
}
