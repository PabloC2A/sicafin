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

    [Fact]
    public async Task T2_PantallaRecaudacionCompuesta_RegistradaEnCatalogoYValidaReglasEnHeadless()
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

            var catalogo = new CatalogoPantallas(canal);
            Assert.Contains(catalogo.Pantallas, p => p is PantallaRecaudacionCompuestaViewModel);
            Assert.True(RegistroDescriptoresPantallas.EstaRegistrada(typeof(PantallaRecaudacionCompuestaViewModel)));

            using var vm = new PantallaRecaudacionCompuestaViewModel(canal);
            var vista = new PantallaRecaudacionCompuesta { DataContext = vm };
            Assert.NotNull(vista);

            // Agregar y quitar reglas de distribución de cuota compuesta.
            vm.TipoDestinoRegla = "AHORRO";
            vm.ModoRegla = "FIJO";
            vm.ValorReglaTexto = "30.00";
            vm.AgregarReglaCommand.Execute(null);
            Assert.Single(vm.ReglasPolitica);
            Assert.Equal(3000L, vm.ReglasPolitica[0].ValorFijoCentavos);

            vm.ModoRegla = "PORCENTAJE";
            vm.ValorReglaTexto = "25.50";
            vm.AgregarReglaCommand.Execute(null);
            Assert.Equal(2, vm.ReglasPolitica.Count);
            Assert.Equal(255_000L, vm.ReglasPolitica[1].PorcentajeMillonesimas);

            vm.ReglaSeleccionada = vm.ReglasPolitica[0];
            vm.QuitarReglaCommand.Execute(null);
            Assert.Single(vm.ReglasPolitica);

            // Validación sin UUIDs en recaudación compuesta no lanza excepción y muestra aviso.
            vm.PoliticaRecaudacionId = string.Empty;
            await vm.RegistrarRecaudacionCompuestaCommand.ExecuteAsync(null);
            Assert.Contains("válidos", vm.Mensaje, StringComparison.OrdinalIgnoreCase);

            // Selectores desplegables propagan los identificadores internos sin captura manual.
            var politicaId = Guid.CreateVersion7().ToString("D");
            var productoId = Guid.CreateVersion7().ToString("D");
            var fondoId = Guid.CreateVersion7().ToString("D");
            var tipoTxId = Guid.CreateVersion7().ToString("D");
            vm.PoliticaSeleccionada = new OpcionRecaudacionCatalogo(politicaId, "POL-01");
            vm.ProductoAportacionSeleccionado = new OpcionRecaudacionCatalogo(productoId, "AP-01");
            vm.FondoSeleccionado = new OpcionRecaudacionCatalogo(fondoId, "FND-01");
            vm.TipoTransaccionRecaudacionSeleccionado = new OpcionTipoTransaccionCatalogo(tipoTxId, "REC");
            Assert.Equal(politicaId, vm.PoliticaRecaudacionId);
            Assert.Equal(productoId, vm.ProductoAportacionId);
            Assert.Equal(fondoId, vm.FondoOperacionId);
            Assert.Equal(tipoTxId, vm.TipoTransaccionRecaudacionId);
        });
    }

    [Fact]
    public async Task T3_PantallaGestionDocumental_RegistradaEnCatalogoYValidaEntradasEnHeadless()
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

            var catalogo = new CatalogoPantallas(canal);
            Assert.Contains(catalogo.Pantallas, p => p is PantallaGestionDocumentalViewModel);
            Assert.True(RegistroDescriptoresPantallas.EstaRegistrada(typeof(PantallaGestionDocumentalViewModel)));

            using var vm = new PantallaGestionDocumentalViewModel(canal);
            var vista = new PantallaGestionDocumental { DataContext = vm };
            Assert.NotNull(vista);
            Assert.Contains(SICAFIN.Contratos.Comun.CatalogoPermisos.DocumentosConsultar, vm.Permisos);
            Assert.Contains(SICAFIN.Contratos.Comun.CatalogoPermisos.DocumentosAdjuntar, vm.Permisos);

            // Sin socio seleccionado o evidencia válida se informa el requisito específico.
            vm.EntidadIdConsulta = string.Empty;
            await vm.ListarExpedienteCommand.ExecuteAsync(null);
            Assert.Equal("Seleccione un socio en el buscador para consultar su expediente.", vm.Mensaje);

            vm.EntidadTipoRegistro = "SOCIO";
            vm.ArchivoIdRegistro = string.Empty;
            await vm.RegistrarDocumentoCommand.ExecuteAsync(null);
            Assert.Equal("Seleccione un socio e ingrese una referencia válida de archivo digital para registrar el documento.", vm.Mensaje);

            vm.DocumentoOrigenId = string.Empty;
            await vm.RegistrarVersionFirmadaCommand.ExecuteAsync(null);
            Assert.Equal("Seleccione el documento origen e ingrese una referencia válida del nuevo archivo firmado.", vm.Mensaje);

            // Selectores de autorización externa y documento origen propagan sus identificadores.
            var autId = Guid.CreateVersion7().ToString("D");
            var docId = Guid.CreateVersion7().ToString("D");
            vm.AutorizacionPoliticaSeleccionada = new OpcionDocumentalCatalogo(autId, "ACTA-01");
            vm.DocumentoOrigenSeleccionado = new OpcionDocumentalCatalogo(docId, "DOC-01");
            Assert.Equal(autId, vm.AutorizacionPoliticaId);
            Assert.Equal(docId, vm.DocumentoOrigenId);
        });
    }

    [Fact]
    public async Task T4_PantallaDivisionTerritorial_SelectoresPropaganCodigosInecSinCapturaManual()
    {
        await SesionAvalonia.EjecutarAsync(() =>
        {
            using var handler = new HttpClientHandler();
            using var canal = new CanalServicio(
                handler,
                new OpcionesCanalServicio
                {
                    DireccionServidor = "https://127.0.0.1:5443",
                    HuellaSpkiCaSha256 = new string('a', 64),
                });

            using var vm = new PantallaDivisionTerritorialViewModel(canal);
            var vista = new PantallaDivisionTerritorial { DataContext = vm };
            var panel = new PanelDivisionTerritorial { DataContext = new FormularioDivisionTerritorial(vm) };
            Assert.NotNull(vista);
            Assert.NotNull(panel);

            vm.ProvinciaFiltroSeleccionada = new OpcionTerritorioCatalogo("17", "17 — Pichincha");
            vm.CantonFiltroSeleccionado = new OpcionTerritorioCatalogo("1701", "1701 — Quito");
            vm.ProvinciaPadreSeleccionada = new OpcionTerritorioCatalogo("09", "09 — Guayas");
            vm.CantonPadreSeleccionado = new OpcionTerritorioCatalogo("0901", "0901 — Guayaquil");

            Assert.Equal("17", vm.FiltroProvinciaId);
            Assert.Equal("1701", vm.FiltroCantonId);
            Assert.Equal("09", vm.CantonProvinciaId);
            Assert.Equal("0901", vm.ParroquiaCantonId);
            return Task.CompletedTask;
        });
    }
}
