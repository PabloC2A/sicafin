using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;
using Xunit;

namespace SICAFIN.Pruebas.Escritorio;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "OLA3")]
public sealed class RemediacionOla3PantallasEscritorioPruebas
{
    [Fact]
    public async Task T1_PantallaComiteYDesembolso_ExponeAutorizacionExternaYValidaEntradasEnHeadless()
    {
        await SesionAvalonia.EjecutarAsync(async () =>
        {
            using var handler = new HttpClientHandler();
            using var canal = new CanalServicio(
                handler,
                new OpcionesCanalServicio
                {
                    DireccionServidor = "https://127.0.0.1:5443",
                    HuellaSpkiCaSha256 = new string('a', 64),
                });
            using var vm = new PantallaComiteYDesembolsoViewModel(canal);
            var vista = new PantallaComiteYDesembolso { DataContext = vm };

            Assert.NotNull(vista);
            Assert.NotEmpty(vm.AutorizacionesExternasDisponibles);
            Assert.True(vm.AprobadaAutorizacionExterna);

            // Sin UUIDs válidos, el comando de resolución por autorización externa avisa error sin lanzar excepción.
            vm.SolicitudComiteId = string.Empty;
            vm.AutorizacionExternaId = string.Empty;
            await vm.ResolverConAutorizacionExternaCommand.ExecuteAsync(null);
            Assert.Contains("autorización externa", vm.Mensaje, StringComparison.OrdinalIgnoreCase);

            // Seleccionar una opción del selector propaga AutorizacionExternaId.
            var autId = Guid.CreateVersion7().ToString("D");
            vm.AutorizacionExternaSeleccionada = new PantallaComiteYDesembolsoViewModel.OpcionAutorizacionExterna(autId, "Acta 001");
            Assert.Equal(autId, vm.AutorizacionExternaId);
        });
    }
}
