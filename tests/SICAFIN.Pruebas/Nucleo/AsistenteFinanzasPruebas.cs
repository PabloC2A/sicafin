using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class AsistenteFinanzasPruebas
{
    [Fact]
    public Task Asistente_FaseTresDeclaraObjetivosRealesEnTodasLasVistas() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            var catalogo = new CatalogoPantallas(canal);
            Type[] tipos =
            [
                typeof(PantallaContabilidadViewModel), typeof(PantallaAsientosContablesViewModel),
                typeof(PantallaCuadreAuxiliaresViewModel), typeof(PantallaCierresContablesViewModel),
                typeof(PantallaNominaViewModel), typeof(PantallaPresupuestoViewModel), typeof(PantallaNotasDebitoCreditoViewModel),
                typeof(PantallaEntidadesYCuentasViewModel), typeof(PantallaConciliacionBancariaViewModel),
                typeof(PantallaInversionesViewModel), typeof(PantallaOrdenesTesoreriaViewModel),
                typeof(PantallaCalificacionYProvisionesViewModel), typeof(PantallaCastigoCreditoViewModel),
                typeof(PantallaReportesContablesViewModel), typeof(PantallaEstadosFinancierosViewModel),
                typeof(PantallaEstructurasReporteViewModel),
            ];
            try
            {
                foreach (var tipo in tipos)
                {
                    var pantalla = Assert.Single(catalogo.Pantallas, p => p.GetType() == tipo);
                    var guia = Assert.IsType<GuiaEscritorio>(GuiasEscritorio.ParaTipo(tipo));
                    var vista = Assert.IsAssignableFrom<Control>(new LocalizadorVistas().Build(pantalla));
                    vista.DataContext = pantalla;

                    foreach (var paso in guia.Pasos)
                    {
                        Assert.True(paso.Ancla is not null || paso.NombreObjetivo is not null, $"{tipo.Name}: {paso.Titulo}");
                        Assert.True(paso.Ancla is { } ancla && vista.FindControl<Control>(ancla) is not null
                            || paso.NombreObjetivo is { } nombre && vista.GetLogicalDescendants().OfType<Control>()
                                .Concat(vista.GetVisualDescendants().OfType<Control>())
                                .Any(control => AutomationProperties.GetName(control) == nombre),
                            $"{tipo.Name}: {paso.Titulo} ({paso.Ancla ?? paso.NombreObjetivo})");
                    }
                }
            }
            finally
            {
                foreach (var pantalla in catalogo.Pantallas.OfType<IDisposable>())
                {
                    pantalla.Dispose();
                }
            }

            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(CatalogoPermisos.ConsultarReportesContablesBasicos, typeof(PantallaReportesContablesViewModel))]
    [InlineData(CatalogoPermisos.MantenerPlanDeCuentasYMatrizContable, typeof(PantallaReportesContablesViewModel))]
    [InlineData(CatalogoPermisos.EmitirEstadosFinancieros, typeof(PantallaEstadosFinancierosViewModel))]
    [InlineData(CatalogoPermisos.EstructurasReporteLectura, typeof(PantallaEstructurasReporteViewModel))]
    public void Asistente_ReportesRespetaLaCapacidadDeCadaDestino(string capacidad, Type esperado)
    {
        using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
        using var contables = new PantallaReportesContablesViewModel(canal);
        using var estados = new PantallaEstadosFinancierosViewModel(canal);
        using var estructuras = new PantallaEstructurasReporteViewModel(canal);
        IPantalla[] pantallas = [contables, estados, estructuras];
        var contexto = new ContextoSesionCliente(new ResultadoInicioSesionCliente(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "operador", "sesion-sintetica", [], [], [capacidad]));

        var guias = GuiasEscritorio.CrearGrupos(pantallas, contexto).Where(grupo => grupo.Seccion == "Reportes").ToArray();
        Type[] destinos = capacidad == CatalogoPermisos.EmitirEstadosFinancieros
            ? [typeof(PantallaReportesContablesViewModel), esperado]
            : [esperado];
        Assert.Equal(destinos.Select(GuiasEscritorio.IdGuiaPantalla), guias.Select(guia => guia.Id));
        Assert.Equal(destinos, guias.SelectMany(guia => guia.Pasos).Select(paso => paso.TipoPantalla).Distinct());
        Assert.All(guias.SelectMany(guia => guia.Pasos), paso =>
            Assert.True(RegistroDescriptoresPantallas.PuedeAcceder(Assert.Single(pantallas, p => p.GetType() == paso.TipoPantalla), contexto)));
    }

    [Fact]
    public Task Asistente_PosicionaElMarcoEnAsientosYLoActualizaAlCambiarDePestana() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var servidor = new ServidorGrpcSimulado()
                .Registrar<IniciarSesionSolicitud, IniciarSesionRespuesta>("/IniciarSesion", _ => new()
                {
                    Exito = true,
                    SesionUsuarioId = Guid.CreateVersion7().ToString("D"),
                    UsuarioId = Guid.CreateVersion7().ToString("D"),
                    NombreUsuario = "operador",
                    TokenSesion = "sesion-sintetica",
                    Capacidades = { CatalogoPermisos.RegistrarAsientoManual, CatalogoPermisos.ConciliarCuentaBancaria },
                })
                .Registrar<ListarAsientosContablesSolicitud, ListarAsientosContablesRespuesta>("/ListarAsientosContables",
                    _ => new ListarAsientosContablesRespuesta { Exito = true })
                .Registrar<ListadoTesoreriaSolicitud, ListadoTesoreriaRespuesta>("/ListarCuentasInstitucionales", _ => new() { Exito = true })
                .Registrar<ListadoTesoreriaSolicitud, ListadoTesoreriaRespuesta>("/ListarConciliacionesBancarias", _ => new() { Exito = true });
            using var canal = new ConstructorSesionEscritorio().ConServidor(servidor).ConstruirCanal();
            var acceso = new PantallaAdministracionViewModel(canal);
            using var asientos = new PantallaAsientosContablesViewModel(canal);
            using var conciliacion = new PantallaConciliacionBancariaViewModel(canal);
            var carpeta = Directory.CreateTempSubdirectory("sicafin-asistente-finanzas-");
            using var modelo = new MainWindowViewModel(new CatalogoPantallas([acceso, asientos, conciliacion]),
                canal, null, null, null, new ServicioProgresoGuias(carpeta.FullName));
            var ventana = new MainWindow { DataContext = modelo };
            try
            {
                acceso.NombreUsuario = "operador";
                acceso.Contrasenia = "ClaveSintetica";
                await acceso.IniciarSesionCommand.ExecuteAsync(null);
                Assert.True(modelo.EstaAutenticado);
                ventana.Show();
                modelo.AbrirAsistenteCommand.Execute(null);
                modelo.AbrirGrupoAsistenteCommand.Execute(GuiasEscritorio.IdGuiaPantalla(typeof(PantallaAsientosContablesViewModel)));
                ventana.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();

                Assert.Same(asientos, modelo.PantallaActiva);
                var vista = Assert.Single(ventana.GetVisualDescendants().OfType<PantallaAsientosContables>());
                var paso = Assert.IsType<GuiaEscritorio>(GuiasEscritorio.Para(asientos)).Pasos[0];
                var control = Assert.Single(vista.GetVisualDescendants().OfType<Control>(),
                    c => c.IsEffectivelyVisible && (paso.Ancla is { } ancla ? c.Name == ancla
                        : paso.NombreObjetivo is { } nombre && AutomationProperties.GetName(c) == nombre));
                var capa = Assert.IsType<CapaAsistenteGuiado>(ventana.FindControl<CapaAsistenteGuiado>("CapaAsistente"));
                var marco = Assert.IsType<Border>(capa.FindControl<Border>("MarcoObjetivo"));
                ComprobarMarco(control);

                modelo.CerrarAyudaCommand.Execute(null);
                modelo.AbrirAsistenteCommand.Execute(null);
                modelo.AbrirGrupoAsistenteCommand.Execute(GuiasEscritorio.IdGuiaPantalla(typeof(PantallaConciliacionBancariaViewModel)));
                modelo.AvanzarPasoAyudaCommand.Execute(null);
                modelo.AvanzarPasoAyudaCommand.Execute(null);
                ActualizarDisposicion();

                Assert.Same(conciliacion, modelo.PantallaActiva);
                var vistaConciliacion = Assert.Single(ventana.GetVisualDescendants().OfType<PantallaConciliacionBancaria>());
                var pestanas = Assert.Single(vistaConciliacion.GetVisualDescendants().OfType<TabControl>());
                var pestana = Assert.Single(pestanas.Items.OfType<TabItem>(),
                    t => AutomationProperties.GetName(t) == "Conciliación bancaria");
                Assert.Equal(0, pestanas.SelectedIndex);
                ComprobarMarco(pestana);

                pestanas.SelectedIndex = 1;
                ActualizarDisposicion();
                var periodo = Assert.IsAssignableFrom<Control>(vistaConciliacion.FindControl<Control>("GuiaPeriodoConciliacionBancaria"));
                ComprobarMarco(periodo);

                void ActualizarDisposicion()
                {
                    ventana.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                    ventana.UpdateLayout();
                }

                void ComprobarMarco(Control objetivo)
                {
                    Assert.True(objetivo.IsEffectivelyVisible);
                    Assert.True(marco.IsEffectivelyVisible);
                    var centroControl = objetivo.TranslatePoint(new Point(objetivo.Bounds.Width / 2, objetivo.Bounds.Height / 2), capa);
                    var centroMarco = marco.TranslatePoint(new Point(marco.Bounds.Width / 2, marco.Bounds.Height / 2), capa);
                    Assert.NotNull(centroControl);
                    Assert.NotNull(centroMarco);
                    Assert.InRange(Math.Abs(centroControl.Value.X - centroMarco.Value.X), 0, 1);
                    Assert.InRange(Math.Abs(centroControl.Value.Y - centroMarco.Value.Y), 0, 1);
                }
            }
            finally
            {
                ventana.Close();
                carpeta.Delete(recursive: true);
            }
        });
}
