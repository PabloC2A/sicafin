using System.Net.Http;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class FormularioFlotanteEscritorioPruebas
{
    [Fact]
    public Task Carcasa_AbreDrawerLateralYModalCentradoYAutoCierraAlCambiarPantalla() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var comp = new Composicion(new TransportePruebasFlotantes());
            await AutenticarAsync(comp);

            var ventana = comp.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var host = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("PanelFormularioFlotante"));
                var barraSuperior = Assert.Single(ventana.GetLogicalDescendants().OfType<BarraSuperior>());
                Assert.False(host.IsVisible);

                // 1. Drawer lateral: Incidentes de seguridad
                var incidentes = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaIncidentesSeguridadViewModel>());
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(incidentes);
                Dispatcher.UIThread.RunJobs();

                incidentes.AbrirRegistrarIncidenteCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                Assert.True(host.IsVisible);
                Assert.True(host.Lateral);
                Assert.False(barraSuperior.IsEffectivelyEnabled);
                Assert.Single(host.GetVisualDescendants().OfType<PanelRegistrarIncidente>());

                // 2. Cambio de pantalla debe cerrar automáticamente el formulario flotante
                var derechos = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaDerechosTitularViewModel>());
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(derechos);
                Dispatcher.UIThread.RunJobs();

                Assert.False(incidentes.MostrarFormularioFlotante);
                Assert.False(host.IsVisible);
                Assert.True(barraSuperior.IsEffectivelyEnabled);

                // 3. Modal centrado: Derechos del titular
                derechos.AbrirRegistrarSolicitudCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                Assert.True(host.IsVisible);
                Assert.False(host.Lateral);
                Assert.Single(host.GetVisualDescendants().OfType<DialogoRegistrarDerechoTitular>());

                derechos.CerrarFormularioFlotanteCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                Assert.False(host.IsVisible);
                Assert.True(barraSuperior.IsEffectivelyEnabled);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task CreditosYAhorros_AbrenModalesYDrawersSegunTamanioDelFormulario() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var comp = new Composicion(new TransportePruebasFlotantes());
            await AutenticarAsync(comp);

            var ventana = comp.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var host = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("PanelFormularioFlotante"));

                var garantias = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaGarantiasYGarantesViewModel>());
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(garantias);
                Dispatcher.UIThread.RunJobs();

                garantias.AbrirRegistrarGarantiaRealCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                Assert.True(host.IsVisible);
                Assert.True(host.Lateral);
                Assert.Single(host.GetVisualDescendants().OfType<PanelRegistrarGarantiaReal>());

                var apertura = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaAperturaAhorroViewModel>());
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(apertura);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("Ahorros", apertura.Modulo);
                apertura.AbrirFormularioAperturaCommand.Execute(null);
                apertura.FijarDepositoInicialCommand.Execute("50");
                Dispatcher.UIThread.RunJobs();

                Assert.True(host.IsVisible);
                Assert.False(host.Lateral);
                Assert.Equal("50", apertura.DepositoInicialTexto);
                var dialogoAhorro = Assert.Single(host.GetVisualDescendants().OfType<DialogoAbrirCuentaAhorro>());
                Assert.NotNull(dialogoAhorro.FindControl<Border>("TarjetaTitularAhorro"));
                Assert.NotNull(dialogoAhorro.FindControl<Border>("TarjetaDatosApertura"));
                var camposApertura = Assert.IsAssignableFrom<Grid>(dialogoAhorro.FindControl<Grid>("CamposDatosApertura"));
                Assert.Equal(2, camposApertura.ColumnDefinitions.Count);
                var formularioAhorro = Assert.Single(dialogoAhorro.GetVisualDescendants().OfType<DialogoFormulario>());
                Assert.Same(apertura.AbrirCuentaCommand, formularioAhorro.ComandoAceptar);
                Assert.Same(apertura.CerrarFormularioFlotanteCommand, formularioAhorro.ComandoCancelar);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Theory]
    [InlineData("Cédula", "C")]
    [InlineData("C", "C")]
    [InlineData("RUC", "R")]
    [InlineData("Pasaporte", "P")]
    [InlineData("Refugiado", "F")]
    [InlineData("", "C")]
    public void ConsultasRapidas_NormalizaCodigosDeIdentificacionParaServicioSocios(string entrada, string esperado) =>
        Assert.Equal(esperado, ConsultasRapidasCanal.NormalizarCodigoTipoIdentificacion(entrada));

    [Fact]
    public Task OficialCredito_ExponeMenuCreditosYCincoPantallasEnInstitucion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var comp = new Composicion(new TransportePruebasFlotantes());
            await AutenticarAsync(comp);

            var ramasInstitucion = comp.ModeloPrincipal.ObtenerAccesosSeccion("Institución");
            Assert.Contains(ramasInstitucion, r => r.Titulo == "Créditos");

            var pantallasCreditos = comp.ModeloPrincipal.ObtenerAccesosSeccion("Créditos");
            Assert.Equal(
                [
                    "Listado de créditos",
                    "Solicitud y expediente",
                    "Comité, concesión y desembolso",
                    "Garantías y garantes",
                    "Cobranza, diferimiento y precancelación",
                ],
                pantallasCreditos.Select(p => p.Titulo));
        });

    private static async Task AutenticarAsync(Composicion comp)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(comp.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "usuario.flotantes";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(comp.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    private sealed class TransportePruebasFlotantes : HttpMessageHandler
    {
        private static readonly string Id = Guid.CreateVersion7().ToString("D");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/IniciarSesion", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var resp = ContratosGrpcPrueba.Crear(
                "ControlAcceso.IniciarSesionRespuesta",
                ("exito", true),
                ("sesion_usuario_id", Id),
                ("usuario_id", Id),
                ("nombre_usuario", "usuario.flotantes"),
                ("token_sesion", "token-flotantes"));
            ContratosGrpcPrueba.AgregarTextos(
                resp,
                "roles",
                "ADMINISTRADOR_SISTEMA",
                "SECRETARIO",
                "OFICIAL_CREDITO");
            ContratosGrpcPrueba.AgregarTextos(
                resp,
                "permisos",
                "d13.gestionar_incidente_de_seguridad",
                "d13.atender_derechos_del_titular",
                "d3.abrir_cuenta_de_ahorro",
                "d5.recibir_solicitud_de_credito",
                "d5.completar_expediente_de_credito",
                "d5.analizar_capacidad_de_pago",
                "d5.resolver_solicitud_en_comite",
                "d5.conceder_credito",
                "d5.desembolsar_credito",
                "d6.registrar_garantia",
                "d6.gestionar_cobranza");
            ContratosGrpcPrueba.AplicarCapacidades(resp);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(resp));
        }
    }
}
