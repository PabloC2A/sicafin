using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Collection("TemaGlobalAvalonia")]
[Trait("Categoria", "Escritorio")]
public sealed class CoberturaVisualEscritorioPruebas
{
    [Fact]
    public Task LocalizadorVistas_ResuelvePantallasConcretasYCatalogadas() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            var catalogo = new CatalogoPantallas(canal);
            var localizador = new LocalizadorVistas();
            try
            {
                foreach (var pantalla in catalogo.Pantallas)
                {
                    Assert.True(localizador.Match(pantalla), pantalla.GetType().Name);
                    Assert.NotNull(localizador.Build(pantalla));
                }

                var tipos = typeof(PantallaOperativaViewModel).Assembly.GetTypes()
                    .Where(static tipo => !tipo.IsAbstract && tipo.IsSubclassOf(typeof(PantallaOperativaViewModel)));
                foreach (var tipo in tipos)
                {
                    // Match y Build dependen únicamente del tipo, no del estado del modelo.
                    var modelo = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(tipo);
                    Assert.True(localizador.Match(modelo), tipo.Name);
                    Assert.NotNull(localizador.Build(modelo));
                }

                return catalogo.Pantallas.Count;
            }
            finally
            {
                foreach (var pantalla in catalogo.Pantallas.OfType<IDisposable>())
                {
                    pantalla.Dispose();
                }
            }
        });

    [Fact]
    public void LocalizadorVistas_NoUsaReflexionParaConstruirVistas()
    {
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio is not null && !File.Exists(Path.Combine(directorio.FullName, "SICAFIN.slnx")))
        {
            directorio = directorio.Parent;
        }

        Assert.NotNull(directorio);
        var archivo = Path.Combine(directorio!.FullName, "src", "SICAFIN.Escritorio", "Arranque", "LocalizadorVistas.cs");
        var contenido = File.ReadAllText(archivo);
        Assert.DoesNotContain("GetConstructor", contenido, StringComparison.Ordinal);
        Assert.DoesNotContain("Expression.Lambda", contenido, StringComparison.Ordinal);
    }

    [Fact]
    public void CatalogoPantallas_ContieneTodasLasImplementacionesConcretasDelEscritorio()
    {
        using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
        var catalogo = new CatalogoPantallas(canal);
        var implementaciones = typeof(MainWindow).Assembly.GetTypes()
            .Where(static tipo => tipo is { IsAbstract: false, IsInterface: false }
                && typeof(IPantalla).IsAssignableFrom(tipo))
            .ToHashSet();
        var registradas = catalogo.Pantallas.Select(static pantalla => pantalla.GetType()).ToHashSet();
        // Inicio pertenece a la carcasa, no al menú de módulos.
        using var inicio = new PantallaInicioViewModel(canal);
        var localizador = new LocalizadorVistas();
        Assert.True(localizador.Match(inicio));
        Assert.True(registradas.Add(inicio.GetType()));
        Assert.Equal(implementaciones, registradas);
    }

    [Fact]
    public void RegistroDescriptoresPantallas_CubreTodasLasPantallasDelCatalogo()
    {
        using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
        var catalogo = new CatalogoPantallas(canal);

        Assert.NotEmpty(catalogo.Pantallas);

        var sinRegistrar = catalogo.Pantallas
            .Select(static p => p.GetType())
            .Where(static tipo => !RegistroDescriptoresPantallas.EstaRegistrada(tipo))
            .Select(static tipo => tipo.Name)
            .ToArray();

        Assert.Empty(sinRegistrar);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task PantallasDelCatalogo_SeRenderizanSinErroresEnTemaClaroYOscuro(bool temaOscuro) =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            var temaOriginal = aplicacion.RequestedThemeVariant;
            var localizador = new LocalizadorVistas();
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            var catalogo = new CatalogoPantallas(canal);

            var ventana = new Window { Width = 1280, Height = 800 };
            try
            {
                aplicacion.RequestedThemeVariant = temaOscuro ? ThemeVariant.Dark : ThemeVariant.Light;
                ventana.Show();

                foreach (var pantalla in catalogo.Pantallas)
                {
                    Assert.True(
                        localizador.Match(pantalla),
                        $"LocalizadorVistas no reconoció la pantalla {pantalla.GetType().Name}.");

                    var vista = localizador.Build(pantalla);
                    Assert.NotNull(vista);

                    vista!.DataContext = pantalla;
                    ventana.Content = vista;
                    ventana.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();

                    if (vista is PantallaSocios padron)
                    {
                        Assert.True(padron.FindControl<StackPanel>("VistaPadronSocios")!.IsVisible);
                        Assert.Null(padron.FindControl<Border>("IdentidadFichaSocio"));
                    }

                    if (vista is PantallaFichaSocio ficha)
                    {
                        Assert.False(ficha.FindControl<Border>("IdentidadFichaSocio")!.IsEffectivelyVisible);
                    }

                    Assert.True(vista.IsVisible, $"La vista de {pantalla.GetType().Name} no quedó visible.");
                    Assert.True(
                        vista.Bounds.Width > 0 && vista.Bounds.Height > 0,
                        $"La vista de {pantalla.GetType().Name} se midió con tamaño vacío ({vista.Bounds}).");
                }

                return catalogo.Pantallas.Count;
            }
            finally
            {
                ventana.Content = null;
                ventana.Close();
                aplicacion.RequestedThemeVariant = temaOriginal ?? ThemeVariant.Light;
                Dispatcher.UIThread.RunJobs();

                foreach (var desechable in catalogo.Pantallas.OfType<IDisposable>())
                {
                    desechable.Dispose();
                }
            }
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DialogosYFormularios_SeRenderizanSinErroresEnTemaClaroYOscuro(bool temaOscuro) =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            var temaOriginal = aplicacion.RequestedThemeVariant;
            var localizador = new LocalizadorVistas();
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            var catalogo = new CatalogoPantallas(canal);
            var porTipo = catalogo.Pantallas.ToDictionary(static p => p.GetType());

            var estados = (PantallaEstadosFinancierosViewModel)porTipo[typeof(PantallaEstadosFinancierosViewModel)];
            var estadoEmitido = new FilaEstadoFinancieroTabla(
                Guid.CreateVersion7().ToString("D"), "SITUACION_FINANCIERA", "2026-12-31", 1, "EMITIDO", 6);
            var formulariosFlotantes = new object[]
            {
                new FormularioDerechoTitular((PantallaDerechosTitularViewModel)porTipo[typeof(PantallaDerechosTitularViewModel)]),
                new FormularioComprometerPlan((PantallaPlanesAccionAuditoriaViewModel)porTipo[typeof(PantallaPlanesAccionAuditoriaViewModel)]),
                new FormularioSeguimientoPlan((PantallaPlanesAccionAuditoriaViewModel)porTipo[typeof(PantallaPlanesAccionAuditoriaViewModel)]),
                new FormularioGenerarResu((PantallaReportesResuViewModel)porTipo[typeof(PantallaReportesResuViewModel)]),
                new FormularioRegistrarIncidente((PantallaIncidentesSeguridadViewModel)porTipo[typeof(PantallaIncidentesSeguridadViewModel)]),
                new FormularioDivisionTerritorial((PantallaDivisionTerritorialViewModel)porTipo[typeof(PantallaDivisionTerritorialViewModel)]),
                new FormularioPosesionarDignatario((PantallaDignatariosYRequisitosViewModel)porTipo[typeof(PantallaDignatariosYRequisitosViewModel)]),
                new FormularioOficinaInstitucional((PantallaInstitucionViewModel)porTipo[typeof(PantallaInstitucionViewModel)]),
                new FormularioRegistrarNorma((PantallaNormasYAlertasViewModel)porTipo[typeof(PantallaNormasYAlertasViewModel)]),
                new FormularioDerogarArticulo((PantallaNormasYAlertasViewModel)porTipo[typeof(PantallaNormasYAlertasViewModel)]),
                new FormularioDefinirProductoCredito((PantallaProductosCreditoViewModel)porTipo[typeof(PantallaProductosCreditoViewModel)]),
                new FormularioGestionProductoCredito((PantallaProductosCreditoViewModel)porTipo[typeof(PantallaProductosCreditoViewModel)], AccionGestionProductoCredito.Activar),
                new FormularioConfigurarCanalPago((PantallaCanalesPagoViewModel)porTipo[typeof(PantallaCanalesPagoViewModel)]),
                new FormularioValidarDescuentoRol((PantallaCanalesPagoViewModel)porTipo[typeof(PantallaCanalesPagoViewModel)]),
                new FormularioFijarPoliticaRiesgo((PantallaPoliticasRiesgoViewModel)porTipo[typeof(PantallaPoliticasRiesgoViewModel)]),
                new FormularioVersionarManualCredito((PantallaManualCreditoViewModel)porTipo[typeof(PantallaManualCreditoViewModel)]),
                new FormularioRegistrarInversion((PantallaInversionesViewModel)porTipo[typeof(PantallaInversionesViewModel)]),
                new FormularioGenerarRos((PantallaReportesRosViewModel)porTipo[typeof(PantallaReportesRosViewModel)]),
                new FormularioRegistrarGarantiaReal((PantallaGarantiasYGarantesViewModel)porTipo[typeof(PantallaGarantiasYGarantesViewModel)]),
                new FormularioRegistrarGestionCobranza((PantallaCobranzaYPrecancelacionViewModel)porTipo[typeof(PantallaCobranzaYPrecancelacionViewModel)]),
                new FormularioDiferimientoExtraordinario((PantallaCobranzaYPrecancelacionViewModel)porTipo[typeof(PantallaCobranzaYPrecancelacionViewModel)]),
                new FormularioAbrirCuentaAhorro((PantallaAperturaAhorroViewModel)porTipo[typeof(PantallaAperturaAhorroViewModel)]),
                new FormularioAplicarBloqueoCuenta((PantallaBloqueosCuentaViewModel)porTipo[typeof(PantallaBloqueosCuentaViewModel)]),
                new FormularioRegistrarSuplencia((PantallaSuplenciaViewModel)porTipo[typeof(PantallaSuplenciaViewModel)]),
                new FormularioAutorizacionExterna((PantallaAutorizacionesExternasViewModel)porTipo[typeof(PantallaAutorizacionesExternasViewModel)]),
                new FormularioCapacidadInstitucional((PantallaCapacidadesInstitucionalesViewModel)porTipo[typeof(PantallaCapacidadesInstitucionalesViewModel)]),
                new FormularioListaControl((PantallaListasControlViewModel)porTipo[typeof(PantallaListasControlViewModel)]),
                new FormularioFactorRiesgo((PantallaFactoresRiesgoViewModel)porTipo[typeof(PantallaFactoresRiesgoViewModel)]),
                new FormularioSenalAlerta((PantallaSenalesAlertaViewModel)porTipo[typeof(PantallaSenalesAlertaViewModel)]),
                new FormularioDocumentoFinanciero((PantallaGestionDocumentalViewModel)porTipo[typeof(PantallaGestionDocumentalViewModel)]),
                new FormularioVersionFirmadaDocumento((PantallaGestionDocumentalViewModel)porTipo[typeof(PantallaGestionDocumentalViewModel)]),
                new FormularioParametroInstitucional((PantallaParametrosInstitucionalesViewModel)porTipo[typeof(PantallaParametrosInstitucionalesViewModel)]),
                new FormularioVersionarParametro((PantallaParametrosNormativosViewModel)porTipo[typeof(PantallaParametrosNormativosViewModel)]),
                new FormularioFeriado((PantallaCalendarioFeriadosViewModel)porTipo[typeof(PantallaCalendarioFeriadosViewModel)]),
                new FormularioSelloBitacora((PantallaSelladoYMigracionBaseViewModel)porTipo[typeof(PantallaSelladoYMigracionBaseViewModel)]),
                new FormularioNotaDebitoCredito((PantallaNotasDebitoCreditoViewModel)porTipo[typeof(PantallaNotasDebitoCreditoViewModel)]),
                new PanelFormularioCuentaContable((PantallaContabilidadViewModel)porTipo[typeof(PantallaContabilidadViewModel)]),
                new PanelFormularioMatrizContable((PantallaContabilidadViewModel)porTipo[typeof(PantallaContabilidadViewModel)]),
                new FormularioAsientoManual((PantallaAsientosContablesViewModel)porTipo[typeof(PantallaAsientosContablesViewModel)]),
                new FormularioRevisarAsiento((PantallaAsientosContablesViewModel)porTipo[typeof(PantallaAsientosContablesViewModel)]),
                new FormularioReversoAsiento((PantallaAsientosContablesViewModel)porTipo[typeof(PantallaAsientosContablesViewModel)]),
                new FormularioLiquidarRolPagos((PantallaNominaViewModel)porTipo[typeof(PantallaNominaViewModel)]),
                new FormularioAprobarRolPagos((PantallaNominaViewModel)porTipo[typeof(PantallaNominaViewModel)]),
                new FormularioRegistrarPresupuesto((PantallaPresupuestoViewModel)porTipo[typeof(PantallaPresupuestoViewModel)]),
                new FormularioReformarPresupuesto((PantallaPresupuestoViewModel)porTipo[typeof(PantallaPresupuestoViewModel)]),
                new FormularioEntidadSfn((PantallaEntidadesYCuentasViewModel)porTipo[typeof(PantallaEntidadesYCuentasViewModel)]),
                new FormularioCuentaInstitucional((PantallaEntidadesYCuentasViewModel)porTipo[typeof(PantallaEntidadesYCuentasViewModel)]),
                new FormularioEmitirEstadoFinanciero(estados),
                new FormularioFirmarEstadoFinanciero(estados, estadoEmitido),
                new FormularioReemplazarEstadoFinanciero(estados, estadoEmitido),
                new FormularioRegistrarOrgano((PantallaRegistroOrganoViewModel)porTipo[typeof(PantallaRegistroOrganoViewModel)]),
                new FormularioContactoSocio((PantallaFichaSocioViewModel)porTipo[typeof(PantallaFichaSocioViewModel)]),
                new FormularioRegistrarSesion((PantallaRegistroSesionViewModel)porTipo[typeof(PantallaRegistroSesionViewModel)]),
                new FormularioAdoptarResolucion((PantallaAdoptarResolucionViewModel)porTipo[typeof(PantallaAdoptarResolucionViewModel)]),
                new FormularioGestionAlertaLavado((PantallaAlertasLavadoViewModel)porTipo[typeof(PantallaAlertasLavadoViewModel)]),
                new FormularioConstanciaEnvioRos((PantallaReportesRosViewModel)porTipo[typeof(PantallaReportesRosViewModel)]),
                new FormularioConstanciaEnvioResu((PantallaReportesResuViewModel)porTipo[typeof(PantallaReportesResuViewModel)]),
                new FormularioOficialCumplimiento((PantallaOficialYPlanPrevencionViewModel)porTipo[typeof(PantallaOficialYPlanPrevencionViewModel)]),
                new FormularioPlanAnualPrevencion((PantallaOficialYPlanPrevencionViewModel)porTipo[typeof(PantallaOficialYPlanPrevencionViewModel)]),
                new FormularioCapacitacionPrevencion((PantallaOficialYPlanPrevencionViewModel)porTipo[typeof(PantallaOficialYPlanPrevencionViewModel)]),
                new FormularioResponderDerechoTitular((PantallaDerechosTitularViewModel)porTipo[typeof(PantallaDerechosTitularViewModel)]),
                new FormularioPortabilidadTitular((PantallaDerechosTitularViewModel)porTipo[typeof(PantallaDerechosTitularViewModel)]),
                new FormularioGestionIncidenteSeguridad((PantallaIncidentesSeguridadViewModel)porTipo[typeof(PantallaIncidentesSeguridadViewModel)], AccionIncidenteSeguridad.Contencion),
            };

            using var aparienciaStub = new AparienciaMemoriaStub();
            var dialogosDirectos = new (Control Vista, object Modelo)[]
            {
                (new DialogoApariencia(), new DialogoAparienciaViewModel(aparienciaStub, static () => { })),
                (new DialogoAccionAhorro(), porTipo[typeof(PantallaNormativaViewModel)]),
                (new DialogoRegistrarReferencia(), porTipo[typeof(PantallaCatalogosExternosViewModel)]),
                (new DialogoCierreSuplencia(), porTipo[typeof(PantallaSuplenciaViewModel)]),
                (new DialogoNuevoUsuario(), porTipo[typeof(PantallaUsuariosViewModel)]),
                (new PanelRolesUsuario(), porTipo[typeof(PantallaUsuariosViewModel)]),
                (new DialogoAccesoUsuario(), porTipo[typeof(PantallaUsuariosViewModel)]),
                (new DialogoConfigurarTipo(), porTipo[typeof(PantallaTiposTransaccionViewModel)]),
                (new VistaPreviaReporte(), new VistaPreviaReporteViewModel(canal, new ConsultaReporteContableSolicitud(), static _ => Task.FromResult<string?>(null))),
            };

            var ventana = new Window { Width = 1280, Height = 800 };
            try
            {
                aplicacion.RequestedThemeVariant = temaOscuro ? ThemeVariant.Dark : ThemeVariant.Light;
                ventana.Show();

                foreach (var formulario in formulariosFlotantes)
                {
                    Assert.True(localizador.Match(formulario), $"LocalizadorVistas no reconoció {formulario.GetType().Name}.");
                    var vista = localizador.Build(formulario);
                    Assert.NotNull(vista);

                    vista!.DataContext = formulario;
                    ventana.Content = vista;
                    ventana.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();

                    Assert.True(vista.IsVisible, $"El formulario {formulario.GetType().Name} no quedó visible.");
                    Assert.True(vista.Bounds.Width > 0 && vista.Bounds.Height > 0);
                }

                foreach (var (vista, modelo) in dialogosDirectos)
                {
                    vista.DataContext = modelo;
                    ventana.Content = vista;
                    ventana.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();

                    Assert.True(vista.IsVisible, $"El diálogo {vista.GetType().Name} no quedó visible.");
                    Assert.True(vista.Bounds.Width > 0 && vista.Bounds.Height > 0);
                }

                return formulariosFlotantes.Length + dialogosDirectos.Length;
            }
            finally
            {
                ventana.Content = null;
                ventana.Close();
                aplicacion.RequestedThemeVariant = temaOriginal ?? ThemeVariant.Light;
                Dispatcher.UIThread.RunJobs();

                foreach (var desechable in catalogo.Pantallas.OfType<IDisposable>())
                {
                    desechable.Dispose();
                }
            }
        });

    [Fact]
    public Task CapaDialogo_TeclaEscapeCierraYRestauraFocoAlControlPrevio() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var botonDisparador = new Button { Content = "Abrir formulario" };
            var campoInterno = new TextBox { PlaceholderText = "Detalle" };
            var cerrado = false;

            var capa = new CapaDialogo
            {
                IsVisible = false,
                Children = { campoInterno },
            };
            capa.ComandoCerrar = new RelayCommand(() =>
            {
                cerrado = true;
                capa.IsVisible = false;
            });

            var raiz = new Grid();
            raiz.Children.Add(botonDisparador);
            raiz.Children.Add(capa);

            var ventana = new Window { Width = 800, Height = 600, Content = raiz };
            try
            {
                ventana.Show();
                ventana.UpdateLayout();
                botonDisparador.Focus();
                Dispatcher.UIThread.RunJobs();

                Assert.True(botonDisparador.IsFocused);

                capa.IsVisible = true;
                ventana.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                Assert.True(campoInterno.IsFocused);

                campoInterno.RaiseEvent(new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.Escape,
                    KeyModifiers = KeyModifiers.None,
                    Source = campoInterno,
                });
                Dispatcher.UIThread.RunJobs();

                Assert.True(cerrado);
                Assert.False(capa.IsVisible);
                Assert.True(botonDisparador.IsFocused);
                return true;
            }
            finally
            {
                ventana.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });

    private sealed class AparienciaMemoriaStub : IServicioApariencia
    {
        public ModoApariencia Modo { get; private set; } = ModoApariencia.Claro;

        public void Aplicar()
        {
        }

        public string? EstablecerModo(ModoApariencia modo)
        {
            Modo = modo;
            return null;
        }

        public void Dispose()
        {
        }
    }
}
