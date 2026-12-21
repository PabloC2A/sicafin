using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

public sealed class GestionDocumentalFase3Pruebas
{
    private static readonly string[] s_ambitos = ["CREDITO", "CAPTACIONES", "TESORERIA", "CONTABILIDAD", "PLA", "OPERACION", "GENERAL"];

    [Fact]
    public void CatalogosCoincidenConContratoDocumental()
    {
        using var handler = new HttpClientHandler();
        using var canal = new CanalServicio(handler, new OpcionesCanalServicio
        {
            DireccionServidor = "https://127.0.0.1:5443",
            HuellaSpkiCaSha256 = new string('a', 64),
        });
        using var vm = new PantallaGestionDocumentalViewModel(canal);

        Assert.Equal(
            Enum.GetValues<CategoriaDocumentoFinanciero>().Select(DocumentoFinanciero.CategoriaASql).Order(),
            vm.CategoriasFinancieras.Order());
        Assert.Equal(
            Enum.GetValues<OrigenDocumentoFinanciero>().Select(DocumentoFinanciero.OrigenASql).Order(),
            vm.OrigenesDocumento.Order());
        Assert.Equal(
            Enum.GetValues<EstadoCicloDocumento>().Select(DocumentoFinanciero.EstadoCicloASql).Order(),
            vm.EstadosCicloDocumento.Order());
        Assert.Equal(
            Enum.GetValues<EntidadDocumentoFinanciero>().Select(DocumentoFinanciero.EntidadASql).Order(),
            vm.TiposEntidad.Order());
        Assert.Equal(
            s_ambitos.Order(),
            vm.AmbitosPolitica.Order());
    }

    [Fact]
    public void OpcionesMuestranEtiquetasHumanasYConservanCodigos()
    {
        using var handler = new HttpClientHandler();
        using var canal = new CanalServicio(handler, new OpcionesCanalServicio
        {
            DireccionServidor = "https://127.0.0.1:5443",
            HuellaSpkiCaSha256 = new string('a', 64),
        });
        using var vm = new PantallaGestionDocumentalViewModel(canal);

        Assert.All(vm.CategoriasOpciones.Concat(vm.OrigenesOpciones)
            .Concat(vm.EstadosOpciones).Concat(vm.EntidadesOpciones).Concat(vm.AmbitosOpciones),
            opcion => Assert.DoesNotContain("_", opcion.Etiqueta, StringComparison.Ordinal));
        vm.CategoriaFinanciera = vm.CategoriasOpciones.Single(x => x.Id == "CONTRATO_CREDITO").Id;
        Assert.Equal("Contrato de crédito", vm.CategoriasOpciones.Single(x => x.Id == vm.CategoriaFinanciera).Etiqueta);
        Assert.Equal("CONTRATO_CREDITO", vm.CategoriaFinanciera);
        Assert.Equal("Comprobante de depósito", PantallaGestionDocumentalViewModel.Etiqueta("COMPROBANTE_DEPOSITO"));
        Assert.Equal("Garantía", PantallaGestionDocumentalViewModel.Etiqueta("GARANTIA"));
        Assert.Equal("Institución", PantallaGestionDocumentalViewModel.Etiqueta("INSTITUCION"));
        Assert.Equal("Ficha de socio", PantallaGestionDocumentalViewModel.Etiqueta("FICHA_SOCIO"));
    }

    [Fact]
    public void PoliticasSesionPermiteAlternarEntrePoliticaRegistradaYReferenciaManual()
    {
        using var handler = new HttpClientHandler();
        using var canal = new CanalServicio(handler, new OpcionesCanalServicio
        {
            DireccionServidor = "https://127.0.0.1:5443",
            HuellaSpkiCaSha256 = new string('a', 64),
        });
        using var vm = new PantallaGestionDocumentalViewModel(canal);

        Assert.Single(vm.PoliticasSesion);
        Assert.True(vm.PoliticaSinSeleccionSesion);
        Assert.Equal("Otra política (ingresar referencia)", vm.PoliticaSesionSeleccionada?.Etiqueta);

        var id = Guid.CreateVersion7().ToString("D");
        var registrada = new OpcionDocumentalCatalogo(id, "POL-01 · Crédito");
        vm.PoliticasSesion.Add(registrada);
        vm.PoliticaSesionSeleccionada = registrada;

        Assert.False(vm.PoliticaSinSeleccionSesion);
        Assert.Equal(id, vm.PoliticaIdVersion);

        vm.PoliticaSesionSeleccionada = vm.PoliticasSesion[0];

        Assert.True(vm.PoliticaSinSeleccionSesion);
        Assert.Equal(string.Empty, vm.PoliticaIdVersion);
    }

    [Fact]
    public void EditarBusquedaInvalidaReferenciaDeSocio()
    {
        using var handler = new HttpClientHandler();
        using var canal = new CanalServicio(handler, new OpcionesCanalServicio
        {
            DireccionServidor = "https://127.0.0.1:5443",
            HuellaSpkiCaSha256 = new string('a', 64),
        });
        using var vm = new PantallaGestionDocumentalViewModel(canal);
        vm.EntidadIdConsulta = Guid.CreateVersion7().ToString();
        vm.BuscadorSocio.Texto = "nuevo";
        Assert.Empty(vm.EntidadIdConsulta);
        vm.EntidadTipoRegistro = "SOCIO";
        vm.EntidadIdRegistro = Guid.CreateVersion7().ToString();
        vm.BuscadorSocioRegistro.Texto = "otro";
        Assert.Empty(vm.EntidadIdRegistro);
    }

    [Fact]
    public Task CambiarEntidadDescartaRespuestaTardiaDelExpediente() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            using var transporte = new TransporteExpediente();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-prueba");
            using var modelo = new PantallaGestionDocumentalViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var socioId = Guid.CreateVersion7().ToString("D");
            var socio = new OpcionBusquedaSocio(Guid.CreateVersion7().ToString("D"), socioId, "S-18", "C",
                "0102030405", "Socio de prueba", "Activo");
            await modelo.BuscadorSocio.SeleccionarAsync(socio);
            Task consulta = modelo.ListarExpedienteCommand.ExecuteAsync(null);
            await transporte.Iniciada.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
            Assert.Equal("SOCIO", transporte.Solicitud?.EntidadTipo);
            Assert.Equal(socioId, transporte.Solicitud?.EntidadId);

            modelo.EntidadTipoConsulta = "CREDITO";
            transporte.Continuar.TrySetResult();
            await consulta.WaitAsync(TimeSpan.FromSeconds(10), ct);

            Assert.Empty(modelo.EntidadIdConsulta);
            Assert.Empty(modelo.TablaDocumentos.Paginador.Elementos);
            Assert.Empty(modelo.DocumentosExpedienteDisponibles);
        });

    private sealed class TransporteExpediente : HttpMessageHandler
    {
        public TaskCompletionSource Iniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Continuar { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ListarExpedienteDocumentoFinancieroSolicitud? Solicitud { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/ListarExpedienteDocumentoFinanciero", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            Solicitud = ListarExpedienteDocumentoFinancieroSolicitud.Parser.ParseFrom(bytes[5..]);
            Iniciada.TrySetResult();
            await Continuar.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
            return ContratosGrpcPrueba.Enmarcar(new ListarExpedienteDocumentoFinancieroRespuesta
            {
                Exito = true,
                Documentos =
                {
                    new DocumentoFinancieroContrato
                    {
                        DocumentoId = Guid.CreateVersion7().ToString("D"),
                        CategoriaFinanciera = "FICHA_SOCIO",
                        EntidadTipo = Solicitud.EntidadTipo,
                        EntidadId = Solicitud.EntidadId,
                        Origen = "GENERADO",
                        EstadoCiclo = "VIGENTE",
                    },
                },
            });
        }
    }

    [Fact]
    public async Task VistaConservaCodigoYPresentaEtiquetaEnSelectores()
    {
        await SesionAvalonia.EjecutarAsync(() =>
        {
            using var handler = new HttpClientHandler();
            using var canal = new CanalServicio(handler, new OpcionesCanalServicio
            {
                DireccionServidor = "https://127.0.0.1:5443",
                HuellaSpkiCaSha256 = new string('a', 64),
            });
            using var vm = new PantallaGestionDocumentalViewModel(canal);
            var vista = new PantallaGestionDocumental { DataContext = vm };
            Assert.NotNull(vista);
            vm.EntidadTipoConsulta = "CUENTA_AHORRO";
            Assert.False(vm.ConsultaEsSocio);
            Assert.Equal("Cuenta de ahorro", vm.EntidadesOpciones.Single(x => x.Id == vm.EntidadTipoConsulta).Etiqueta);
            Assert.Same(vm.EntidadesOpciones, vm.EntidadesOpciones);
            vm.EntidadTipoConsulta = "SOCIO";
            Assert.True(vm.ConsultaEsSocio);
            return Task.CompletedTask;
        });
    }
}
