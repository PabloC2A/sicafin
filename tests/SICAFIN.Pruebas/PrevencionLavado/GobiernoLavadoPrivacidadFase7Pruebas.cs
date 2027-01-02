using System.Net.Http;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Categoria", "Escritorio")]
public sealed class GobiernoLavadoPrivacidadFase7Pruebas
{
    [Fact]
    public Task RegistroOrganoYFichaSocioUsanHostGlobalSinCapaDialogoLocal() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            canal.EstablecerSesion("sesion-fase7");
            using var organoVm = new PantallaRegistroOrganoViewModel(canal);
            using var fichaVm = new PantallaFichaSocioViewModel(canal);
            organoVm.CambiarUsuario(Guid.CreateVersion7());
            fichaVm.CambiarUsuario(Guid.CreateVersion7());

            var organoVista = new PantallaRegistroOrgano { DataContext = organoVm };
            var fichaVista = new PantallaFichaSocio { DataContext = fichaVm };
            var ventana = new Window { Content = organoVista, Width = 1280, Height = 860 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(organoVista.GetVisualDescendants().OfType<CapaDialogo>());
                organoVm.AbrirFormularioCommand.Execute(null);
                Assert.True(organoVm.MostrarFormularioFlotante);
                Assert.IsType<FormularioRegistrarOrgano>(organoVm.ModeloFormularioFlotante);

                ventana.Content = fichaVista;
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(fichaVista.GetVisualDescendants().OfType<CapaDialogo>());
                Assert.False(fichaVm.MostrarEditorContacto);
                Assert.False(fichaVm.MostrarFormularioFlotante);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task PantallasUnaPagina_SinTabControlNiProgressBarYConProgresoYTabla() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            canal.EstablecerSesion("sesion-fase7");
            using var rosVm = new PantallaReportesRosViewModel(canal);
            using var resuVm = new PantallaReportesResuViewModel(canal);
            using var oficialVm = new PantallaOficialYPlanPrevencionViewModel(canal);
            using var derechosVm = new PantallaDerechosTitularViewModel(canal);
            using var incidentesVm = new PantallaIncidentesSeguridadViewModel(canal);

            var pantallas = new Control[]
            {
                new PantallaReportesRos { DataContext = rosVm },
                new PantallaReportesResu { DataContext = resuVm },
                new PantallaOficialYPlanPrevencion { DataContext = oficialVm },
                new PantallaDerechosTitular { DataContext = derechosVm },
                new PantallaIncidentesSeguridad { DataContext = incidentesVm },
            };

            var ventana = new Window { Width = 1280, Height = 860 };
            try
            {
                foreach (var vista in pantallas)
                {
                    ventana.Content = vista;
                    ventana.Show();
                    Dispatcher.UIThread.RunJobs();
                    Assert.Empty(vista.GetLogicalDescendants().OfType<TabControl>());
                    Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                    Assert.NotEmpty(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                    Assert.NotEmpty(vista.GetLogicalDescendants().OfType<TablaEstandar>());
                }
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task DebidaDiligencia_CargaListasDeControlYSincronizaListaId() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var listaId = Guid.CreateVersion7().ToString("D");
            using var transporte = new TransporteListasControl(listaId);
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-fase7");
            using var modelo = new PantallaDebidaDiligenciaYLicitudViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var vista = new PantallaDebidaDiligenciaYLicitud { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1280, Height = 860 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var cargada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                void AlCargar(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args)
                {
                    if (modelo.ListasControlDisponibles.Any(x => x.ListaId == listaId))
                    {
                        cargada.TrySetResult();
                    }
                }

                modelo.ListasControlDisponibles.CollectionChanged += AlCargar;
                try
                {
                    modelo.NotificarApertura();
                    await cargada.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                    Dispatcher.UIThread.RunJobs();
                }
                finally
                {
                    modelo.ListasControlDisponibles.CollectionChanged -= AlCargar;
                }

                var opcion = Assert.Single(modelo.ListasControlDisponibles, x => x.ListaId == listaId);
                Assert.Equal(listaId, opcion.ListaId);
                modelo.ListaControlSeleccionada = opcion;
                Assert.Equal(listaId, modelo.ListaId);
                Assert.NotEmpty(vista.GetVisualDescendants().OfType<SelectorBuscable>());
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public void LocalizadorResuelveLosTreceModalesNuevosDeFase7()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        var localizador = new LocalizadorVistas();
        using var organo = new PantallaRegistroOrganoViewModel(canal);
        using var ficha = new PantallaFichaSocioViewModel(canal);
        using var sesion = new PantallaRegistroSesionViewModel(canal);
        using var resolucion = new PantallaAdoptarResolucionViewModel(canal);
        using var alerta = new PantallaAlertasLavadoViewModel(canal);
        using var ros = new PantallaReportesRosViewModel(canal);
        using var resu = new PantallaReportesResuViewModel(canal);
        using var oficial = new PantallaOficialYPlanPrevencionViewModel(canal);
        using var derechos = new PantallaDerechosTitularViewModel(canal);
        using var incidentes = new PantallaIncidentesSeguridadViewModel(canal);

        object[] formularios =
        [
            new FormularioRegistrarOrgano(organo),
            new FormularioContactoSocio(ficha),
            new FormularioRegistrarSesion(sesion),
            new FormularioAdoptarResolucion(resolucion),
            new FormularioGestionAlertaLavado(alerta),
            new FormularioConstanciaEnvioRos(ros),
            new FormularioConstanciaEnvioResu(resu),
            new FormularioOficialCumplimiento(oficial),
            new FormularioPlanAnualPrevencion(oficial),
            new FormularioCapacitacionPrevencion(oficial),
            new FormularioResponderDerechoTitular(derechos),
            new FormularioPortabilidadTitular(derechos),
            new FormularioGestionIncidenteSeguridad(incidentes, AccionIncidenteSeguridad.Contencion),
        ];

        foreach (var formulario in formularios)
        {
            Assert.True(localizador.Match(formulario));
            Assert.NotNull(localizador.Build(formulario));
        }
    }

    private sealed class TransporteListasControl(string listaId) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.EndsWith("ConsultarElementosDeLavado", StringComparison.Ordinal))
            {
                var respuesta = new ConsultarElementosDeLavadoRespuesta { Exito = true };
                respuesta.ListasControl.Add(new ListaControlResumen
                {
                    ListaId = listaId,
                    Fuente = "OFAC",
                    FechaVersion = "2026-12-01",
                });
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
            }

            if (path.EndsWith("ListarTiposTransaccion", StringComparison.Ordinal))
            {
                var respuesta = ContratosGrpcPrueba.Crear("Aportaciones.ListarTiposTransaccionRespuesta", ("exito", true));
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
            }

            throw new InvalidOperationException($"Llamada inesperada en prueba: {path}");
        }
    }
}
