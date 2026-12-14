using System.Globalization;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Presentacion.Convertidores;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Categoria", "Escritorio")]
public sealed class ContabilidadTesoreriaYReportesEscritorioPruebas
{
    [Theory]
    [InlineData("canales")]
    [InlineData("parametros")]
    [InlineData("territorio")]
    [InlineData("tecnica")]
    public Task Administracion_OrdenaFiltrosResultadosYAcciones(string pantalla) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal => pantalla switch
            {
                "canales" => Vincular(new PantallaCanalesPagoViewModel(canal), new PantallaCanalesPago()),
                "parametros" => Vincular(new PantallaParametrosYFeriadosViewModel(canal), new PantallaParametrosYFeriados()),
                "territorio" => Vincular(new PantallaDivisionTerritorialViewModel(canal), new PantallaDivisionTerritorial()),
                "tecnica" => PrepararOperacionTecnica(canal),
                _ => throw new ArgumentOutOfRangeException(nameof(pantalla))
            },
            vista =>
            {
                switch (vista.DataContext)
                {
                    case PantallaCanalesPagoViewModel m:
                        VerificarBusqueda(m.ConsultarCanalesCommand, "ResultadoCanales");
                        break;
                    case PantallaParametrosYFeriadosViewModel m:
                        AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(vista, "Fecha de consulta (DD/MM/AAAA)");
                        var consultar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                            boton => ReferenceEquals(boton.Command, m.ConsultarParametrosCommand));
                        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, consultar.HorizontalAlignment);
                        break;
                    case PantallaDivisionTerritorialViewModel m:
                        var listar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                            boton => ReferenceEquals(boton.Command, m.ListarCatalogosCommand));
                        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, listar.HorizontalAlignment);
                        break;
                    case PantallaOperacionTecnicaViewModel m:
                        VerificarBusqueda(m.ConsultarSellosCommand, "ResultadoSellos");
                        break;
                }

                void VerificarBusqueda(System.Windows.Input.ICommand consulta, string nombreResultado)
                {
                    var resultado = Assert.IsType<Border>(vista.FindControl<Border>(nombreResultado));
                    var campo = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                    Assert.Same(consulta, campo.ComandoBuscar);
                    Assert.DoesNotContain(campo, resultado.GetVisualDescendants());
                }
            });

    [Fact]
    public Task Acceso_AsociaEtiquetasSinExponerLaContrasenia() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            var vista = new PantallaAdministracion { DataContext = new PantallaAdministracionViewModel(canal) };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                var campos = vista.GetVisualDescendants().OfType<TextBox>().ToArray();
                var usuario = Assert.IsType<TextBlock>(vista.FindControl<TextBlock>("EtiquetaUsuarioAcceso"));
                var clave = Assert.IsType<TextBlock>(vista.FindControl<TextBlock>("EtiquetaContraseniaAcceso"));
                Assert.Equal("Usuario", usuario.Text);
                Assert.Equal("Contraseña", clave.Text);
                Assert.Single(campos, campo => ReferenceEquals(AutomationProperties.GetLabeledBy(campo), usuario));
                var campoClave = Assert.Single(campos, campo => ReferenceEquals(AutomationProperties.GetLabeledBy(campo), clave));
                Assert.Equal('•', campoClave.PasswordChar);
            });
            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Privacidad_SeparaResultadosYConservaAcciones(bool derechos) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal => derechos
                ? Vincular(new PantallaDerechosTitularViewModel(canal), new PantallaDerechosTitular())
                : Vincular(new PantallaIncidentesSeguridadViewModel(canal), new PantallaIncidentesSeguridad()),
            vista =>
            {
                var resultados = Assert.IsType<Border>(vista.FindControl<Border>("ResultadoConsulta"));
                if (vista.DataContext is PantallaDerechosTitularViewModel solicitud)
                {
                    var busqueda = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                    Assert.Same(solicitud.ListarSolicitudesCommand, busqueda.ComandoBuscar);
                    Assert.DoesNotContain(busqueda, resultados.GetVisualDescendants());
                    MostrarSegundaPestana();
                    var acciones = Assert.IsType<WrapPanel>(Boton(solicitud.ExportarPortabilidadCommand).Parent);
                    Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, acciones.HorizontalAlignment);
                    AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(vista, "Formato *");
                }
                else
                {
                    var incidente = Assert.IsType<PantallaIncidentesSeguridadViewModel>(vista.DataContext);
                    Assert.DoesNotContain(Boton(incidente.ListarIncidentesCommand), resultados.GetVisualDescendants());
                    MostrarSegundaPestana();
                    var constancia = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaConstancia"));
                    Assert.Contains(Boton(incidente.NotificarIncidenteCommand), constancia.GetVisualDescendants());
                    Assert.DoesNotContain(Boton(incidente.MarcarRiesgoImprobableCommand), constancia.GetVisualDescendants());
                }

                Button Boton(System.Windows.Input.ICommand comando) =>
                    Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        candidato => ReferenceEquals(candidato.Command, comando));

                void MostrarSegundaPestana()
                {
                    Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 1;
                    Dispatcher.UIThread.RunJobs();
                }
            });

    [Theory]
    [InlineData("consentimiento")]
    [InlineData("empleados")]
    [InlineData("nomina")]
    public Task Personal_OrdenaAccionesYConservaLosComandos(string pantalla) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal => pantalla switch
            {
                "consentimiento" => Vincular(new PantallaConsentimientoViewModel(canal), new PantallaConsentimiento()),
                "empleados" => Vincular(new PantallaEmpleadosProveedoresViewModel(canal), new PantallaEmpleadosProveedores()),
                "nomina" => Vincular(new PantallaNominaViewModel(canal), new PantallaNomina()),
                _ => throw new ArgumentOutOfRangeException(nameof(pantalla))
            },
            vista =>
            {
                switch (vista.DataContext)
                {
                    case PantallaConsentimientoViewModel m:
                        var otorgar = Boton(m.OtorgarCommand);
                        var acciones = Assert.IsType<WrapPanel>(otorgar.Parent);
                        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, acciones.HorizontalAlignment);
                        Assert.Same(acciones, Boton(m.RevocarCommand).Parent);
                        AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<TextBox>(vista, "Finalidad");
                        break;
                    case PantallaEmpleadosProveedoresViewModel m:
                        var busqueda = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                        Assert.Same(m.BuscarPersonaCommand, busqueda.ComandoBuscar);
                        AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(vista, "Tipo de identificación");
                        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, Boton(m.RegistrarRolCommand).HorizontalAlignment);
                        break;
                    case PantallaNominaViewModel m:
                        AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<TextBox>(vista, "Valor del ajuste (USD)");
                        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, Boton(m.LiquidarRolDePagosCommand).HorizontalAlignment);
                        var tabla = Assert.Single(vista.GetLogicalDescendants()
                            .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>().Distinct());
                        var cifras = Assert.IsType<Grid>(tabla.Encabezado).Children.OfType<TextBlock>().Skip(3);
                        Assert.All(cifras, bloque => Assert.Equal(Avalonia.Media.TextAlignment.Right, bloque.TextAlignment));
                        break;
                }

                Button Boton(System.Windows.Input.ICommand comando) =>
                    Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        candidato => ReferenceEquals(candidato.Command, comando));
            });

    [Theory]
    [InlineData("organos")]
    [InlineData("sesiones")]
    [InlineData("resoluciones")]
    [InlineData("dignatarios")]
    [InlineData("multas")]
    public Task Gobierno_OrdenaListadoRespaldoYAcciones(string pantalla) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal => pantalla switch
            {
                "organos" => Vincular(new PantallaRegistroOrganoViewModel(canal), new PantallaRegistroOrgano()),
                "sesiones" => Vincular(new PantallaRegistroSesionViewModel(canal), new PantallaRegistroSesion()),
                "resoluciones" => Vincular(new PantallaAdoptarResolucionViewModel(canal), new PantallaAdoptarResolucion()),
                "dignatarios" => Vincular(new PantallaDignatariosYRequisitosViewModel(canal), new PantallaDignatariosYRequisitos()),
                "multas" => Vincular(new PantallaMultasSociosViewModel(canal), new PantallaMultasSocios()),
                _ => throw new ArgumentOutOfRangeException(nameof(pantalla))
            },
            vista =>
            {
                switch (vista.DataContext)
                {
                    case PantallaRegistroOrganoViewModel m:
                        var tablaOrganos = Assert.Single(vista.GetLogicalDescendants()
                            .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>().Distinct());
                        Assert.True(Assert.IsType<Grid>(tablaOrganos.Encabezado).ColumnDefinitions[3].Width.IsStar);
                        Assert.Same(m.BuscarOrganosCommand, Assert.Single(vista.GetVisualDescendants().OfType<BarraFiltros>()).ComandoBuscar);
                        break;
                    case PantallaRegistroSesionViewModel m:
                        var tablaSesiones = Assert.Single(vista.GetLogicalDescendants()
                            .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>().Distinct());
                        var asistencia = Assert.Single(Assert.IsType<Grid>(tablaSesiones.Encabezado).Children.OfType<TextBlock>(),
                            texto => texto.Text == "ASISTENCIA");
                        Assert.Equal(Avalonia.Media.TextAlignment.Right, asistencia.TextAlignment);
                        Assert.Same(m.BuscarSesionesCommand, Assert.Single(vista.GetVisualDescendants().OfType<BarraFiltros>()).ComandoBuscar);
                        break;
                    case PantallaAdoptarResolucionViewModel m:
                        var acta = Assert.IsType<WrapPanel>(Boton(m.ElegirActaCommand).Parent);
                        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, acta.HorizontalAlignment);
                        Assert.Same(acta, Boton(m.QuitarActaCommand).Parent);
                        break;
                    case PantallaDignatariosYRequisitosViewModel m:
                        var resultado = Assert.IsType<Border>(vista.FindControl<Border>("ResultadoRequisitos"));
                        var buscar = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                        Assert.Same(m.ConsultarRequisitosCommand, buscar.ComandoBuscar);
                        Assert.DoesNotContain(buscar, resultado.GetVisualDescendants());
                        break;
                    case PantallaMultasSociosViewModel m:
                        AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(vista, "Causal estatutaria *");
                        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, Boton(m.SolicitarMultaCommand).HorizontalAlignment);
                        break;
                }

                Button Boton(System.Windows.Input.ICommand comando) =>
                    Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        candidato => ReferenceEquals(candidato.Command, comando));
            });

    [Theory]
    [InlineData("senales")]
    [InlineData("alertas")]
    [InlineData("ros")]
    [InlineData("resu")]
    public Task Prevencion_DaEspacioALasSenalesYSeparaLaConsultaDelResultado(string pantalla) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal => pantalla switch
            {
                "senales" => Vincular(new PantallaSenalesAlertaViewModel(canal), new PantallaSenalesAlerta()),
                "alertas" => Vincular(new PantallaAlertasLavadoViewModel(canal), new PantallaAlertasLavado()),
                "ros" => Vincular(new PantallaReportesRosViewModel(canal), new PantallaReportesRos()),
                "resu" => Vincular(new PantallaReportesResuViewModel(canal), new PantallaReportesResu()),
                _ => throw new ArgumentOutOfRangeException(nameof(pantalla))
            },
            vista =>
            {
                if (vista.DataContext is PantallaSenalesAlertaViewModel senales)
                {
                    var tabla = Assert.IsType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>(
                        vista.FindControl<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>("TablaSenalesAlerta"));
                    var cabecera = Assert.IsType<Grid>(tabla.Encabezado);
                    Assert.True(cabecera.ColumnDefinitions[1].Width.Value > cabecera.ColumnDefinitions[2].Width.Value);
                    var filtros = Assert.Single(vista.GetVisualDescendants().OfType<BarraFiltros>());
                    Assert.Same(senales.BuscarElementosCommand, filtros.ComandoBuscar);
                    return;
                }

                var resultado = Assert.IsType<Border>(vista.FindControl<Border>("ResultadoConsulta"));
                System.Windows.Input.ICommand consulta = vista.DataContext switch
                {
                    PantallaAlertasLavadoViewModel m => m.ConsultarAlertasCommand,
                    PantallaReportesRosViewModel m => m.ConsultarRosCommand,
                    PantallaReportesResuViewModel m => m.ConsultarResuCommand,
                    _ => throw new InvalidOperationException("Modelo de prueba no previsto.")
                };
                var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    candidato => ReferenceEquals(candidato.Command, consulta));
                Assert.DoesNotContain(boton, resultado.GetVisualDescendants());
            });

    [Theory]
    [InlineData("plan")]
    [InlineData("diligencia")]
    [InlineData("factores")]
    [InlineData("listas")]
    public Task Prevencion_OrdenaConsultaCapturaYTablas(string pantalla) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal => pantalla switch
            {
                "plan" => Vincular(new PantallaOficialYPlanPrevencionViewModel(canal), new PantallaOficialYPlanPrevencion()),
                "diligencia" => Vincular(new PantallaDebidaDiligenciaYLicitudViewModel(canal), new PantallaDebidaDiligenciaYLicitud()),
                "factores" => Vincular(new PantallaFactoresRiesgoViewModel(canal), new PantallaFactoresRiesgo()),
                "listas" => Vincular(new PantallaListasControlViewModel(canal), new PantallaListasControl()),
                _ => throw new ArgumentOutOfRangeException(nameof(pantalla))
            },
            vista =>
            {
                switch (vista.DataContext)
                {
                    case PantallaOficialYPlanPrevencionViewModel m:
                        var resultado = Assert.IsType<Border>(vista.FindControl<Border>("ResultadoPlanes"));
                        Assert.DoesNotContain(resultado.GetVisualDescendants().OfType<Button>(),
                            boton => ReferenceEquals(boton.Command, m.ConsultarPlanesCommand));
                        Assert.Contains(vista.GetVisualDescendants().OfType<Button>(),
                            boton => ReferenceEquals(boton.Command, m.ConsultarPlanesCommand));
                        break;
                    case PantallaDebidaDiligenciaYLicitudViewModel m:
                        AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(vista, "Tipo de diligencia *");
                        var iniciar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                            boton => ReferenceEquals(boton.Command, m.IniciarDiligenciaCommand));
                        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, iniciar.HorizontalAlignment);
                        break;
                    default:
                        var tabla = Assert.Single(vista.GetLogicalDescendants()
                            .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>().Distinct());
                        var encabezado = Assert.IsType<Grid>(tabla.Encabezado).Children.OfType<TextBlock>();
                        Assert.Equal(Avalonia.Media.TextAlignment.Right, encabezado.Last().TextAlignment);
                        break;
                }
            });

    [Theory]
    [InlineData("solicitud")]
    [InlineData("comite")]
    [InlineData("garantias")]
    [InlineData("cobranza")]
    public Task Credito_ConservaAccionesYOrdenaLosDatosDeRevision(string pantalla) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal => pantalla switch
            {
                "solicitud" => Vincular(new PantallaSolicitudCreditoViewModel(canal) { IndicePestana = 1 }, new PantallaSolicitudCredito()),
                "comite" => Vincular(new PantallaComiteYDesembolsoViewModel(canal) { IndicePestana = 1 }, new PantallaComiteYDesembolso()),
                "garantias" => Vincular(new PantallaGarantiasYGarantesViewModel(canal), new PantallaGarantiasYGarantes()),
                "cobranza" => Vincular(new PantallaCobranzaYPrecancelacionViewModel(canal), new PantallaCobranzaYPrecancelacion()),
                _ => throw new ArgumentOutOfRangeException(nameof(pantalla))
            },
            vista =>
            {
                if (vista.DataContext is PantallaSolicitudCreditoViewModel solicitud)
                {
                    var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        candidato => ReferenceEquals(candidato.Command, solicitud.ElegirDocumentoExpedienteCommand));
                    Assert.IsType<WrapPanel>(boton.Parent);
                    return;
                }

                var (titulo, comando) = vista.DataContext switch
                {
                    PantallaComiteYDesembolsoViewModel m => ("CUOTA", (System.Windows.Input.ICommand)m.ConcederCreditoCommand),
                    PantallaGarantiasYGarantesViewModel m => ("AVALÚO", m.RevaluarGarantiaRealCommand),
                    PantallaCobranzaYPrecancelacionViewModel m => ("VENCIDO", m.ConsultarMoraCommand),
                    _ => throw new InvalidOperationException("Modelo de prueba no previsto.")
                };
                var encabezado = Assert.Single(vista.GetLogicalDescendants()
                    .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>().Distinct()
                    .SelectMany(tabla => Assert.IsType<Grid>(tabla.Encabezado).Children.OfType<TextBlock>()),
                    texto => texto.Text == titulo);
                Assert.Equal(Avalonia.Media.TextAlignment.Right, encabezado.TextAlignment);
                Assert.Contains(vista.GetVisualDescendants(), control => control switch
                {
                    Button boton => ReferenceEquals(boton.Command, comando),
                    SICAFIN.Escritorio.Controles.Diseno.BarraFiltros filtros => ReferenceEquals(filtros.ComandoBuscar, comando),
                    _ => false
                });
            });

    [Theory]
    [InlineData("normas", "Normas encontradas")]
    [InlineData("manual", "Manual consultado")]
    [InlineData("productos", "Productos encontrados")]
    public Task Regulacion_SeparaResultadoYConservaConsulta(string pantalla, string titulo) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal => pantalla switch
            {
                "normas" => Vincular(new PantallaNormasYAlertasViewModel(canal), new PantallaNormasYAlertas()),
                "manual" => Vincular(new PantallaManualCreditoViewModel(canal), new PantallaManualCredito()),
                "productos" => Vincular(new PantallaProductosCreditoViewModel(canal), new PantallaProductosCredito()),
                _ => throw new ArgumentOutOfRangeException(nameof(pantalla))
            },
            vista =>
            {
                var resultado = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaResultado"));
                Assert.Contains(resultado.GetVisualDescendants().OfType<TextBlock>(), texto => texto.Text == titulo);
                switch (vista.DataContext)
                {
                    case PantallaManualCreditoViewModel modelo:
                        var busqueda = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                        Assert.Same(modelo.ConsultarManualCommand, busqueda.ComandoBuscar);
                        Assert.DoesNotContain(busqueda, resultado.GetVisualDescendants());
                        break;
                    case PantallaNormasYAlertasViewModel modelo:
                        VerificarBoton(modelo.ConsultarNormasCommand);
                        break;
                    case PantallaProductosCreditoViewModel modelo:
                        VerificarBoton(modelo.ConsultarProductosCommand);
                        break;
                }

                void VerificarBoton(System.Windows.Input.ICommand comando)
                {
                    var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        candidato => ReferenceEquals(candidato.Command, comando));
                    Assert.DoesNotContain(boton, resultado.GetVisualDescendants());
                }
            });

    [Theory]
    [InlineData("auditorias", "Hallazgos de la auditoría")]
    [InlineData("planes", "Plan y seguimiento")]
    [InlineData("integridad", "Resultado de la verificación")]
    public Task Auditoria_SeparaConsultaYResultadoSinCambiarElComando(string pantalla, string titulo) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal => pantalla switch
            {
                "auditorias" => Vincular(new PantallaAuditoriasYHallazgosViewModel(canal), new PantallaAuditoriasYHallazgos()),
                "planes" => Vincular(new PantallaPlanesAccionAuditoriaViewModel(canal), new PantallaPlanesAccionAuditoria()),
                "integridad" => Vincular(new PantallaIntegridadAuditoriaViewModel(canal), new PantallaIntegridadAuditoria()),
                _ => throw new ArgumentOutOfRangeException(nameof(pantalla))
            },
            vista =>
            {
                var resultado = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaResultado"));
                Assert.Contains(resultado.GetVisualDescendants().OfType<TextBlock>(), texto => texto.Text == titulo);
                switch (vista.DataContext)
                {
                    case PantallaAuditoriasYHallazgosViewModel modelo:
                        VerificarBusqueda(modelo.ConsultarAuditoriaCommand);
                        break;
                    case PantallaPlanesAccionAuditoriaViewModel modelo:
                        VerificarBusqueda(modelo.ConsultarPlanCommand);
                        break;
                    case PantallaIntegridadAuditoriaViewModel modelo:
                        var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                            candidato => ReferenceEquals(candidato.Command, modelo.VerificarIntegridadCommand));
                        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
                        Assert.DoesNotContain(boton, resultado.GetVisualDescendants());
                        break;
                }

                void VerificarBusqueda(System.Windows.Input.ICommand comando)
                {
                    var busqueda = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                    Assert.Same(comando, busqueda.ComandoBuscar);
                    Assert.DoesNotContain(busqueda, resultado.GetVisualDescendants());
                }
            });

    [Fact]
    public Task VistaPreviaDistingueNoConsultadaDeConsultaSinFilas() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes(vistaPreviaVacia: true);
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-reportes");
            using var modelo = new PantallaReportesContablesViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.EstablecerAutorizacion(puedeBasicos: false, puedeOtros: false, puedeStreaming: true);
            var vista = new PantallaReportesContables { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var estado = Assert.Single(vista.GetVisualDescendants().OfType<EstadoVacio>());
                Assert.Equal("Sin vista previa cargada", estado.Titulo);
                Assert.Contains("Vista previa", estado.Mensaje, StringComparison.Ordinal);

                await modelo.ConsultarStreamingCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("ConsultarReporteContable", Assert.Single(transporte.Metodos));
                Assert.True(modelo.PaginadorStreaming.Vacio);
                Assert.Equal("Sin resultados en la vista previa", estado.Titulo);
                Assert.Contains("filtros", estado.Mensaje, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task Reportes_AlineaAccionesYConservaConsultaYParejaDeExportacionPorPestania() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaReportesContablesViewModel(canal);
                modelo.EstablecerAutorizacion(puedeBasicos: true, puedeOtros: true, puedeStreaming: true);
                return (modelo, new PantallaReportesContables { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaReportesContablesViewModel>(vista.DataContext);
                Verificar(0, modelo.ConsultarBasicoCommand, modelo.ExportarBasicoPdfCommand, modelo.ExportarBasicoExcelCommand);
                Verificar(1, modelo.ConsultarOtroCommand, modelo.ExportarOtroPdfCommand, modelo.ExportarOtroExcelCommand);
                Verificar(2, modelo.ConsultarStreamingCommand, modelo.ExportarStreamingPdfCommand, modelo.ExportarStreamingExcelCommand);

                void Verificar(int indice, System.Windows.Input.ICommand consulta, System.Windows.Input.ICommand pdf,
                    System.Windows.Input.ICommand excel)
                {
                    modelo.IndicePestana = indice;
                    Dispatcher.UIThread.RunJobs();
                    var botones = vista.GetVisualDescendants().OfType<Button>().ToArray();
                    var accionConsulta = Assert.Single(botones, control => ReferenceEquals(control.Command, consulta));
                    var accionPdf = Assert.Single(botones, control => ReferenceEquals(control.Command, pdf));
                    var accionExcel = Assert.Single(botones, control => ReferenceEquals(control.Command, excel));
                    var barra = Assert.IsType<WrapPanel>(accionConsulta.Parent);
                    Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, barra.HorizontalAlignment);
                    var exportaciones = Assert.IsType<Avalonia.Controls.Primitives.UniformGrid>(accionPdf.Parent);
                    Assert.Same(exportaciones, accionExcel.Parent);
                    Assert.Same(barra, exportaciones.Parent);
                    Assert.Equal(2, exportaciones.Columns);
                    AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(vista,
                        indice == 1 ? "Fecha de corte (DD/MM/AAAA, opcional)" : "Fecha de corte (DD/MM/AAAA)");
                }
            });

    [Fact]
    public Task VistaPrevia_SeparaFiltrosYResultadoConDatosDeLaConsulta() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-reportes");
            using var modelo = new PantallaReportesContablesViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.EstablecerAutorizacion(puedeBasicos: false, puedeOtros: false, puedeStreaming: true);
            var vista = new PantallaReportesContables { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1080, Height = 820 };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var filtros = Assert.IsType<Border>(vista.FindControl<Border>("FiltrosVistaPrevia"));
                var resultado = Assert.IsType<Border>(vista.FindControl<Border>("ResultadoVistaPrevia"));
                Assert.Same(filtros.Parent, resultado.Parent);
                Assert.Contains(filtros.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.ConsultarStreamingCommand));

                var resumen = Assert.Single(resultado.GetLogicalDescendants().OfType<SelectableTextBlock>());
                var tabla = Assert.Single(resultado.GetLogicalDescendants()
                    .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>().Distinct());
                Assert.False(resumen.IsVisible);
                Assert.False(tabla.IsVisible);

                await modelo.ConsultarStreamingCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("ConsultarReporteContable", Assert.Single(transporte.Metodos));
                Assert.True(resumen.IsVisible);
                Assert.Contains("Balance de Comprobación", resumen.Text, StringComparison.Ordinal);
                Assert.Contains("01/12/2026", resumen.Text, StringComparison.Ordinal);
                Assert.True(tabla.IsVisible);
                var filas = Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>());
                var fila = Assert.IsType<FilaReporteTabular>(Assert.Single(filas.Items));
                Assert.Equal("Código: 1101", fila.Contenido);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task VistaPreviaConNivelFueraDeRangoNoConsultaAlServicio() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-reportes");
            using var modelo = new PantallaReportesContablesViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.NivelStreamingTexto = "10";

            await modelo.ConsultarStreamingCommand.ExecuteAsync(null);

            Assert.Empty(transporte.Metodos);
            Assert.Contains("entre 1 y 9", modelo.Mensaje);
        });

    [Fact]
    public Task AsientoManualMantieneIdentificadosDebeYHaberConImportesCargados() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaAsientosContablesViewModel(canal);
            modelo.DebeLineaTexto = "21.50";
            modelo.HaberLineaTexto = "7.25";
            var vista = new PantallaAsientosContables { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var campos = vista.GetVisualDescendants().OfType<TextBox>().ToArray();
                var debe = Assert.Single(campos, campo => campo.Text == "21.50");
                var haber = Assert.Single(campos, campo => campo.Text == "7.25");
                Assert.Equal("Debe (USD)", Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(debe)).Text);
                Assert.Equal("Haber (USD)", Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(haber)).Text);
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Glosa descriptiva", "Identificador de cuenta contable", "Identificador de socio (opcional)",
                    "Referencia (opcional)");
                var totales = Assert.IsAssignableFrom<Control>(vista.FindControl<Control>("TotalesAsientoManual"));
                Assert.Contains(totales.GetVisualDescendants().OfType<TextBlock>(), texto => texto.Text == modelo.EstadoCuadreTexto);
                var registrar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.RegistrarAsientoManualCommand));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, registrar.HorizontalAlignment);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task SeparacionRoles_ContadorCajeroAuditorYOficialRespetanPermisosContables() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using (var compContador = new Composicion(new TransporteAcceso(
                "CONTADOR",
                "d8.mantener_plan_de_cuentas_y_matriz_contable",
                "d8.registrar_asiento_manual", "d8.corregir_asiento",
                "d8.cuadrar_auxiliares_con_la_contabilidad", "d8.cerrar_periodo_contable",
                "d8.cerrar_ejercicio_y_abrir_el_siguiente", "d8.liquidar_rol_de_pagos",
                "d8.elaborar_presupuesto_y_seguir_su_ejecucion", "d8.registrar_nota_de_debito_o_de_credito",
                "d9.conciliar_cuenta_bancaria", "d9.registrar_inversion",
                "d7.calificar_y_provisionar_cartera", "d7.calificar_otros_activos_de_riesgo",
                "d7.elaborar_informe_de_calificacion", "d7.castigar_credito",
                "d10.consultar_reportes_contables_basicos", "d10.consultar_otros_reportes_contables",
                "d10.emitir_estados_financieros", "d10.configurar_estructuras_de_reporte",
                "d10.generar_estructura_y_registrar_su_envio_manual")))
            {
                await AutenticarAsync(compContador);
                var pantallas = compContador.ModeloPrincipal.Pantallas;
                Assert.Contains(pantallas, p => p is PantallaContabilidadViewModel);
                Assert.Contains(pantallas, p => p is PantallaAsientosContablesViewModel);
                Assert.Contains(pantallas, p => p is PantallaCuadreAuxiliaresViewModel);
                Assert.Contains(pantallas, p => p is PantallaCierresContablesViewModel);
                Assert.Contains(pantallas, p => p is PantallaNominaViewModel);
                Assert.Contains(pantallas, p => p is PantallaPresupuestoViewModel);
                Assert.Contains(pantallas, p => p is PantallaNotasDebitoCreditoViewModel);
                Assert.Contains(pantallas, p => p is PantallaEntidadesYCuentasViewModel);
                Assert.Contains(pantallas, p => p is PantallaConciliacionBancariaViewModel);
                Assert.Contains(pantallas, p => p is PantallaInversionesViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaOrdenesTesoreriaViewModel);
                Assert.Contains(pantallas, p => p is PantallaCalificacionYProvisionesViewModel);
                Assert.Contains(pantallas, p => p is PantallaCastigoCreditoViewModel);
                Assert.Contains(pantallas, p => p is PantallaReportesContablesViewModel);
                Assert.Contains(pantallas, p => p is PantallaEstadosFinancierosViewModel);
                var est = Assert.Single(pantallas.OfType<PantallaEstructurasReporteViewModel>());
                Assert.True(est.PuedeListar);
                Assert.True(est.PuedeConfigurar);
                Assert.True(est.PuedePrepararYEnviar);
            }

            using (var compCajero = new Composicion(new TransporteAcceso(
                "CAJERO",
                "d9.registrar_orden_de_pago", "d9.registrar_orden_de_ingreso")))
            {
                await AutenticarAsync(compCajero);
                var pantallas = compCajero.ModeloPrincipal.Pantallas;
                var ordenes = Assert.Single(pantallas.OfType<PantallaOrdenesTesoreriaViewModel>());
                Assert.True(ordenes.PuedeOrdenPago);
                Assert.True(ordenes.PuedeOrdenIngreso);
                Assert.Single(compCajero.ModeloPrincipal.PantallasMenuContabilidad);
            }

            using (var compAuditor = new Composicion(new TransporteAcceso(
                "AUDITOR",
                "d10.consultar_reportes_contables_basicos",
                "d8.registrar_asiento_manual",
                "d9.conciliar_cuenta_bancaria",
                "d7.calificar_y_provisionar_cartera",
                "d7.castigar_credito",
                "d10.emitir_estados_financieros",
                "d10.configurar_estructuras_de_reporte")))
            {
                await AutenticarAsync(compAuditor);
                var pantallas = compAuditor.ModeloPrincipal.Pantallas;
                Assert.DoesNotContain(pantallas, p => p is PantallaAsientosContablesViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaConciliacionBancariaViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaCalificacionYProvisionesViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaCastigoCreditoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaEstadosFinancierosViewModel);

                var rep = Assert.Single(pantallas.OfType<PantallaReportesContablesViewModel>());
                Assert.True(rep.PuedeBasicos);
                Assert.False(rep.PuedeOtros);
                Assert.True(rep.PuedeStreaming);

                var est = Assert.Single(pantallas.OfType<PantallaEstructurasReporteViewModel>());
                Assert.True(est.PuedeListar);
                Assert.False(est.PuedeConfigurar);
                Assert.False(est.PuedePrepararYEnviar);
            }

            using (var compAuditorSinPermisoReportes = new Composicion(new TransporteAcceso("AUDITOR")))
            {
                await AutenticarAsync(compAuditorSinPermisoReportes);
                var pantallas = compAuditorSinPermisoReportes.ModeloPrincipal.Pantallas;
                Assert.DoesNotContain(pantallas, p => p is PantallaReportesContablesViewModel);
                var est = Assert.Single(pantallas.OfType<PantallaEstructurasReporteViewModel>());
                Assert.True(est.PuedeListar);
                Assert.False(est.PuedeConfigurar);
                Assert.False(est.PuedePrepararYEnviar);
            }

            using (var compOficial = new Composicion(new TransporteAcceso(
                "OFICIAL_CREDITO",
                "d5.recibir_solicitud_de_credito")))
            {
                await AutenticarAsync(compOficial);
                Assert.Empty(compOficial.ModeloPrincipal.PantallasMenuContabilidad);
            }
        });

    [Fact]
    public Task RecorridoCompleto_CuarentaYCuatroOperacionesContabilidadTesoreriaRiesgoYReportes() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-fase4");
            var actorId = Guid.CreateVersion7();
            canal.Operativo.UltimoPeriodoContableId = transporte.PeriodoId;
            canal.Operativo.UltimoEjercicioId = transporte.EjercicioId;
            canal.Operativo.UltimoSocioId = transporte.SocioId;
            canal.Operativo.UltimoCreditoId = transporte.CreditoId;
            canal.Operativo.TurnoActivoId = transporte.TurnoId;

            // --- D8.1 Asientos contables (5 RPCs) ---
            using var asientosVm = new PantallaAsientosContablesViewModel(canal);
            asientosVm.CambiarUsuario(actorId);
            asientosVm.PrecargarDesdeSesionCommand.Execute(null);
            asientosVm.FechaAsiento = "2026-12-01";
            asientosVm.GlosaAsiento = "Ajuste por provisión mensual";

            asientosVm.CuentaLineaId = transporte.CuentaContableId;
            asientosVm.DebeLineaTexto = "100.00";
            asientosVm.HaberLineaTexto = "0.00";
            asientosVm.AgregarLineaAsientoCommand.Execute(null);

            asientosVm.CuentaLineaId = transporte.CuentaContable2Id;
            asientosVm.DebeLineaTexto = "0.00";
            asientosVm.HaberLineaTexto = "50.00";
            asientosVm.AgregarLineaAsientoCommand.Execute(null);
            await asientosVm.RegistrarAsientoManualCommand.ExecuteAsync(null);
            Assert.DoesNotContain("RegistrarAsientoManual", transporte.Metodos); // descuadrado

            asientosVm.CuentaLineaId = transporte.CuentaContable2Id;
            asientosVm.DebeLineaTexto = "0.00";
            asientosVm.HaberLineaTexto = "50.00";
            asientosVm.AgregarLineaAsientoCommand.Execute(null);
            await asientosVm.RegistrarAsientoManualCommand.ExecuteAsync(null);
            Assert.Equal(transporte.AsientoId, canal.Operativo.UltimoAsientoId);
            Assert.Single(asientosVm.PaginadorAsientos.Elementos);

            await asientosVm.AprobarAsientoManualCommand.ExecuteAsync(null);
            asientosVm.MotivoRechazo = "Sustento incompleto";
            await asientosVm.RechazarAsientoManualCommand.ExecuteAsync(null);
            asientosVm.MotivoReverso = "Error en cuenta auxiliar";
            await asientosVm.CorregirAsientoCommand.ExecuteAsync(null);
            await asientosVm.AprobarReversoAsientoCommand.ExecuteAsync(null);

            // --- D8.2 Cuadre auxiliares (1 RPC) ---
            using var cuadreVm = new PantallaCuadreAuxiliaresViewModel(canal);
            cuadreVm.CambiarUsuario(actorId);
            cuadreVm.FechaCorte = "2026-12-01";
            await cuadreVm.CuadrarAuxiliaresCommand.ExecuteAsync(null);
            Assert.Equal(8, cuadreVm.PaginadorPartidas.Elementos.Count);
            Assert.Equal(2, cuadreVm.PaginadorPartidas.TotalPaginas);

            // --- D8.3 Cierres contables (3 RPCs + invalidación) ---
            using var cierresVm = new PantallaCierresContablesViewModel(canal);
            cierresVm.CambiarUsuario(actorId);
            cierresVm.PrecargarDesdeSesionCommand.Execute(null);
            cierresVm.CerrarPeriodoContableCommand.Execute(null);
            Assert.True(cierresVm.MostrarConfirmacion);
            await cierresVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("2026-11", cierresVm.ResumenCierrePeriodo);

            cierresVm.PctReservaTexto = "15.00";
            await cierresVm.ConsultarPropuestaCierreCommand.ExecuteAsync(null);
            Assert.True(cierresVm.TienePropuestaVigente);

            // Cambiar parámetro invalida la propuesta y bloquea aprobación hasta recalcular.
            cierresVm.PctReservaTexto = "20.00";
            Assert.False(cierresVm.TienePropuestaVigente);
            cierresVm.AprobarCierreEjercicioCommand.Execute(null);
            Assert.False(cierresVm.MostrarConfirmacion);
            Assert.DoesNotContain("AprobarCierreEjercicio", transporte.Metodos);

            await cierresVm.ConsultarPropuestaCierreCommand.ExecuteAsync(null);
            Assert.True(cierresVm.TienePropuestaVigente);
            cierresVm.AprobarCierreEjercicioCommand.Execute(null);
            Assert.True(cierresVm.MostrarConfirmacion);
            await cierresVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("CERRADO", cierresVm.ResumenAprobacionEjercicio);

            // --- D8.4 Nómina (2 RPCs) ---
            using var nominaVm = new PantallaNominaViewModel(canal);
            nominaVm.CambiarUsuario(actorId);
            nominaVm.PeriodoNominaId = transporte.PeriodoId;
            nominaVm.EmpleadoAjusteId = Guid.CreateVersion7().ToString("D");
            nominaVm.ConceptoAjusteId = Guid.CreateVersion7().ToString("D");
            nominaVm.ValorAjusteTexto = "45.00";
            nominaVm.AgregarAjusteNominaCommand.Execute(null);
            await nominaVm.LiquidarRolDePagosCommand.ExecuteAsync(null);
            Assert.Equal(transporte.RolPagosId, canal.Operativo.UltimoRolPagosId);

            nominaVm.AprobarRolDePagosCommand.Execute(null);
            Assert.True(nominaVm.MostrarConfirmacion);
            await nominaVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("COMP-ROL-01", nominaVm.ResumenAprobacion);

            // --- D8.5 Presupuesto (3 RPCs) ---
            using var presVm = new PantallaPresupuestoViewModel(canal);
            presVm.CambiarUsuario(actorId);
            presVm.EjercicioEjecucionId = transporte.EjercicioId;
            presVm.EjercicioRegistroId = transporte.EjercicioId;
            presVm.EjercicioReformaId = transporte.EjercicioId;
            presVm.ResolucionRegistroId = transporte.ResolucionId;
            presVm.CuentaPartidaId = transporte.CuentaContableId;
            presVm.MesPartidaTexto = "1";
            presVm.ValorPartidaTexto = "1500.00";
            presVm.AgregarPartidaPresupuestoCommand.Execute(null);
            await presVm.RegistrarPresupuestoCommand.ExecuteAsync(null);

            presVm.ResolucionReformaId = transporte.ResolucionId;
            presVm.CuentaReformaId = transporte.CuentaContableId;
            presVm.MesReformaTexto = "1";
            presVm.NuevoValorReformaTexto = "1800.00";
            presVm.MotivoReforma = "Ajuste operativo";
            await presVm.ReformarPresupuestoCommand.ExecuteAsync(null);
            await presVm.ConsultarEjecucionPresupuestoCommand.ExecuteAsync(null);
            Assert.Single(presVm.PaginadorEjecucion.Elementos);

            // --- D8.6 Notas débito/crédito (1 RPC, doble firma) ---
            using var notasVm = new PantallaNotasDebitoCreditoViewModel(canal);
            notasVm.CambiarUsuario(actorId);
            notasVm.NumeroCuenta = "AHO-0001";
            notasVm.TipoNota = "CREDITO";
            notasVm.MontoTexto = "120.00";
            notasVm.Motivo = "Reajuste de comisión";
            notasVm.RegistrarNotaCommand.Execute(null);
            Assert.True(notasVm.MostrarConfirmacion);
            await notasVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Pendiente de doble firma", notasVm.ResumenNota);

            notasVm.RegistrarNotaCommand.Execute(null);
            await notasVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("COMP-NOTA-01", notasVm.ResumenNota);

            // --- D9 Tesorería (9 RPCs) ---
            using var entidadesVm = new PantallaEntidadesYCuentasViewModel(canal);
            entidadesVm.CambiarUsuario(actorId);
            entidadesVm.PersonaEntidadId = Guid.CreateVersion7().ToString("D");
            entidadesVm.CodigoEntidad = "BCO-01";
            await entidadesVm.RegistrarOActualizarEntidadSfnCommand.ExecuteAsync(null);
            Assert.Equal(transporte.EntidadSfnId, canal.Operativo.UltimaEntidadSfnId);

            entidadesVm.CuentaContableId = transporte.CuentaContableId;
            entidadesVm.NumeroCuenta = "2100456789";
            entidadesVm.FirmasAutorizadas = "Gerencia y Contabilidad";
            await entidadesVm.RegistrarCuentaInstitucionalCommand.ExecuteAsync(null);
            Assert.Equal(transporte.CuentaInstId, canal.Operativo.UltimaCuentaInstitucionalId);

            using var conciliacionVm = new PantallaConciliacionBancariaViewModel(canal);
            conciliacionVm.CambiarUsuario(actorId);
            conciliacionVm.PrecargarDesdeSesionCommand.Execute(null);
            conciliacionVm.FechaMovimiento = "2026-12-01";
            conciliacionVm.ValorMovimientoTexto = "500.00";
            conciliacionVm.ReferenciaMovimiento = "DEP-BCO-01";
            conciliacionVm.AgregarMovimientoBancoCommand.Execute(null);
            await conciliacionVm.RegistrarMovimientosBancariosCommand.ExecuteAsync(null);

            conciliacionVm.PeriodoConciliacion = "2026-12";
            conciliacionVm.SaldoEstadoCuentaTexto = "2500.00";
            await conciliacionVm.ConciliarCuentaBancariaCommand.ExecuteAsync(null);
            Assert.Equal(transporte.ConciliacionId, canal.Operativo.UltimaConciliacionId);
            await conciliacionVm.ConsultarConciliacionBancariaCommand.ExecuteAsync(null);
            Assert.Contains("Cuadrada: Sí", conciliacionVm.ResumenConciliacion);

            using var inversionesVm = new PantallaInversionesViewModel(canal);
            inversionesVm.CambiarUsuario(actorId);
            inversionesVm.PrecargarDesdeSesionCommand.Execute(null);
            inversionesVm.CuentaContableId = transporte.CuentaContableId;
            inversionesVm.MontoTexto = "5000.00";
            inversionesVm.TasaTexto = "6.50";
            inversionesVm.FechaApertura = "2026-12-01";
            inversionesVm.PlazoDiasTexto = "360";
            await inversionesVm.RegistrarInversionCommand.ExecuteAsync(null);
            Assert.Equal(transporte.InversionId, canal.Operativo.UltimaInversionId);
            Assert.Equal(10, inversionesVm.PaginadorCronograma.Elementos.Count);
            Assert.Equal(2, inversionesVm.PaginadorCronograma.TotalPaginas);
            await inversionesVm.ConsultarInversionCommand.ExecuteAsync(null);

            using var ordenesVm = new PantallaOrdenesTesoreriaViewModel(canal);
            ordenesVm.CambiarUsuario(actorId);
            ordenesVm.PrecargarDesdeSesionCommand.Execute(null);
            ordenesVm.BeneficiarioNombre = "Proveedor Técnico";
            ordenesVm.ConceptoPago = "Servicio de mantenimiento";
            ordenesVm.MontoPagoTexto = "80.00";
            ordenesVm.RegistrarOrdenPagoCommand.Execute(null);
            Assert.True(ordenesVm.MostrarConfirmacion);
            await ordenesVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Pendiente doble firma", ordenesVm.ResumenOrdenPago);

            ordenesVm.RegistrarOrdenPagoCommand.Execute(null);
            await ordenesVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("COMP-OP-01", ordenesVm.ResumenOrdenPago);

            ordenesVm.QuienEntregaNombre = "Socio Aportante";
            ordenesVm.ConceptoIngreso = "Reposición caja";
            ordenesVm.MontoIngresoTexto = "150.00";
            ordenesVm.BeneficiarioFinalLicitud = "Caja Comunal";
            ordenesVm.OrigenFondosLicitud = "Efectivo";
            ordenesVm.DestinoFondosLicitud = "Tesorería";
            ordenesVm.RegistrarOrdenIngresoCommand.Execute(null);
            Assert.True(ordenesVm.MostrarConfirmacion);
            await ordenesVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("COMP-OI-01", ordenesVm.ResumenOrdenIngreso);

            // --- D7 Riesgo y provisiones (7 RPCs) ---
            using var riesgoVm = new PantallaCalificacionYProvisionesViewModel(canal);
            riesgoVm.CambiarUsuario(actorId);
            riesgoVm.FechaCorteCartera = "2026-12-01";
            await riesgoVm.CalificarCarteraCommand.ExecuteAsync(null);
            Assert.Single(riesgoVm.PaginadorCategorias.Elementos);

            riesgoVm.FechaCorteActivo = "2026-12-01";
            riesgoVm.CuentaActivoId = transporte.CuentaContableId;
            riesgoVm.SaldoActivoTexto = "1000.00";
            await riesgoVm.CalificarOtroActivoCommand.ExecuteAsync(null);

            riesgoVm.FechaCorteInforme = "2026-12-01";
            await riesgoVm.ElaborarInformeCommand.ExecuteAsync(null);
            Assert.Equal(transporte.InformeCalificacionId, canal.Operativo.UltimoInformeCalificacionId);
            await riesgoVm.ConsultarInformeCommand.ExecuteAsync(null);

            riesgoVm.FirmadoRepresentanteId = Guid.CreateVersion7().ToString("D");
            riesgoVm.ResolucionDirectivoId = transporte.ResolucionId;
            riesgoVm.ResolucionControlId = Guid.CreateVersion7().ToString("D");
            riesgoVm.ArchivoInformeId = Guid.CreateVersion7().ToString("D");
            await riesgoVm.AprobarInformeCommand.ExecuteAsync(null);

            riesgoVm.FechaPresentacionInforme = "2026-12-05";
            await riesgoVm.PresentarInformeCommand.ExecuteAsync(null);

            using var castigoVm = new PantallaCastigoCreditoViewModel(canal);
            castigoVm.CambiarUsuario(actorId);
            castigoVm.PrecargarDesdeSesionCommand.Execute(null);
            castigoVm.ResolucionId = transporte.ResolucionId;
            castigoVm.CastigarCreditoCommand.Execute(null);
            Assert.True(castigoVm.MostrarConfirmacion);
            await castigoVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("CASTIGADO", castigoVm.ResumenCastigo);

            // --- D10 + Comun Reportes (13 RPCs) ---
            string? nombreGuardado = null;
            byte[]? bytesGuardados = null;
            var rutaTemp = Path.Combine(Path.GetTempPath(), $"sicafin-f4-{Guid.NewGuid():N}.pdf");
            try
            {
                using var reportesVm = new PantallaReportesContablesViewModel(canal);
                reportesVm.CambiarUsuario(actorId);
                reportesVm.ConectarGuardador((nombre, datos, _) =>
                {
                    nombreGuardado = nombre;
                    bytesGuardados = datos;
                    return Task.FromResult(true);
                });
                reportesVm.ConectarSelectorRuta(_ => Task.FromResult<string?>(rutaTemp));

                reportesVm.FechaCorteBasico = "2026-12-01";
                await reportesVm.ConsultarBasicoCommand.ExecuteAsync(null);
                await reportesVm.ExportarBasicoPdfCommand.ExecuteAsync(null);
                Assert.Equal("balance.pdf", nombreGuardado);
                Assert.NotNull(bytesGuardados);

                reportesVm.FechaCorteOtro = "2026-12-01";
                await reportesVm.ConsultarOtroCommand.ExecuteAsync(null);
                await reportesVm.ExportarOtroExcelCommand.ExecuteAsync(null);
                Assert.Equal("diario.xlsx", nombreGuardado);

                reportesVm.FechaCorteStreaming = "2026-12-01";
                await reportesVm.ConsultarStreamingCommand.ExecuteAsync(null);
                await reportesVm.ExportarStreamingPdfCommand.ExecuteAsync(null);
                Assert.True(File.Exists(rutaTemp));

                using var estadosVm = new PantallaEstadosFinancierosViewModel(canal);
                estadosVm.CambiarUsuario(actorId);
                estadosVm.PrecargarDesdeSesionCommand.Execute(null);
                await estadosVm.EmitirEstadoFinancieroCommand.ExecuteAsync(null);
                await estadosVm.EmitirJuegoEstadosCommand.ExecuteAsync(null);
                estadosVm.RepresentanteDignatarioId = Guid.CreateVersion7().ToString("D");
                estadosVm.FirmarEstadoFinancieroCommand.Execute(null);
                await estadosVm.ConfirmarOperacionCommand.ExecuteAsync(null);
                estadosVm.ReemplazarEstadoFinancieroCommand.Execute(null);
                await estadosVm.ConfirmarOperacionCommand.ExecuteAsync(null);

                using var estVm = new PantallaEstructurasReporteViewModel(canal);
                estVm.CambiarUsuario(actorId);
                byte[]? bytesEstructura = null;
                estVm.ConectarGuardador((_, datos, _) =>
                {
                    bytesEstructura = datos;
                    return Task.FromResult(true);
                });
                await estVm.ListarEstructurasCommand.ExecuteAsync(null);
                var filaEst = Assert.Single(estVm.PaginadorEstructuras.Elementos);
                estVm.EstructuraSeleccionada = filaEst;

                estVm.EnteId = Guid.CreateVersion7().ToString("D");
                estVm.CodigoEstructuraConfig = "C01";
                estVm.VersionManual = "2.0";
                estVm.PatronNombre = "C01_{YYYYMM}.xml";
                estVm.Aplicabilidad = "TODAS";
                estVm.VigenteDesde = "2026-01-01";
                estVm.NombreCampo = "codigo_entidad";
                estVm.DominioCampo = "TEXTO";
                estVm.OrigenCampo = "ENTIDAD";
                estVm.AgregarCampoEstructuraCommand.Execute(null);
                estVm.DescripcionRegla = "Total activos";
                estVm.AgregarReglaCuadreCommand.Execute(null);
                await estVm.ConfigurarEstructuraCommand.ExecuteAsync(null);

                estVm.PeriodoPrepararId = transporte.PeriodoId;
                estVm.ReglaValorId = "R1";
                estVm.ValorReglaTexto = "1000.00";
                estVm.AgregarValorReglaCommand.Execute(null);
                await estVm.PrepararEstructuraCommand.ExecuteAsync(null);
                Assert.True(estVm.TieneArchivoGenerado);
                await estVm.GuardarArchivoEstructuraCommand.ExecuteAsync(null);
                Assert.NotNull(bytesEstructura);
                Assert.NotEmpty(bytesEstructura);

                await estVm.RegistrarEnvioEstructuraCommand.ExecuteAsync(null);
                estVm.AcuseRecibo = "ACUSE-SEPS-2026";
                await estVm.RegistrarAcuseEstructuraCommand.ExecuteAsync(null);
            }
            finally
            {
                if (File.Exists(rutaTemp))
                {
                    File.Delete(rutaTemp);
                }
            }

            string[] rpcEsperados =
            [
                "RegistrarAsientoManual",
                "AprobarAsientoManual",
                "RechazarAsientoManual",
                "CorregirAsiento",
                "AprobarReversoAsiento",
                "CuadrarAuxiliares",
                "CerrarPeriodoContable",
                "CerrarEjercicio",
                "AprobarCierreEjercicio",
                "LiquidarRolDePagos",
                "AprobarRolDePagos",
                "RegistrarPresupuesto",
                "ReformarPresupuesto",
                "ConsultarEjecucionPresupuesto",
                "RegistrarNotaDebitoOCredito",
                "RegistrarOActualizarEntidadSfn",
                "RegistrarCuentaInstitucional",
                "RegistrarMovimientosBancarios",
                "ConciliarCuentaBancaria",
                "ConsultarConciliacionBancaria",
                "RegistrarInversion",
                "ConsultarInversion",
                "RegistrarOrdenPago",
                "RegistrarOrdenIngreso",
                "CalificarCartera",
                "CalificarOtroActivo",
                "ElaborarInformeCalificacion",
                "ConsultarInformeCalificacion",
                "AprobarInformeCalificacion",
                "PresentarInformeCalificacion",
                "CastigarCredito",
                "ConsultarReporteContableBasico",
                "ConsultarOtroReporteContable",
                "ConsultarReporteContable",
                "ExportarReporte",
                "EmitirEstadoFinanciero",
                "EmitirJuegoEstadosFinancieros",
                "FirmarEstadoFinanciero",
                "ReemplazarEstadoFinanciero",
                "ListarEstructurasReporte",
                "ConfigurarEstructuraReporte",
                "PrepararEstructura",
                "RegistrarEnvioEstructura",
                "RegistrarAcuseEstructura",
            ];
            foreach (var rpc in rpcEsperados)
            {
                Assert.Contains(rpc, transporte.Metodos);
            }
        });

    [Fact]
    public Task Asientos_EtiquetaMotivosYAgrupaAccionesSinCambiarSusComandos() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaAsientosContablesViewModel(canal);
                return (modelo, new PantallaAsientosContables { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaAsientosContablesViewModel>(vista.DataContext);
                var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
                pestanas.SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Identificador del asiento", "Justificación de excepción", "Motivo de rechazo");
                var revision = Assert.IsType<WrapPanel>(vista.FindControl<WrapPanel>("AccionesRevisionAsiento"));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, revision.HorizontalAlignment);
                Assert.Collection(revision.Children.OfType<Button>(),
                    aprobar => Assert.Same(modelo.AprobarAsientoManualCommand, aprobar.Command),
                    rechazar => Assert.Same(modelo.RechazarAsientoManualCommand, rechazar.Command));

                pestanas.SelectedIndex = 2;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Identificador del asiento", "Motivo de corrección o reverso", "Justificación de excepción al aprobar reverso");
                var reversos = Assert.IsType<WrapPanel>(vista.FindControl<WrapPanel>("AccionesReversoAsiento"));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, reversos.HorizontalAlignment);
                Assert.Collection(reversos.Children.OfType<Button>(),
                    corregir => Assert.Same(modelo.CorregirAsientoCommand, corregir.Command),
                    aprobar => Assert.Same(modelo.AprobarReversoAsientoCommand, aprobar.Command));
            });

    [Fact]
    public Task Cierres_DistinguePropuestaDeAprobacionYOrdenaLosImportes() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaCierresContablesViewModel(canal);
                return (modelo, new PantallaCierresContables { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaCierresContablesViewModel>(vista.DataContext);
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista, "Identificador del período contable", "Directorio de respaldo (opcional)");
                var cierreMensual = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.CerrarPeriodoContableCommand));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, cierreMensual.HorizontalAlignment);

                Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Identificador del ejercicio", "Base de reparto", "Identificador de resolución de asamblea (opcional)");
                var propuesta = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaPropuestaCierre"));
                var aprobacion = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaAprobacionCierre"));
                Assert.Contains(propuesta.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.ConsultarPropuestaCierreCommand));
                Assert.Contains(aprobacion.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.AprobarCierreEjercicioCommand));
                var tabla = Assert.IsType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>(
                    vista.FindControl<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>("TablaPropuestaCierre"));
                var encabezado = Assert.IsType<Grid>(tabla.Encabezado);
                Assert.Collection(encabezado.Children.OfType<TextBlock>().Skip(1),
                    baseSocio => Assert.Equal(Avalonia.Media.TextAlignment.Right, baseSocio.TextAlignment),
                    excedente => Assert.Equal(Avalonia.Media.TextAlignment.Right, excedente.TextAlignment));
            });

    [Fact]
    public Task Cuadre_DistingueLosSaldosYConservaSusAcciones() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaCuadreAuxiliaresViewModel(canal);
                return (modelo, new PantallaCuadreAuxiliares { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaCuadreAuxiliaresViewModel>(vista.DataContext);
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(vista, "Fecha de corte (DD/MM/AAAA)");
                var acciones = Assert.IsType<WrapPanel>(vista.FindControl<WrapPanel>("AccionesCuadreAuxiliares"));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, acciones.HorizontalAlignment);
                Assert.Collection(acciones.Children.OfType<Button>(),
                    limpiar => Assert.Same(modelo.LimpiarCuadreCommand, limpiar.Command),
                    ejecutar => Assert.Same(modelo.CuadrarAuxiliaresCommand, ejecutar.Command));
                var tabla = Assert.IsType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>(
                    vista.FindControl<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>("TablaCuadreAuxiliares"));
                var encabezado = Assert.IsType<Grid>(tabla.Encabezado).Children.OfType<TextBlock>().ToArray();
                Assert.Equal("AUXILIAR", encabezado[0].Text);
                Assert.Equal("SALDO AUXILIAR", encabezado[3].Text);
                Assert.All(encabezado.Skip(3).Take(3),
                    texto => Assert.Equal(Avalonia.Media.TextAlignment.Right, texto.TextAlignment));
            });

    [Theory]
    [InlineData("calificacion", "Fecha de corte (DD/MM/AAAA)")]
    [InlineData("castigo", "Identificador del crédito")]
    [InlineData("muestreo", "Fecha desde (DD/MM/AAAA) *")]
    [InlineData("politicas", "Fecha de referencia (DD/MM/AAAA)")]
    public Task Riesgo_AlineaAccionesYConservaElComandoDeCadaPantalla(string pantalla, string etiqueta) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal => pantalla switch
            {
                "calificacion" => Vincular(new PantallaCalificacionYProvisionesViewModel(canal), new PantallaCalificacionYProvisiones()),
                "castigo" => Vincular(new PantallaCastigoCreditoViewModel(canal), new PantallaCastigoCredito()),
                "muestreo" => Vincular(new PantallaRevisionCarteraAuditoriaViewModel(canal), new PantallaRevisionCarteraAuditoria()),
                "politicas" => Vincular(new PantallaPoliticasRiesgoViewModel(canal), new PantallaPoliticasRiesgo()),
                _ => throw new ArgumentOutOfRangeException(nameof(pantalla))
            },
            vista =>
            {
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<Control>(vista, etiqueta);
                System.Windows.Input.ICommand comando = vista.DataContext switch
                {
                    PantallaCalificacionYProvisionesViewModel modelo => modelo.CalificarCarteraCommand,
                    PantallaCastigoCreditoViewModel modelo => modelo.CastigarCreditoCommand,
                    PantallaRevisionCarteraAuditoriaViewModel modelo => modelo.SeleccionarMuestraCommand,
                    PantallaPoliticasRiesgoViewModel modelo => modelo.ConsultarPoliticasCommand,
                    _ => throw new InvalidOperationException("Modelo de prueba no previsto.")
                };
                var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    candidato => ReferenceEquals(candidato.Command, comando));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
            });

    private static (IDisposable, Control) PrepararOperacionTecnica(CanalServicio canal)
    {
        var modelo = new PantallaOperacionTecnicaViewModel(canal);
        modelo.EstablecerAutorizacion(true, false, false, false, false, false, false, false);
        return Vincular(modelo, new PantallaOperacionTecnica());
    }

    private static (IDisposable, Control) Vincular(IDisposable modelo, Control vista)
    {
        vista.DataContext = modelo;
        return (modelo, vista);
    }

    [Fact]
    public Task Inversiones_DistingueCronogramaYConservaElRegistroLateral() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                canal.EstablecerSesion("sesion-inversiones-qa");
                var modelo = new PantallaInversionesViewModel(canal);
                modelo.PaginadorCronograma.EstablecerFuente([
                    new FilaCuotaInversionTabla(1, "2026-12-15", 30, "USD 50,00")
                ]);
                return (modelo, new PantallaInversiones { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaInversionesViewModel>(vista.DataContext);
                var consulta = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                Assert.Same(modelo.ConsultarInversionCommand, consulta.ComandoBuscar);
                var resultado = Assert.IsType<Border>(vista.FindControl<Border>("ResultadoInversion"));
                Assert.DoesNotContain(consulta, resultado.GetVisualDescendants());
                var tabla = Assert.Single(resultado.GetVisualDescendants()
                    .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>());
                var cabecera = Assert.IsType<Grid>(tabla.Encabezado).Children.OfType<TextBlock>().ToArray();
                Assert.Equal("RENDIMIENTO ESTIMADO (USD)", cabecera[3].Text);
                Assert.Equal(Avalonia.Media.TextAlignment.Right, cabecera[3].TextAlignment);

                var abrir = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.AbrirRegistrarInversionCommand));
                Assert.True(abrir.IsEnabled);
                modelo.AbrirRegistrarInversionCommand.Execute(null);
                Assert.True(modelo.FormularioFlotanteEsLateral);
                var formulario = Assert.IsType<FormularioRegistrarInversion>(modelo.ModeloFormularioFlotante);
                Assert.Same(modelo, formulario.Pantalla);
                var panel = new PanelRegistrarInversion { DataContext = formulario };
                AsistentePresentacionAvalonia.EnVentana(panel, () =>
                {
                    var dialogo = Assert.Single(panel.GetVisualDescendants().OfType<DialogoFormulario>());
                    Assert.Same(modelo.RegistrarInversionCommand, dialogo.ComandoAceptar);
                    Assert.Same(modelo.CerrarFormularioFlotanteCommand, dialogo.ComandoCancelar);
                    AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(
                        panel, "Fecha de apertura (DD/MM/AAAA) *");
                    Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(),
                        texto => texto.Text == "Respaldo de la inversión");
                }, ancho: 620, alto: 760);
            });

    [Fact]
    public Task Conciliacion_DistingueElLoteDelResultadoYConservaLaSeleccion() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaConciliacionBancariaViewModel(canal);
                modelo.MovimientosEntrada.Add(new("CREDITO", "2026-12-01", 12000, "USD 120,00", "REF-QA-01", string.Empty));
                modelo.MovimientosEntrada.Add(new("DEBITO", "2026-12-02", 1500, "USD 15,00", "REF-QA-02", string.Empty));
                return (modelo, new PantallaConciliacionBancaria { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaConciliacionBancariaViewModel>(vista.DataContext);
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(vista, "Fecha del movimiento (DD/MM/AAAA)");
                var lote = Assert.IsType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>(
                    vista.FindControl<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>("TablaLoteBancario"));
                VerificarValor(lote);
                var lista = Assert.Single(lote.GetVisualDescendants().OfType<ListBox>());
                var primero = modelo.MovimientosEntrada[0];
                var segundo = modelo.MovimientosEntrada[1];
                lista.SelectedItem = primero;
                Assert.Same(primero, modelo.MovimientoSeleccionado);
                modelo.QuitarMovimientoBancoCommand.Execute(null);
                Assert.Same(segundo, Assert.Single(modelo.MovimientosEntrada));
                Assert.Null(modelo.MovimientoSeleccionado);

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                var buscar = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                Assert.Same(modelo.ConsultarConciliacionBancariaCommand, buscar.ComandoBuscar);
                var resultado = Assert.IsType<Border>(vista.FindControl<Border>("ResultadoConciliacion"));
                Assert.DoesNotContain(buscar, resultado.GetVisualDescendants());
                VerificarValor(Assert.Single(resultado.GetLogicalDescendants()
                    .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>().Distinct()));

                static void VerificarValor(SICAFIN.Escritorio.Controles.Tablas.TablaEstandar tabla)
                {
                    var encabezado = Assert.IsType<Grid>(tabla.Encabezado).Children.OfType<TextBlock>().ToArray();
                    Assert.Equal("VALOR (USD)", encabezado[2].Text);
                    Assert.Equal(Avalonia.Media.TextAlignment.Right, encabezado[2].TextAlignment);
                }
            });

    [Fact]
    public Task EntidadesYCuentas_IdentificaLaOperacionYConservaLaSeleccionDeEntidad() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaEntidadesYCuentasViewModel(canal);
                modelo.PaginadorEntidades.EstablecerFuente([
                    new FilaEntidadSfnTabla("SFN-QA-01", "PERSONA-QA-01", "BANCO", "BAN-QA", "Registrada")
                ]);
                return (modelo, new PantallaEntidadesYCuentas { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaEntidadesYCuentasViewModel>(vista.DataContext);
                var tabla = Assert.Single(vista.GetLogicalDescendants()
                    .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>().Distinct(),
                    control => control.IsEffectivelyVisible);
                var encabezado = Assert.IsType<Grid>(tabla.Encabezado).Children.OfType<TextBlock>().ToArray();
                Assert.Equal("OPERACIÓN", encabezado[3].Text);
                var lista = Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>());
                var entidad = Assert.Single(modelo.PaginadorEntidades.Elementos);
                lista.SelectedItem = entidad;
                Assert.Same(entidad, modelo.EntidadSeleccionada);
                Assert.Equal(entidad.EntidadSfnId, modelo.EntidadExistenteId);
                Assert.Equal(entidad.EntidadSfnId, modelo.EntidadCuentaId);
                VerificarAccion(modelo.RegistrarOActualizarEntidadSfnCommand);

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Firmas autorizadas", "Persona jurídica de la nueva entidad (ID)",
                    "Tipo de la nueva entidad", "Código de la nueva entidad");
                VerificarAccion(modelo.RegistrarCuentaInstitucionalCommand);

                void VerificarAccion(System.Windows.Input.ICommand comando)
                {
                    var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        candidato => ReferenceEquals(candidato.Command, comando));
                    Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
                }
            });

    [Fact]
    public Task OrdenesTesoreria_SeparaRespaldoYLicitudSinCambiarLosComandos() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaOrdenesTesoreriaViewModel(canal);
                return (modelo, new PantallaOrdenesTesoreria { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaOrdenesTesoreriaViewModel>(vista.DataContext);
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Monto a pagar (USD)", "Documento de soporte", "Concepto del pago",
                    "ID de solicitud de doble firma aprobada (opcional)");
                VerificarAccion(modelo.RegistrarOrdenPagoCommand);

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Monto recibido (USD)", "Concepto del ingreso", "Documento de soporte",
                    "Origen de fondos", "Destino de fondos", "Forma de entrega", "ID del archivo de licitud (opcional)");
                VerificarAccion(modelo.RegistrarOrdenIngresoCommand);

                void VerificarAccion(System.Windows.Input.ICommand comando)
                {
                    var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        candidato => ReferenceEquals(candidato.Command, comando));
                    Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
                }
            });

    [Fact]
    public Task Estructuras_IdentificaFiltrosYSeparaPreparacionDelRegistroManual() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaEstructurasReporteViewModel(canal);
                return (modelo, new PantallaEstructurasReporte { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaEstructurasReporteViewModel>(vista.DataContext);
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(vista, "Fecha de referencia (DD/MM/AAAA)");
                var filtros = Assert.Single(vista.GetVisualDescendants().OfType<BarraFiltros>());
                Assert.Same(modelo.ListarEstructurasCommand, filtros.ComandoBuscar);
                Assert.Same(modelo.LimpiarCatalogoFiltroCommand, filtros.ComandoLimpiar);

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Nombre del campo", "Descripción de la regla", "Tolerancia (USD)");
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right,
                    BuscarBoton(modelo.ConfigurarEstructuraCommand).HorizontalAlignment);

                modelo.IndicePestana = 2;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Identificador de la regla de cuadre (opcional)", "Valor de cuadre (USD)");
                var preparar = Assert.IsType<WrapPanel>(BuscarBoton(modelo.PrepararEstructuraCommand).Parent);
                var registro = Assert.IsType<WrapPanel>(BuscarBoton(modelo.RegistrarEnvioEstructuraCommand).Parent);
                Assert.NotSame(preparar, registro);
                Assert.Same(registro, BuscarBoton(modelo.RegistrarAcuseEstructuraCommand).Parent);
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, preparar.HorizontalAlignment);
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, registro.HorizontalAlignment);

                Button BuscarBoton(System.Windows.Input.ICommand comando) =>
                    Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        boton => ReferenceEquals(boton.Command, comando));
            });

    [Fact]
    public Task EstadosFinancieros_IdentificaLosCamposYMantieneLaSeleccionParaFirmaYReemplazo() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaEstadosFinancierosViewModel(canal);
                modelo.PaginadorEstados.EstablecerFuente([
                    new FilaEstadoFinancieroTabla("ESTADO-QA-01", "RESULTADOS", "2026-12-01", 1, "EMITIDO", 8)
                ]);
                return (modelo, new PantallaEstadosFinancieros { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaEstadosFinancierosViewModel>(vista.DataContext);
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(vista, "Tipo de estado financiero");
                var accionesEmision = Assert.IsType<WrapPanel>(BuscarBoton(modelo.EmitirEstadoFinancieroCommand).Parent);
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, accionesEmision.HorizontalAlignment);
                Assert.Same(accionesEmision, BuscarBoton(modelo.EmitirJuegoEstadosCommand).Parent);

                var lista = Assert.Single(vista.GetVisualDescendants().OfType<ListBox>(),
                    control => ReferenceEquals(control.ItemsSource, modelo.PaginadorEstados.Elementos));
                var estado = Assert.Single(modelo.PaginadorEstados.Elementos);
                lista.SelectedItem = estado;
                Assert.Same(estado, modelo.EstadoSeleccionado);
                Assert.Equal(estado.ReporteEmitidoId, modelo.ReporteFirmarId);
                Assert.Equal(estado.ReporteEmitidoId, modelo.EmisionAnteriorId);

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Identificador del reporte emitido", "Identificador de la emisión anterior");
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right,
                    BuscarBoton(modelo.FirmarEstadoFinancieroCommand).HorizontalAlignment);
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right,
                    BuscarBoton(modelo.ReemplazarEstadoFinancieroCommand).HorizontalAlignment);

                Button BuscarBoton(System.Windows.Input.ICommand comando) =>
                    Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        boton => ReferenceEquals(boton.Command, comando));
            });

    [Fact]
    public Task Presupuesto_OrdenaImportesYConservaLasAccionesPorPestania() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaPresupuestoViewModel(canal);
                return (modelo, new PantallaPresupuesto { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaPresupuestoViewModel>(vista.DataContext);
                var tabla = Assert.Single(vista.GetLogicalDescendants().Distinct()
                    .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>());
                var encabezados = Assert.IsType<Grid>(tabla.Encabezado).Children.OfType<TextBlock>().ToArray();
                Assert.Equal(7, encabezados.Length);
                Assert.All(encabezados.Skip(3),
                    texto => Assert.Equal(Avalonia.Media.TextAlignment.Right, texto.TextAlignment));
                VerificarAccion(modelo.ConsultarEjecucionPresupuestoCommand);

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Identificador de cuenta contable", "Mes de la partida (1-12)", "Valor de la partida (USD)",
                    "Motivo de la reforma");
                VerificarAccion(modelo.RegistrarPresupuestoCommand);
                VerificarAccion(modelo.ReformarPresupuestoCommand);

                void VerificarAccion(System.Windows.Input.ICommand comando)
                {
                    var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        candidato => ReferenceEquals(candidato.Command, comando));
                    Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
                }
            });

    [Fact]
    public Task Notas_DistingueElRespaldoYAlineaMontoYSaldo() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaNotasDebitoCreditoViewModel(canal);
                return (modelo, new PantallaNotasDebitoCredito { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaNotasDebitoCreditoViewModel>(vista.DataContext);
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Número de cuenta de ahorro", "Tipo de nota", "Monto (USD)", "Motivo de la nota");
                var registrar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.RegistrarNotaCommand));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, registrar.HorizontalAlignment);
                var tabla = Assert.IsType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>(
                    vista.FindControl<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>("TablaNotasContables"));
                var cabecera = Assert.IsType<Grid>(tabla.Encabezado).Children.OfType<TextBlock>();
                Assert.Collection(cabecera.Skip(4).Take(2),
                    monto => Assert.Equal(Avalonia.Media.TextAlignment.Right, monto.TextAlignment),
                    saldo => Assert.Equal(Avalonia.Media.TextAlignment.Right, saldo.TextAlignment));
            });

    [Fact]
    public Task CapturaFechasDeAsientosYReportes_PresentaDiaMesAnioYConservaIso() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes();
            using var canal = new CanalServicio(transporte);
            using var asientos = new PantallaAsientosContablesViewModel(canal) { FechaAsiento = "2026-03-07" };
            var vistaAsientos = new PantallaAsientosContables { DataContext = asientos };
            var ventanaAsientos = new Window { Content = vistaAsientos, Width = 1000, Height = 750 };
            ventanaAsientos.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                var fechaContable = Assert.IsType<CampoFecha>(vistaAsientos.FindControl<Control>("FechaAsientoCampo"));
                Assert.Equal("07/03/2026", fechaContable.Text);
                fechaContable.SetCurrentValue(CalendarDatePicker.SelectedDateProperty, new DateTime(2024, 2, 29));
                Assert.Equal("2024-02-29", asientos.FechaAsiento);
            }
            finally
            {
                ventanaAsientos.Close();
            }

            using var reportes = new PantallaReportesContablesViewModel(canal);
            var vistaReportes = new PantallaReportesContables { DataContext = reportes };
            var ventanaReportes = new Window { Content = vistaReportes, Width = 1000, Height = 750 };
            ventanaReportes.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                var fechaDesde = Assert.IsType<CampoFecha>(vistaReportes.FindControl<Control>("FechaDesdeBasicoCampo"));
                reportes.FechaDesdeBasico = "2026-04-08";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(new DateTime(2026, 4, 8), fechaDesde.SelectedDate);
                var entrada = Assert.Single(fechaDesde.GetVisualDescendants().OfType<TextBox>(), c => c.Name == "PART_TextBox");
                Assert.Equal("08/04/2026", entrada.Text);
                fechaDesde.SetCurrentValue(CalendarDatePicker.SelectedDateProperty, null);
                Assert.Empty(reportes.FechaDesdeBasico);
                return true;
            }
            finally
            {
                ventanaReportes.Close();
            }
        });

    [Fact]
    public Task HistorialFechasDeAsientos_MuestraFechaLocalSinCambiarElDatoIso() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes();
            using var canal = new CanalServicio(transporte);
            using var asientos = new PantallaAsientosContablesViewModel(canal);
            asientos.PaginadorAsientos.RefrescarFuente(
                [new FilaAsientoSesionTabla(transporte.AsientoId, "AS-01", "2024-02-29", "Manual", "Borrador", "10.00", "10.00")]);
            var vista = new PantallaAsientosContables { DataContext = asientos };
            var ventana = new Window { Content = vista, Width = 1000, Height = 900 };
            ventana.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                var textos = vista.GetVisualDescendants().OfType<TextBlock>().Select(control => control.Text);
                Assert.Contains("AS-01", textos);
                Assert.Contains("29/02/2024", textos);
                Assert.Equal("2024-02-29", Assert.Single(asientos.PaginadorAsientos.Elementos).Fecha);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public void TextoFechaCivil_NormalizaElFiltroYPreservaLaHoraUtc()
    {
        var formato = FechaVisibleConverter.Instancia;
        var cultura = CultureInfo.InvariantCulture;

        Assert.Equal("2024-02-29", formato.ConvertBack("29/02/2024", typeof(string), null, cultura));
        Assert.Equal("2024-02-29", formato.ConvertBack("2024-02-29", typeof(string), null, cultura));
        Assert.Equal("31/02/2024", formato.ConvertBack("31/02/2024", typeof(string), null, cultura));
        Assert.Equal("29/02/2024 23:15:01Z", formato.Convert("2024-02-29T23:15:01Z", typeof(string), null, cultura));
        Assert.Equal("2024-02-29T23:15:01Z", formato.ConvertBack("29/02/2024 23:15:01Z", typeof(string), "InstanteUtc", cultura));
    }

    [Fact]
    public Task MenuContabilidadYModalConfirmacion_FuncionanEnVentanaPrincipal() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var comp = new Composicion(new TransporteAcceso(
                "CONTADOR",
                "d8.mantener_plan_de_cuentas_y_matriz_contable",
                "d9.conciliar_cuenta_bancaria",
                "d7.calificar_y_provisionar_cartera",
                "d7.castigar_credito",
                "d10.emitir_estados_financieros"));
            await AutenticarAsync(comp);

            var ventana = comp.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var barraSuperior = Assert.Single(ventana.GetLogicalDescendants().OfType<BarraSuperior>());
                var menuContable = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuContabilidad"));
                var menuReportes = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuReportes"));
                var submenus = Assert.IsType<MenuFlyout>(menuContable.Flyout).Items.OfType<MenuItem>().ToArray();
                Assert.Equal(["Registro y cierre", "Tesorería", "Riesgo de cartera"],
                    submenus.Select(m => Assert.IsType<EtiquetaIcono>(m.Header).Texto));

                var opcionesReportes = Assert.IsType<MenuFlyout>(menuReportes.Flyout).Items.OfType<MenuItem>().ToArray();
                Assert.Equal(["Ver Reportes", "Reportes contables y exportación", "Estados financieros y firmas", "Estructuras de reporte y envíos"],
                    opcionesReportes.Select(m => Assert.IsType<EtiquetaIcono>(m.Header).Texto));
                Assert.DoesNotContain(opcionesReportes, m => m.Header is EtiquetaIcono { Texto: "Créditos atrasados" });
                opcionesReportes[0].Command!.Execute(opcionesReportes[0].CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Inicio › Reportes", comp.ModeloPrincipal.SeccionAbierta?.Ruta);
                Assert.True(comp.ModeloPrincipal.EsModuloReportes);
                Assert.Contains("activo", menuReportes.Classes);

                var verRiesgo = Assert.Single(submenus[2].Items.OfType<MenuItem>(),
                    item => item.Header is EtiquetaIcono { Texto: "Ver Riesgo de cartera" });
                verRiesgo.Command!.Execute(verRiesgo.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Inicio › Contabilidad › Riesgo de cartera", comp.ModeloPrincipal.SeccionAbierta?.Ruta);

                var castigoVm = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaCastigoCreditoViewModel>());
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(castigoVm);
                Dispatcher.UIThread.RunJobs();
                Assert.Same(castigoVm, comp.ModeloPrincipal.PantallaActiva);

                castigoVm.CreditoId = Guid.CreateVersion7().ToString("D");
                castigoVm.ResolucionId = Guid.CreateVersion7().ToString("D");
                castigoVm.CastigarCreditoCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                var modal = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("ModalConfirmarOperacionCredito"));
                var barraLateral = Assert.Single(ventana.GetVisualDescendants().OfType<Control>(), c => c.Name == "BarraLateralPrincipal");
                Assert.True(modal.IsVisible);
                Assert.False(barraSuperior.IsEffectivelyEnabled);
                Assert.False(barraLateral.IsEffectivelyEnabled);

                comp.ModeloPrincipal.ConfirmacionCreditoActiva!.CancelarConfirmacionCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modal.IsVisible);
                Assert.True(barraSuperior.IsEffectivelyEnabled);
                Assert.True(barraLateral.IsEffectivelyEnabled);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task BarraLateralYMiCuenta_NaveganColapsanYCierraSesion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var comp = new Composicion(new TransporteAcceso(
                "CONTADOR",
                "d8.mantener_plan_de_cuentas_y_matriz_contable",
                "d8.registrar_asiento_manual",
                "d10.consultar_reportes_contables_basicos",
                "d10.emitir_estados_financieros"));
            await AutenticarAsync(comp);

            var ventana = comp.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var modelo = comp.ModeloPrincipal;
                Assert.True(modelo.TieneAccesosRapidosBarraLateral);
                Assert.True(modelo.TieneElementosMenuLateral);
                Assert.Contains(modelo.ElementosMenuLateral, e => e.Titulo == "Inicio");
                Assert.Contains(modelo.ElementosMenuLateral, e => e.Titulo == "Contabilidad");
                Assert.Contains(modelo.ElementosMenuLateral, e => e.Titulo == "Reportes");
                Assert.Equal(240, modelo.AnchoBarraLateral);

                var btnInicio = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(),
                    b => b.Name == "BotonInicioBarraLateral");
                btnInicio.Command!.Execute(btnInicio.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Inicio", modelo.SeccionAbierta?.Ruta);
                Assert.Equal(["Contabilidad", "Reportes"],
                    modelo.SeccionAbierta!.Accesos.Select(a => a.Titulo));

                modelo.AlternarBarraLateralCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(modelo.BarraLateralColapsada);
                Assert.Equal(64, modelo.AnchoBarraLateral);

                var barraSuperior = Assert.Single(ventana.GetLogicalDescendants().OfType<BarraSuperior>());
                var menuMiCuenta = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuMiCuenta"));
                var flyoutCuenta = Assert.IsType<MenuFlyout>(menuMiCuenta.Flyout);
                Assert.Contains("menu-modulo", flyoutCuenta.FlyoutPresenterClasses);

                var btnCerrarSesion = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(),
                    b => b.Name == "BotonCerrarSesionBarraLateral");
                btnCerrarSesion.Command!.Execute(btnCerrarSesion.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modelo.EstaAutenticado);
                Assert.Null(modelo.SeccionAbierta);
                Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
                Assert.Null(modelo.MensajeEstado);
                Assert.False(modelo.MostrarBannerEstado);
                Assert.True(modelo.HayNotificacionAbierta);
                Assert.Equal(SICAFIN.Escritorio.Navegacion.TipoNotificacion.Exito, modelo.TipoNotificacionActual);
                Assert.Equal("Sesión cerrada correctamente.", modelo.MensajeNotificacion);
            }
            finally
            {
                ventana.Close();
            }
        });

    private static async Task AutenticarAsync(Composicion comp)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(comp.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "contador.prueba";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(comp.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    private sealed class TransporteAcceso(string rol, params string[] permisos) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/IniciarSesion", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var resp = ContratosGrpcPrueba.Crear(
                "ControlAcceso.IniciarSesionRespuesta",
                ("exito", true),
                ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                ("usuario_id", Guid.CreateVersion7().ToString("D")),
                ("nombre_usuario", "contador.prueba"),
                ("token_sesion", "token-prueba"));
            ContratosGrpcPrueba.AgregarTextos(resp, "roles", rol);
            ContratosGrpcPrueba.AgregarTextos(resp, "permisos", permisos);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(resp));
        }
    }

    private sealed class TransporteContabilidadTesoreriaYReportes(bool vistaPreviaVacia = false) : HttpMessageHandler
    {
        private bool _notaAutorizada;
        private bool _ordenPagoAutorizada;
        public List<string> Metodos { get; } = [];
        public string PeriodoId { get; } = Guid.CreateVersion7().ToString("D");
        public string EjercicioId { get; } = Guid.CreateVersion7().ToString("D");
        public string ResolucionId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaContableId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaContable2Id { get; } = Guid.CreateVersion7().ToString("D");
        public string AsientoId { get; } = Guid.CreateVersion7().ToString("D");
        public string RolPagosId { get; } = Guid.CreateVersion7().ToString("D");
        public string EntidadSfnId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaInstId { get; } = Guid.CreateVersion7().ToString("D");
        public string ConciliacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string InversionId { get; } = Guid.CreateVersion7().ToString("D");
        public string InformeCalificacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string ReporteEmitidoId { get; } = Guid.CreateVersion7().ToString("D");
        public string SocioId { get; } = Guid.CreateVersion7().ToString("D");
        public string CreditoId { get; } = Guid.CreateVersion7().ToString("D");
        public string TurnoId { get; } = Guid.CreateVersion7().ToString("D");
        public string SolicitudAprobacionId { get; } = Guid.CreateVersion7().ToString("D");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var metodo = request.RequestUri!.Segments[^1];
            Metodos.Add(metodo);
            var cuerpo = await request.Content!.ReadAsByteArrayAsync(ct);

            IMessage respuesta = metodo switch
            {
                "RegistrarAsientoManual" or "AprobarAsientoManual" or "RechazarAsientoManual" =>
                    ContratosGrpcPrueba.Crear(
                        "Contabilidad.AsientoManualRespuesta",
                        ("exito", true),
                        ("asiento_id", AsientoId),
                        ("numero", "ASI-2026-0001"),
                        ("periodo_contable_id", PeriodoId),
                        ("fecha", "2026-12-01"),
                        ("tipo", "DIARIO"),
                        ("estado", metodo == "RechazarAsientoManual" ? "RECHAZADO" : "APROBADO"),
                        ("cuadra", true),
                        ("total_debe", Dinero(10000L)),
                        ("total_haber", Dinero(10000L))),
                "CorregirAsiento" or "AprobarReversoAsiento" =>
                    ContratosGrpcPrueba.Crear(
                        "Contabilidad.CorreccionAsientoRespuesta",
                        ("exito", true),
                        ("accion", "REVERSO"),
                        ("asiento_original_id", AsientoId),
                        ("asiento_resultante_id", AsientoId),
                        ("numero", "ASI-2026-0002"),
                        ("estado", "APROBADO"),
                        ("revierte_asiento_id", AsientoId),
                        ("cuadra", true),
                        ("total_debe", Dinero(10000L)),
                        ("total_haber", Dinero(10000L))),
                "CuadrarAuxiliares" => CrearCuadre(),
                "CerrarPeriodoContable" => ContratosGrpcPrueba.Crear(
                    "Contabilidad.CerrarPeriodoContableRespuesta",
                    ("exito", true),
                    ("periodo_contable_id", PeriodoId),
                    ("ejercicio_id", EjercicioId),
                    ("anio", 2026),
                    ("mes", 11),
                    ("fecha_corte", "2026-11-30"),
                    ("estado", "CERRADO"),
                    ("cantidad_saldos_congelados", 25),
                    ("siguiente_periodo_contable_id", PeriodoId),
                    ("siguiente_mes", 12),
                    ("huella_respaldo_sha256", "sha256-periodo")),
                "CerrarEjercicio" => ContratosGrpcPrueba.Crear(
                    "Contabilidad.PropuestaCierreEjercicioRespuesta",
                    ("exito", true),
                    ("ejercicio_id", EjercicioId),
                    ("anio", 2026),
                    ("resultado", Dinero(500000L)),
                    ("es_excedente", true),
                    ("pct_reserva_aplicado_millonesimas", 200000L),
                    ("valor_reserva_legal", Dinero(100000L)),
                    ("monto_distribuible", Dinero(400000L)),
                    ("base_reparto", "OPERACIONES")),
                "AprobarCierreEjercicio" => ContratosGrpcPrueba.Crear(
                    "Contabilidad.AprobarCierreEjercicioRespuesta",
                    ("exito", true),
                    ("cierre_id", Guid.CreateVersion7().ToString("D")),
                    ("ejercicio_id", EjercicioId),
                    ("anio", 2026),
                    ("estado_ejercicio", "CERRADO"),
                    ("asiento_cierre_id", AsientoId),
                    ("siguiente_ejercicio_id", EjercicioId),
                    ("siguiente_anio", 2027),
                    ("siguiente_primer_periodo_id", PeriodoId),
                    ("huella_respaldo_sha256", "sha256-ejercicio")),
                "LiquidarRolDePagos" or "AprobarRolDePagos" => ContratosGrpcPrueba.Crear(
                    "Contabilidad.RolDePagosRespuesta",
                    ("exito", true),
                    ("rol_pagos_id", RolPagosId),
                    ("periodo_contable_id", PeriodoId),
                    ("periodo", "2026-12"),
                    ("estado", metodo == "AprobarRolDePagos" ? "APROBADO" : "LIQUIDADO"),
                    ("comprobante", "COMP-ROL-01"),
                    ("numero_asiento", "ASI-ROL-01"),
                    ("total_ingresos", Dinero(200000L)),
                    ("total_descuentos", Dinero(20000L)),
                    ("neto_a_pagar", Dinero(180000L))),
                "RegistrarPresupuesto" or "ReformarPresupuesto" => ContratosGrpcPrueba.Crear(
                    "Contabilidad.PresupuestoRespuesta",
                    ("exito", true),
                    ("ejercicio_id", EjercicioId),
                    ("anio", 2026),
                    ("resolucion_id", ResolucionId),
                    ("total_presupuestado", Dinero(180000L))),
                "ConsultarEjecucionPresupuesto" => CrearEjecucionPresupuesto(),
                "RegistrarNotaDebitoOCredito" => CrearNota(),
                "RegistrarOActualizarEntidadSfn" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarOActualizarEntidadSfnRespuesta",
                    ("exito", true),
                    ("entidad", ContratosGrpcPrueba.Crear(
                        "Tesoreria.EntidadSfnContrato",
                        ("entidad_sfn_id", EntidadSfnId),
                        ("persona_id", SocioId),
                        ("tipo", "BANCO"),
                        ("codigo_entidad", "BCO-01")))),
                "RegistrarCuentaInstitucional" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarCuentaInstitucionalRespuesta",
                    ("exito", true),
                    ("cuenta", ContratosGrpcPrueba.Crear(
                        "Tesoreria.CuentaInstitucionalContrato",
                        ("cuenta_inst_id", CuentaInstId),
                        ("entidad_sfn_id", EntidadSfnId),
                        ("numero", "2100456789"),
                        ("tipo", "CORRIENTE"),
                        ("firmas_autorizadas", "Gerencia y Contabilidad"),
                        ("cuenta_contable_id", CuentaContableId)))),
                "RegistrarMovimientosBancarios" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarMovimientosBancariosRespuesta",
                    ("exito", true),
                    ("lote", ContratosGrpcPrueba.Crear(
                        "Tesoreria.MovimientosBancariosRegistradosContrato",
                        ("cuenta_inst_id", CuentaInstId),
                        ("entidad_sfn_id", EntidadSfnId)))),
                "ConciliarCuentaBancaria" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.ConciliarCuentaBancariaRespuesta",
                    ("exito", true),
                    ("conciliacion", CrearConciliacionContrato())),
                "ConsultarConciliacionBancaria" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.ConsultarConciliacionBancariaRespuesta",
                    ("exito", true),
                    ("conciliacion", CrearConciliacionContrato())),
                "RegistrarInversion" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarInversionRespuesta",
                    ("exito", true),
                    ("inversion", CrearInversionContrato())),
                "ConsultarInversion" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.ConsultarInversionRespuesta",
                    ("exito", true),
                    ("inversion", CrearInversionContrato())),
                "RegistrarOrdenPago" => CrearOrdenPago(),
                "RegistrarOrdenIngreso" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarOrdenIngresoRespuesta",
                    ("exito", true),
                    ("pendiente_doble_firma", false),
                    ("comprobante", "COMP-OI-01"),
                    ("numero_asiento", "ASI-OI-01"),
                    ("monto", Dinero(15000L)),
                    ("saldo_sistema_turno_resultante", Dinero(515000L))),
                "CalificarCartera" => CrearCalificarCartera(),
                "CalificarOtroActivo" => ContratosGrpcPrueba.Crear(
                    "RiesgoCrediticio.CalificarOtroActivoRespuesta",
                    ("exito", true),
                    ("calificacion", ContratosGrpcPrueba.Crear(
                        "RiesgoCrediticio.CalificacionOtroActivoContrato",
                        ("calificacion_activo_id", Guid.CreateVersion7().ToString("D")),
                        ("periodo_contable_id", PeriodoId),
                        ("tipo_activo", "INVERSION"),
                        ("categoria", "A"),
                        ("provision_requerida", Dinero(1000L)),
                        ("provision_constituida", Dinero(1000L))))),
                "ElaborarInformeCalificacion" or "ConsultarInformeCalificacion" or "AprobarInformeCalificacion" or "PresentarInformeCalificacion" =>
                    ContratosGrpcPrueba.Crear(
                        "RiesgoCrediticio.InformeCalificacionRespuesta",
                        ("exito", true),
                        ("informe", ContratosGrpcPrueba.Crear(
                            "RiesgoCrediticio.InformeCalificacionContrato",
                            ("informe_calificacion_id", InformeCalificacionId),
                            ("periodo_contable_id", PeriodoId),
                            ("fecha_corte", "2026-12-01"),
                            ("estado", metodo == "PresentarInformeCalificacion" ? "PRESENTADO" : "APROBADO"),
                            ("total_ajuste_requerido", Dinero(0L))))),
                "CastigarCredito" => ContratosGrpcPrueba.Crear(
                    "RiesgoCrediticio.CastigarCreditoRespuesta",
                    ("exito", true),
                    ("castigo", ContratosGrpcPrueba.Crear(
                        "RiesgoCrediticio.CastigoCreditoContrato",
                        ("castigo_id", Guid.CreateVersion7().ToString("D")),
                        ("credito_id", CreditoId),
                        ("numero_operacion", "OP-2026-0001"),
                        ("capital", Dinero(100000L)),
                        ("intereses_regularizados", Dinero(5000L)),
                        ("comprobante", "COMP-CAST-01"),
                        ("asiento_id", AsientoId),
                        ("numero_asiento", "ASI-CAST-01"),
                        ("estado_credito_resultante", "CASTIGADO")))),
                "ConsultarReporteContableBasico" => CrearReporteBasico(cuerpo),
                "ConsultarOtroReporteContable" => CrearOtroReporte(cuerpo),
                "ConsultarReporteContable" => CrearReporteComun(vistaPreviaVacia),
                "ExportarReporte" => CrearFragmentoStreaming(),
                "EmitirEstadoFinanciero" or "FirmarEstadoFinanciero" or "ReemplazarEstadoFinanciero" =>
                    ContratosGrpcPrueba.Crear(
                        "Reportes.EstadoFinancieroEmitidoRespuesta",
                        ("exito", true),
                        ("estado_financiero", CrearEstadoFinancieroDatos())),
                "EmitirJuegoEstadosFinancieros" => CrearJuegoEstados(),
                "ListarEstructurasReporte" => CrearListarEstructuras(),
                "ConfigurarEstructuraReporte" => ContratosGrpcPrueba.Crear(
                    "Reportes.ConfigurarEstructuraReporteRespuesta",
                    ("exito", true),
                    ("estructura", ContratosGrpcPrueba.Crear(
                        "Reportes.EstructuraReporteDatos",
                        ("estructura_id", Guid.CreateVersion7().ToString("D")),
                        ("codigo", "C01"),
                        ("version_manual", "2.0"),
                        ("formato", "XML"),
                        ("cantidad_campos", 1),
                        ("cantidad_reglas_cuadre", 1)))),
                "PrepararEstructura" => ContratosGrpcPrueba.Crear(
                    "Reportes.PrepararEstructuraRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "Reportes.EstructuraPreparadaDatos",
                        ("reporte_emitido_id", ReporteEmitidoId),
                        ("codigo_estructura", "C01"),
                        ("version_manual", "2.0"),
                        ("periodo_contable_id", PeriodoId),
                        ("version", 1),
                        ("estado", "PREPARADO"),
                        ("validado", true),
                        ("nombre_archivo", "C01_202612.xml"),
                        ("contenido_base64", Convert.ToBase64String("<C01 />"u8.ToArray())),
                        ("huella_sha256", "huella-c01")))),
                "RegistrarEnvioEstructura" or "RegistrarAcuseEstructura" => ContratosGrpcPrueba.Crear(
                    "Reportes.EnvioEstructuraRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "Reportes.EnvioEstructuraDatos",
                        ("reporte_emitido_id", ReporteEmitidoId),
                        ("codigo_estructura", "C01"),
                        ("estado_emision", metodo == "RegistrarAcuseEstructura" ? "ACEPTADO" : "ENVIADO"),
                        ("enviado_utc", "2026-12-02T12:00:00Z"),
                        ("acuse_recibo", "ACUSE-SEPS-2026")))),
                _ => throw new InvalidOperationException($"Método inesperado: {metodo}"),
            };

            return ContratosGrpcPrueba.Enmarcar(respuesta);
        }

        private IMessage CrearCuadre()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "Contabilidad.CuadrarAuxiliaresRespuesta",
                ("exito", true),
                ("fecha_corte", "2026-12-01"),
                ("periodo_contable_id", PeriodoId),
                ("integridad_aprobada", true),
                ("auxiliares_cuadrados", true));
            for (var i = 1; i <= 10; i++)
            {
                ContratosGrpcPrueba.Agregar(resp, "partidas", ContratosGrpcPrueba.Crear(
                    "Contabilidad.DiferenciaCuadreAuxiliarResumen",
                    ("auxiliar", $"AUX-{i:D2}"),
                    ("codigo_cuenta", $"11010{i}"),
                    ("nombre_cuenta", $"Cuenta Auxiliar {i}"),
                    ("saldo_auxiliar", Dinero(10000L)),
                    ("saldo_mayor", Dinero(10000L)),
                    ("diferencia", Dinero(0L)),
                    ("cuadra", true),
                    ("fuente_mayor", "MAYOR")));
            }

            return resp;
        }

        private IMessage CrearEjecucionPresupuesto()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "Contabilidad.EjecucionPresupuestoRespuesta",
                ("exito", true),
                ("ejercicio_id", EjercicioId),
                ("anio", 2026),
                ("total_presupuestado", Dinero(180000L)),
                ("total_ejecutado", Dinero(90000L)),
                ("total_variacion", Dinero(90000L)),
                ("porcentaje_ejecucion_total_millonesimas", 500000L));
            ContratosGrpcPrueba.Agregar(resp, "partidas", ContratosGrpcPrueba.Crear(
                "Contabilidad.EjecucionPartidaPresupuestoResumen",
                ("cuenta_contable_id", CuentaContableId),
                ("codigo_cuenta", "510101"),
                ("nombre_cuenta", "Gastos administrativos"),
                ("mes", 1),
                ("presupuestado", Dinero(180000L)),
                ("ejecutado", Dinero(90000L)),
                ("variacion", Dinero(90000L)),
                ("porcentaje_ejecucion_millonesimas", 500000L)));
            return resp;
        }

        private IMessage CrearNota()
        {
            if (!_notaAutorizada)
            {
                _notaAutorizada = true;
                return ContratosGrpcPrueba.Crear(
                    "Contabilidad.RegistrarNotaDebitoOCreditoRespuesta",
                    ("exito", true),
                    ("pendiente_doble_firma", true),
                    ("solicitud_aprobacion_id", SolicitudAprobacionId),
                    ("tipo_nota", "CREDITO"));
            }

            return ContratosGrpcPrueba.Crear(
                "Contabilidad.RegistrarNotaDebitoOCreditoRespuesta",
                ("exito", true),
                ("pendiente_doble_firma", false),
                ("comprobante", "COMP-NOTA-01"),
                ("asiento_id", AsientoId),
                ("numero_asiento", "ASI-NOTA-01"),
                ("cuenta_ahorro_id", Guid.CreateVersion7().ToString("D")),
                ("numero_cuenta", "AHO-0001"),
                ("tipo_nota", "CREDITO"),
                ("fecha_contable", "2026-12-01"),
                ("monto", Dinero(12000L)),
                ("saldo_resultante", Dinero(512000L)));
        }

        private IMessage CrearConciliacionContrato() =>
            ContratosGrpcPrueba.Crear(
                "Tesoreria.ConciliacionBancariaContrato",
                ("conciliacion_id", ConciliacionId),
                ("cuenta_inst_id", CuentaInstId),
                ("periodo", "2026-12"),
                ("saldo_estado_cuenta", Dinero(250000L)),
                ("saldo_libros", Dinero(250000L)),
                ("diferencia", Dinero(0L)),
                ("esta_cuadrada", true));

        private IMessage CrearInversionContrato()
        {
            var inv = ContratosGrpcPrueba.Crear(
                "Tesoreria.InversionContrato",
                ("inversion_id", InversionId),
                ("entidad_sfn_id", EntidadSfnId),
                ("codigo_entidad", "BCO-01"),
                ("tipo", "CDP"),
                ("estado", "VIGENTE"),
                ("monto", Dinero(500000L)),
                ("tasa", ContratosGrpcPrueba.Crear("Comun.Tasa", ("millonesimas", 65000L))),
                ("rendimiento_proyectado", Dinero(32500L)),
                ("comprobante", "COMP-INV-01"));
            for (var i = 1; i <= 12; i++)
            {
                ContratosGrpcPrueba.Agregar(inv, "cronograma", ContratosGrpcPrueba.Crear(
                    "Tesoreria.CuotaCronogramaInversionContrato",
                    ("numero_cuota", i),
                    ("fecha_pago", $"2027-{i:D2}-01"),
                    ("dias_periodo", 30),
                    ("rendimiento_estimado", Dinero(2700L))));
            }

            return inv;
        }

        private IMessage CrearOrdenPago()
        {
            if (!_ordenPagoAutorizada)
            {
                _ordenPagoAutorizada = true;
                return ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarOrdenPagoRespuesta",
                    ("exito", true),
                    ("pendiente_doble_firma", true),
                    ("solicitud_aprobacion_id", SolicitudAprobacionId));
            }

            return ContratosGrpcPrueba.Crear(
                "Tesoreria.RegistrarOrdenPagoRespuesta",
                ("exito", true),
                ("pendiente_doble_firma", false),
                ("comprobante", "COMP-OP-01"),
                ("numero_asiento", "ASI-OP-01"),
                ("monto", Dinero(8000L)),
                ("saldo_sistema_turno_resultante", Dinero(492000L)));
        }

        private IMessage CrearCalificarCartera()
        {
            var cal = ContratosGrpcPrueba.Crear(
                "RiesgoCrediticio.CalificacionCarteraContrato",
                ("fecha_corte", "2026-12-01"),
                ("periodo_contable_id", PeriodoId),
                ("total_creditos_calificados", 15),
                ("saldo_total", Dinero(1200000L)),
                ("provision_requerida_total", Dinero(25000L)),
                ("provision_contabilizada", Dinero(25000L)),
                ("asiento_id", AsientoId),
                ("numero_asiento", "ASI-CAL-01"));
            ContratosGrpcPrueba.Agregar(cal, "resumen_por_categoria", ContratosGrpcPrueba.Crear(
                "RiesgoCrediticio.ResumenCategoriaCarteraContrato",
                ("categoria", "A1"),
                ("cantidad_creditos", 15),
                ("saldo_total", Dinero(1200000L)),
                ("base_provision", Dinero(1200000L)),
                ("provision_requerida", Dinero(25000L)),
                ("provision_constituida", Dinero(25000L))));
            return ContratosGrpcPrueba.Crear(
                "RiesgoCrediticio.CalificarCarteraRespuesta",
                ("exito", true),
                ("calificacion", cal));
        }

        private static IMessage CrearReporteBasico(byte[] cuerpo)
        {
            var req = ContratosGrpcPrueba.LeerSolicitud("Reportes.ConsultarReporteContableBasicoSolicitud", cuerpo);
            var formato = ContratosGrpcPrueba.Campo<string>(req, "formato_exportacion");
            var tabla = ContratosGrpcPrueba.Crear("Reportes.TablaReporteTabular", ("titulo", "Balance General"), ("fecha_corte", "2026-12-01"));
            ContratosGrpcPrueba.Agregar(tabla, "columnas", ContratosGrpcPrueba.Crear("Reportes.ColumnaReporteTabular", ("nombre", "cuenta"), ("etiqueta", "Cuenta")));
            var fila = ContratosGrpcPrueba.Crear("Reportes.FilaReporteTabular");
            ContratosGrpcPrueba.Agregar(fila, "celdas", ContratosGrpcPrueba.Crear("Reportes.CeldaReporteTabular", ("columna", "cuenta"), ("valor", "1101 Caja")));
            ContratosGrpcPrueba.Agregar(tabla, "filas", fila);

            var resp = ContratosGrpcPrueba.Crear(
                "Reportes.ConsultarReporteContableBasicoRespuesta",
                ("exito", true),
                ("cuadra", true),
                ("tabla", tabla));
            if (formato == "PDF")
            {
                ExtensionesContratosReportes.BuscarYAsignarArchivoReporte(resp, "balance.pdf", "application/pdf", "%PDF-1.7"u8.ToArray());
            }

            return resp;
        }

        private static IMessage CrearOtroReporte(byte[] cuerpo)
        {
            var req = ContratosGrpcPrueba.LeerSolicitud("Reportes.ConsultarOtroReporteContableSolicitud", cuerpo);
            var formato = ContratosGrpcPrueba.Campo<string>(req, "formato_exportacion");
            var tabla = ContratosGrpcPrueba.Crear("Reportes.TablaReporteTabular", ("titulo", "Diario General"), ("fecha_corte", "2026-12-01"));
            var resp = ContratosGrpcPrueba.Crear(
                "Reportes.ConsultarOtroReporteContableRespuesta",
                ("exito", true),
                ("tabla", tabla));
            if (formato == "EXCEL")
            {
                ExtensionesContratosReportes.BuscarYAsignarArchivoReporte(resp, "diario.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "PK-xlsx"u8.ToArray());
            }

            return resp;
        }

        private static IMessage CrearReporteComun(bool sinFilas)
        {
            var resp = ContratosGrpcPrueba.Crear(
                "Comun.ConsultaReporteContableRespuesta",
                ("titulo", "Balance de Comprobación"),
                ("fecha_corte", "2026-12-01"));
            ContratosGrpcPrueba.Agregar(resp, "columnas", ContratosGrpcPrueba.Crear("Comun.ColumnaReporteProto", ("nombre", "codigo"), ("etiqueta", "Código")));
            if (sinFilas)
            {
                return resp;
            }

            var fila = ContratosGrpcPrueba.Crear("Comun.FilaReporteProto");
            ContratosGrpcPrueba.Agregar(fila, "celdas", ContratosGrpcPrueba.Crear("Comun.CeldaReporteProto", ("columna", "codigo"), ("valor", "1101")));
            ContratosGrpcPrueba.Agregar(resp, "filas", fila);
            return resp;
        }

        private static IMessage CrearFragmentoStreaming()
        {
            var datos = Encoding.UTF8.GetBytes("%PDF-STREAMING-FASE4");
            var sha = Convert.ToHexStringLower(SHA256.HashData(datos));
            return ContratosGrpcPrueba.Crear(
                "Comun.FragmentoArchivoReporte",
                ("nombre_archivo", "reporte-streaming.pdf"),
                ("tipo_contenido", "application/pdf"),
                ("huella_sha256", sha),
                ("indice", 0),
                ("es_ultimo", true),
                ("datos", ByteString.CopyFrom(datos)));
        }

        private IMessage CrearEstadoFinancieroDatos() =>
            ContratosGrpcPrueba.Crear(
                "Reportes.EstadoFinancieroEmitidoDatos",
                ("reporte_emitido_id", ReporteEmitidoId),
                ("periodo_contable_id", PeriodoId),
                ("fecha_corte", "2026-12-01"),
                ("tipo_estado", "SITUACION_FINANCIERA"),
                ("version", 1),
                ("estado", "EMITIDO"),
                ("cantidad_lineas", 12));

        private IMessage CrearJuegoEstados()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "Reportes.EmitirJuegoEstadosFinancierosRespuesta",
                ("exito", true),
                ("periodo_contable_id", PeriodoId),
                ("fecha_corte", "2026-12-01"));
            ContratosGrpcPrueba.Agregar(resp, "estados", CrearEstadoFinancieroDatos());
            return resp;
        }

        private static IMessage CrearListarEstructuras()
        {
            var resp = ContratosGrpcPrueba.Crear("Reportes.ListarEstructurasReporteRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "estructuras", ContratosGrpcPrueba.Crear(
                "Reportes.EstructuraReporteDatos",
                ("estructura_id", Guid.CreateVersion7().ToString("D")),
                ("codigo", "C01"),
                ("version_manual", "2.0"),
                ("formato", "XML"),
                ("aplicabilidad", "TODAS"),
                ("vigente_desde", "2026-01-01"),
                ("cantidad_campos", 10),
                ("cantidad_reglas_cuadre", 2)));
            return resp;
        }

        private static IMessage Dinero(long centavos) =>
            ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", centavos));
    }
}

internal static class ExtensionesContratosReportes
{
    public static void BuscarYAsignarArchivoReporte(IMessage respuesta, string nombre, string tipo, byte[] contenido)
    {
        var arch = ContratosGrpcPrueba.Crear(
            "Reportes.ArchivoExportadoReporte",
            ("nombre_archivo", nombre),
            ("tipo_contenido", tipo),
            ("contenido", ByteString.CopyFrom(contenido)),
            ("huella_sha256", Convert.ToHexStringLower(SHA256.HashData(contenido))));
        respuesta.Descriptor.FindFieldByName("archivo")!.Accessor.SetValue(respuesta, arch);
    }
}
