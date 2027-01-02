using System.Net.Http;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using Material.Icons;
using Material.Icons.Avalonia;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;
using static SICAFIN.Pruebas.Comun.MenuFluentPrueba;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "U-00")]
public sealed class SeguridadEscritorioPruebas
{
    [Fact]
    public Task DialogoFormulario_AnimaMientrasEjecutaAceptarAunqueOcupadoSeaFalso() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var aceptar = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand(() => liberar.Task);
            var dialogo = new DialogoFormulario { ComandoAceptar = aceptar };
            var ventana = new Window { Content = dialogo, Width = 720, Height = 600 };
            ventana.Show();
            var ejecucion = aceptar.ExecuteAsync(null);
            try
            {
                Dispatcher.UIThread.RunJobs();
                var progreso = Assert.Single(dialogo.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.False(dialogo.Ocupado);
                Assert.True(progreso.IsVisible);
                Assert.True(progreso.IsActive);
            }
            finally
            {
                liberar.TrySetResult();
                await ejecucion;
                ventana.Close();
            }
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task GrillaCamposAdaptativa_DistribuyeDosColumnasYColapsaBajoAnchoLimite()
    {
        await SesionAvalonia.Ejecutar(() =>
        {
            var grilla = new GrillaCamposAdaptativa { AnchoColapso = 600, ColumnasMaximas = 2 };
            grilla.Children.Add(new TextBlock { Text = "Uno" });
            grilla.Children.Add(new TextBlock { Text = "Dos" });

            var ventana = new Window { Width = 900, Height = 300, Content = grilla };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(2, grilla.ColumnDefinitions.Count);

                ventana.Width = 420;
                Dispatcher.UIThread.RunJobs();
                Assert.Single(grilla.ColumnDefinitions);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }

    [Fact]
    public Task GrillaCamposAdaptativa_NoOscilaCercaDelUmbral() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var grilla = new GrillaCamposAdaptativa { AnchoColapso = 600, ColumnasMaximas = 2 };
            grilla.Children.Add(new TextBlock { Text = "Uno" });
            grilla.Children.Add(new TextBlock { Text = "Dos" });
            var ventana = new Window { Width = 640, Height = 300, Content = grilla };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(2, grilla.ColumnDefinitions.Count);
                ventana.Width = 596;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(2, grilla.ColumnDefinitions.Count);
                ventana.Width = 560;
                Dispatcher.UIThread.RunJobs();
                Assert.Single(grilla.ColumnDefinitions);
                ventana.Width = 604;
                Dispatcher.UIThread.RunJobs();
                Assert.Single(grilla.ColumnDefinitions);
                ventana.Width = 640;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(2, grilla.ColumnDefinitions.Count);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    public Task GrillaKpiDistribuyeCincoTarjetasYColapsaEnEstrecho() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var grilla = new GrillaCamposAdaptativa
            {
                AnchoColapso = 700,
                AnchoMinimoColumna = 180,
                ColumnasMaximas = 6,
                ColumnSpacing = 12,
            };
            for (var i = 0; i < 5; i++)
            {
                grilla.Children.Add(new TextBlock { Text = $"Estado {i}" });
            }

            var ventana = new Window { Width = 1080, Height = 400, Content = grilla };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(5, grilla.ColumnDefinitions.Count);
                Assert.All(grilla.Children, tarjeta => Assert.InRange(tarjeta.Bounds.Width, 190, 230));

                ventana.Width = 620;
                Dispatcher.UIThread.RunJobs();
                Assert.Single(grilla.ColumnDefinitions);
                Assert.All(grilla.Children, tarjeta => Assert.InRange(tarjeta.Bounds.Width, 590, 620));
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task CampoContrasenia_AlternaVisibilidadCambioIconoYOcultaAlVaciarTexto()
    {
        await SesionAvalonia.Ejecutar(() =>
        {
            var campo = new CampoContrasenia { Texto = "ClaveSegura123" };
            var ventana = new Window { Width = 500, Height = 180, Content = campo };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var entrada = Assert.IsType<TextBox>(campo.FindControl<TextBox>("EntradaContrasenia"));
                var icono = Assert.IsType<MaterialIcon>(campo.FindControl<MaterialIcon>("IconoRevelar"));

                Assert.Equal('•', entrada.PasswordChar);
                Assert.Equal(MaterialIconKind.EyeOutline, icono.Kind);

                campo.Revelada = true;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal('\0', entrada.PasswordChar);
                Assert.Equal(MaterialIconKind.EyeOffOutline, icono.Kind);

                campo.Texto = string.Empty;
                Dispatcher.UIThread.RunJobs();
                Assert.False(campo.Revelada);
                Assert.Equal('•', entrada.PasswordChar);
                Assert.Equal(MaterialIconKind.EyeOutline, icono.Kind);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task PantallasSeguridad_RenderizanControlesInstitucionalesYConservanComandos()
    {
        using var manejador = new SocketsHttpHandler();
        using var canal = new CanalServicio(manejador);

        await SesionAvalonia.Ejecutar(() =>
        {
            using var usuariosVm = new PantallaUsuariosViewModel(canal);
            var vistaUsuarios = new PantallaUsuarios { DataContext = usuariosVm };
            using var crearRolVm = new PantallaCrearRolViewModel(canal);
            var vistaCrearRol = new PantallaCrearRol { DataContext = crearRolVm };
            using var suplenciaVm = new PantallaSuplenciaViewModel(canal);
            var vistaSuplencia = new PantallaSuplencia { DataContext = suplenciaVm };

            var ventana = new Window { Width = 1200, Height = 860 };
            try
            {
                ventana.Content = vistaUsuarios;
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var encabezadoUsuarios = Assert.Single(vistaUsuarios.GetLogicalDescendants().OfType<EncabezadoPagina>());
                Assert.Equal("Usuarios del sistema", encabezadoUsuarios.Titulo);
                Assert.Contains(vistaUsuarios.GetLogicalDescendants().OfType<TextBlock>(),
                    texto => texto.Text == "Cuentas de usuario");
                Assert.Single(vistaUsuarios.GetLogicalDescendants().OfType<BarraFiltros>());
                var tablaUsuarios = Assert.Single(vistaUsuarios.GetLogicalDescendants().OfType<TablaEstandar>());
                Assert.False(tablaUsuarios.IsVisible);
                Assert.Single(vistaUsuarios.GetLogicalDescendants().OfType<PaginacionControl>());
                Assert.Single(vistaUsuarios.GetLogicalDescendants().OfType<EstadoVacio>());
                Assert.Empty(vistaUsuarios.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.Single(vistaUsuarios.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(vistaUsuarios.GetLogicalDescendants().OfType<ProgressBar>());
                Assert.DoesNotContain(vistaUsuarios.GetLogicalDescendants().OfType<TextBlock>(),
                    texto => texto.Text == "ÚLTIMO ACCESO");
                Assert.Equal(820, tablaUsuarios.AnchoMinimoContenido);

                const string usuarioId = "9c87f77b-deed-55a2-ac01-f70f80e03581";
                var filaPrueba = new FilaUsuarioTabla(usuarioId, "cuenta.prueba", null, string.Empty, null, "Activo", true, false);
                usuariosVm.EstablecerAutorizacionAcceso(true);
                usuariosVm.AbrirModalAccesoFilaCommand.Execute(filaPrueba);
                Assert.True(usuariosVm.MostrarModalAcceso);
                Assert.Equal(usuarioId, usuariosVm.UsuarioAccesoId);

                var dialogoAcceso = new DialogoAccesoUsuario { DataContext = usuariosVm };
                ventana.Content = dialogoAcceso;
                Dispatcher.UIThread.RunJobs();
                Assert.Single(dialogoAcceso.GetLogicalDescendants().OfType<GrillaCamposAdaptativa>());
                Assert.IsType<Button>(dialogoAcceso.FindControl<Button>("BotonPrepararDesbloqueo"));
                Assert.IsType<Button>(dialogoAcceso.FindControl<Button>("BotonPrepararBaja"));
                Assert.Equal(2, dialogoAcceso.GetLogicalDescendants().OfType<FAInfoBar>().Count());
                usuariosVm.CerrarModalAccesoCommand.Execute(null);
                Assert.False(usuariosVm.MostrarModalAcceso);

                ventana.Content = vistaCrearRol;
                Dispatcher.UIThread.RunJobs();

                var encabezadoRol = Assert.Single(vistaCrearRol.GetLogicalDescendants().OfType<EncabezadoPagina>());
                Assert.Equal("Roles y permisos", encabezadoRol.Titulo);
                Assert.Contains(vistaCrearRol.GetLogicalDescendants().OfType<TextBlock>(),
                    texto => texto.Text == "Perfiles registrados");
                Assert.Single(vistaCrearRol.GetLogicalDescendants().OfType<GrillaCamposAdaptativa>());
                Assert.Single(vistaCrearRol.GetLogicalDescendants().OfType<PaginacionControl>());
                Assert.Single(vistaCrearRol.GetLogicalDescendants().OfType<EstadoVacio>());
                var avisosRol = vistaCrearRol.GetLogicalDescendants().OfType<FAInfoBar>().ToArray();
                Assert.Single(avisosRol);
                Assert.Single(vistaCrearRol.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(vistaCrearRol.GetLogicalDescendants().OfType<ProgressBar>());
                Assert.DoesNotContain(avisosRol, aviso => aviso.IsOpen);
                Assert.False(crearRolVm.MostrarFormulario);
                crearRolVm.AlternarFormularioCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(crearRolVm.MostrarFormulario);
                Assert.Contains(vistaCrearRol.GetLogicalDescendants().OfType<TextBlock>(),
                    texto => texto.Text == "Permisos y topes opcionales");
                Assert.DoesNotContain(vistaCrearRol.GetLogicalDescendants().OfType<TextBlock>(),
                    texto => texto.Text?.Contains("Ejemplo: d13.", StringComparison.OrdinalIgnoreCase) == true);
                Assert.DoesNotContain(vistaCrearRol.GetVisualDescendants().OfType<TextBox>(), entrada => entrada.AcceptsReturn && entrada.IsEffectivelyVisible);
                Assert.Same(crearRolVm.CrearCommand, Assert.IsType<Button>(vistaCrearRol.FindControl<Button>("BotonCrearRol")).Command);
                Assert.Single(vistaCrearRol.GetLogicalDescendants().OfType<EtiquetaIcono>());

                ventana.Content = vistaSuplencia;
                Dispatcher.UIThread.RunJobs();

                var encabezadoSuplencia = Assert.Single(vistaSuplencia.GetLogicalDescendants().OfType<EncabezadoPagina>());
                Assert.Equal("Suplencia de cumplimiento", encabezadoSuplencia.Titulo);
                Assert.Contains(vistaSuplencia.GetLogicalDescendants().OfType<TextBlock>(),
                    texto => texto.Text == "Suplencias registradas");
                Assert.Single(vistaSuplencia.GetLogicalDescendants().OfType<TablaEstandar>());
                Assert.Single(vistaSuplencia.GetLogicalDescendants().OfType<PaginacionControl>());
                Assert.Single(vistaSuplencia.GetLogicalDescendants().OfType<EstadoVacio>());
                Assert.Empty(vistaSuplencia.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.Single(vistaSuplencia.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(vistaSuplencia.GetLogicalDescendants().OfType<ProgressBar>());

                suplenciaVm.EstablecerAutorizacion(puedeRegistrar: true, puedeCerrar: true);
                suplenciaVm.AbrirModalRegistroCommand.Execute(null);
                Assert.IsType<FormularioRegistrarSuplencia>(suplenciaVm.ModeloFormularioFlotante);
                var dialogoSuplencia = new DialogoRegistrarSuplencia { DataContext = new FormularioRegistrarSuplencia(suplenciaVm) };
                ventana.Content = dialogoSuplencia;
                Dispatcher.UIThread.RunJobs();
                Assert.IsAssignableFrom<CalendarDatePicker>(dialogoSuplencia.FindControl<Control>("SelectorDesde"));
                Assert.IsAssignableFrom<CalendarDatePicker>(dialogoSuplencia.FindControl<Control>("SelectorHasta"));
                Assert.Same(suplenciaVm.RegistrarCommand, Assert.IsType<Button>(dialogoSuplencia.FindControl<Button>("BotonRegistrarSuplencia")).Command);
                Assert.Single(dialogoSuplencia.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Equal(2, dialogoSuplencia.GetLogicalDescendants().OfType<CampoFecha>().Count());

                using var gestionVm = new PantallaGestionDocumentalViewModel(canal);
                var vistaGestion = new PantallaGestionDocumental { DataContext = gestionVm };
                ventana.Content = vistaGestion;
                gestionVm.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(vistaGestion.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.Single(vistaGestion.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(vistaGestion.GetLogicalDescendants().OfType<ProgressBar>());
                Assert.Equal(2, vistaGestion.GetLogicalDescendants().OfType<CampoFecha>().Distinct().Count());

                using var autorizacionesVm = new PantallaAutorizacionesExternasViewModel(canal);
                var vistaAutorizaciones = new PantallaAutorizacionesExternas { DataContext = autorizacionesVm };
                ventana.Content = vistaAutorizaciones;
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(vistaAutorizaciones.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.Single(vistaAutorizaciones.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(vistaAutorizaciones.GetLogicalDescendants().OfType<ProgressBar>());

                using var capacidadesVm = new PantallaCapacidadesInstitucionalesViewModel(canal);
                var vistaCapacidades = new PantallaCapacidadesInstitucionales { DataContext = capacidadesVm };
                ventana.Content = vistaCapacidades;
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(vistaCapacidades.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.Single(vistaCapacidades.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(vistaCapacidades.GetLogicalDescendants().OfType<ProgressBar>());

                var dialogoAutorizacion = new DialogoAutorizacionExterna
                {
                    DataContext = new FormularioAutorizacionExterna(autorizacionesVm),
                };
                ventana.Content = dialogoAutorizacion;
                Dispatcher.UIThread.RunJobs();
                Assert.Single(dialogoAutorizacion.GetLogicalDescendants().OfType<CampoFecha>());
                Assert.Single(dialogoAutorizacion.GetLogicalDescendants().OfType<FAProgressRing>());

                var dialogoCapacidad = new DialogoCapacidadInstitucional
                {
                    DataContext = new FormularioCapacidadInstitucional(capacidadesVm),
                };
                ventana.Content = dialogoCapacidad;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(2, dialogoCapacidad.GetLogicalDescendants().OfType<CampoFecha>().Count());
                Assert.Single(dialogoCapacidad.GetLogicalDescendants().OfType<FAProgressRing>());
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task ModalSuplencia_CubreLaVentanaCompletaYBloqueaAmbasBarras() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var manejador = new SocketsHttpHandler();
            using var canal = new CanalServicio(manejador);
            using var suplencia = new PantallaSuplenciaViewModel(canal);
            using var principal = new MainWindowViewModel
            {
                PantallaActiva = suplencia,
                Pantallas = [suplencia],
                EstaAutenticado = true,
                UsuarioAutenticado = "usuario.prueba",
            };
            var ventana = new MainWindow { DataContext = principal, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var modal = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("ModalCerrarSuplencia"));
                var lateral = Assert.IsAssignableFrom<Control>(ventana.FindControl<Control>("BarraLateralPrincipal"));
                var superior = Assert.IsAssignableFrom<Control>(ventana.FindControl<Control>("BarraSuperiorPrincipal"));
                Assert.False(modal.IsVisible);
                Assert.True(lateral.IsEffectivelyEnabled);
                Assert.True(superior.IsEffectivelyEnabled);
                var menu = Assert.IsType<Button>(superior.FindControl<Button>("MenuAdministracion"));
                var superficieMenu = Assert.Single(menu.GetVisualDescendants().OfType<ContentPresenter>(),
                    p => p.Name == "PART_ContentPresenter" && ReferenceEquals(p.TemplatedParent, menu));
                var colorMenu = Assert.IsAssignableFrom<ISolidColorBrush>(superficieMenu.Background).Color;
                var opacidadMenu = menu.Opacity;

                suplencia.CambiarUsuario(Guid.CreateVersion7());
                suplencia.EstablecerAutorizacion(puedeRegistrar: true, puedeCerrar: true);
                suplencia.AbrirCierreCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(modal.IsVisible);
                Assert.Equal(ventana.ClientSize, modal.Bounds.Size);
                Assert.False(lateral.IsEffectivelyEnabled);
                Assert.False(superior.IsEffectivelyEnabled);
                Assert.Equal(colorMenu, Assert.IsAssignableFrom<ISolidColorBrush>(superficieMenu.Background).Color);
                Assert.Equal(opacidadMenu, menu.Opacity);

                var formulario = Assert.IsType<DialogoCierreSuplencia>(ventana.FindControl<DialogoCierreSuplencia>("FormularioCierreSuplencia"));
                var dialogo = Assert.IsType<DialogoFormulario>(formulario.FindControl<DialogoFormulario>("DialogoCerrarSuplencia"));
                Assert.Same(suplencia.CerrarCommand, formulario.FindControl<Button>("BotonCerrarSuplencia")!.Command);
                var avisoCierre = Assert.Single(formulario.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.Equal(FAInfoBarSeverity.Informational, avisoCierre.Severity);
                Assert.Single(formulario.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(formulario.GetLogicalDescendants().OfType<ProgressBar>());
                suplencia.Revocar = true;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(FAInfoBarSeverity.Warning, avisoCierre.Severity);
                suplencia.Revocar = false;
                Dispatcher.UIThread.RunJobs();
                var selector = Assert.IsAssignableFrom<CalendarDatePicker>(formulario.FindControl<Control>("SelectorFechaCierre"));
                Assert.Equal("dd/MM/yyyy", selector.CustomDateFormatString);
                selector.SetCurrentValue(CalendarDatePicker.SelectedDateProperty, new DateTime(2026, 12, 3));
                Assert.Equal(new DateOnly(2026, 12, 3), DateOnly.FromDateTime(suplencia.FechaCierre!.Value.Date));

                dialogo.ComandoCancelar!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modal.IsVisible);
                Assert.True(lateral.IsEffectivelyEnabled);
                Assert.True(superior.IsEffectivelyEnabled);
                Assert.Null(suplencia.FechaCierre);

                using var usuarios = new PantallaUsuariosViewModel(canal);
                principal.PantallaActiva = usuarios;
                usuarios.AbrirFormularioNuevoUsuarioCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                var alta = Assert.IsAssignableFrom<Control>(ventana.FindControl<Control>("ModalNuevoUsuario"));
                Assert.True(alta.IsVisible);
                Assert.Equal(ventana.ClientSize, alta.Bounds.Size);
                Assert.False(lateral.IsEffectivelyEnabled);
                var formularioAlta = Assert.IsType<DialogoNuevoUsuario>(ventana.FindControl<DialogoNuevoUsuario>("FormularioNuevoUsuario"));
                Assert.Empty(formularioAlta.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.Single(formularioAlta.GetLogicalDescendants().OfType<FAProgressRing>());
                var campoClave = Assert.IsType<CampoContrasenia>(formularioAlta.FindControl<CampoContrasenia>("CampoClaveInicial"));
                usuarios.ContraseniaInicial = "ClaveTemporal2026";
                Assert.Equal("ClaveTemporal2026", campoClave.Texto);
                var fechaAlta = Assert.IsAssignableFrom<CalendarDatePicker>(formularioAlta.FindControl<Control>("CampoFechaAlta"));
                fechaAlta.SetCurrentValue(CalendarDatePicker.SelectedDateProperty, new DateTime(2026, 12, 3));
                Assert.Equal("2026-12-03", usuarios.FechaAlta);
                Assert.Same(usuarios.CrearUsuarioCommand, formularioAlta.FindControl<Button>("BotonCrearUsuario")!.Command);

                usuarios.CerrarFormularioNuevoUsuarioCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(alta.IsVisible);
                Assert.True(lateral.IsEffectivelyEnabled);

                usuarios.AbrirPanelRolesCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                var panel = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("PanelRolesUsuario"));
                var superficie = Assert.IsType<SuperficieModal>(ventana.FindControl<SuperficieModal>("SuperficieRolesUsuario"));
                var roles = Assert.IsType<PanelRolesUsuario>(ventana.FindControl<PanelRolesUsuario>("FormularioRolesUsuario"));
                Assert.Single(roles.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.True(panel.IsVisible);
                Assert.True(panel.Lateral);
                Assert.Equal(ventana.ClientSize, panel.Bounds.Size);
                Assert.False(superior.IsEffectivelyEnabled);
                Assert.Equal(panel.Bounds.Width, superficie.Bounds.Right, precision: 1);
                Assert.InRange(superficie.Bounds.Width, 1, 560);
                var camposRoles = Assert.Single(roles.GetLogicalDescendants().OfType<GrillaCamposAdaptativa>());
                Assert.Equal(430, camposRoles.AnchoColapso);
                Assert.Equal(2, camposRoles.ColumnDefinitions.Count);
                ventana.Width = 1024;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(ventana.ClientSize, panel.Bounds.Size);
                Assert.Equal(panel.Bounds.Width, superficie.Bounds.Right, precision: 1);
                Assert.Same(usuarios.AsignarRolCommand, roles.FindControl<Button>("BotonAsignarRol")!.Command);
                Assert.Same(usuarios.RetirarRolCommand, roles.FindControl<Button>("BotonRetirarRol")!.Command);
                usuarios.CerrarPanelRolesCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(panel.IsVisible);
                Assert.True(superior.IsEffectivelyEnabled);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task CampoFecha_InsertaSeparadoresYRechazaLetras() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var selector = new CampoFecha();
            var ventana = new Window { Content = selector };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var entrada = Assert.Single(selector.GetVisualDescendants().OfType<TextBox>(), c => c.Name == "PART_TextBox");
                entrada.Focus();
                foreach (var caracter in "03x1220267")
                {
                    entrada.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = caracter.ToString() });
                    Dispatcher.UIThread.RunJobs();
                }

                Assert.Equal("03/12/2026", entrada.Text);
                entrada.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(new DateTime(2026, 12, 3), selector.SelectedDate);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task BarraSuperiorYBarraLateral_SeparanSeguridadYAdministracionDelMenuLateral()
    {
        using var composicion = new Composicion(new SocketsHttpHandler());
        var modelo = composicion.ModeloPrincipal;
        var pantallas = composicion.Catalogo.Pantallas
            .Where(p => p is not PantallaAdministracionViewModel)
            .ToArray();
        modelo.Pantallas = pantallas;
        modelo.EstaAutenticado = true;
        var usuariosVm = Assert.Single(pantallas.OfType<PantallaUsuariosViewModel>());
        modelo.PantallaActiva = usuariosVm;

        Assert.Empty(modelo.PantallasBarraLateral);
        Assert.Contains(modelo.PantallasMenuInstitucion, p => p is PantallaSociosViewModel);
        Assert.Contains(modelo.PantallasMenuInstitucion, p => p is PantallaConsentimientoViewModel);

        await SesionAvalonia.Ejecutar(() =>
        {
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var barraSuperior = Assert.Single(ventana.GetLogicalDescendants().OfType<BarraSuperior>());
                var menuAdmin = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuAdministracion"));
                Assert.True(menuAdmin.IsVisible);
                Assert.Contains("activo", menuAdmin.Classes);
                Assert.True(modelo.EsModuloAdministracion);
                Assert.False(modelo.EsModuloInstitucion);

                var flyout = Assert.IsType<FAMenuFlyout>(menuAdmin.Flyout);
                var accesos = Elementos(flyout.Items);
                Assert.Equal(["Usuarios", "Organización", "Sistema", "Productos"],
                    accesos.Select(TextoMenu));
                void AbrirMenu(FAMenuFlyoutItem item)
                {
                    item.Command!.Execute(item.CommandParameter);
                    Dispatcher.UIThread.RunJobs();
                }

                void AbrirTarjeta(string titulo)
                {
                    var boton = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(),
                        b => b.IsEffectivelyVisible && b.CommandParameter is AccesoSeccion acceso && acceso.Titulo == titulo);
                    Assert.Equal(2, boton.GetVisualDescendants()
                        .OfType<Material.Icons.Avalonia.MaterialIcon>().Count());
                    boton.Command!.Execute(boton.CommandParameter);
                    Dispatcher.UIThread.RunJobs();
                }

                AbrirMenu(Assert.Single(
                    Assert.IsType<FAMenuFlyoutSubItem>(accesos[0]).Items.OfType<FAMenuFlyoutItem>(),
                    item => item.Text == "Ver Usuarios"));
                Assert.Contains(modelo.SeccionAbierta!.Accesos, a => a.Titulo == "Roles y permisos");
                var submenuSistema = Elementos(Assert.IsType<FAMenuFlyoutSubItem>(accesos[2]).Items);
                var submenuCatalogos = Assert.Single(submenuSistema.OfType<FAMenuFlyoutSubItem>(),
                    item => item.Text == "Catálogos");
                Assert.Contains(submenuCatalogos.Items.OfType<FAMenuFlyoutItem>(),
                    item => item.Text == "Consultar traducción de códigos");
                AbrirMenu(Assert.Single(submenuSistema.OfType<FAMenuFlyoutItem>(), item => item.Text == "Ver Sistema"));
                Assert.Equal("Sistema", modelo.SeccionAbierta?.Titulo);
                var opcionesSistema = modelo.SeccionAbierta!.Accesos;
                Assert.Contains(opcionesSistema, acceso => acceso.Titulo == "Listas de control");
                Assert.Contains(opcionesSistema, acceso => acceso.Titulo == "Factores de riesgo");
                Assert.Contains(opcionesSistema, acceso => acceso.Titulo == "Señales de alerta");
                AbrirTarjeta("Catálogos");
                Assert.Equal(["Catálogos externos", "Cargar catálogo externo", "Consultar traducción de códigos"],
                    modelo.SeccionAbierta!.Accesos.Select(a => a.Titulo));
                AbrirTarjeta("Catálogos externos");
                Assert.Equal("Catálogos externos", modelo.PantallaActiva?.Titulo);
                Assert.DoesNotContain(ventana.GetVisualDescendants().OfType<ItemsControl>(),
                    control => control.Name == "OpcionesAdministracion");

                var menuInstitucion = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuInstitucion"));
                var gruposInstitucion = Elementos(Assert.IsType<FAMenuFlyout>(menuInstitucion.Flyout).Items);
                Assert.Equal(
                    ["Socios", "Créditos", "Ahorros", "Caja y ventanilla", "Gobierno", "Cumplimiento", "Privacidad y seguridad", "Historial de auditoría", "Auditoría interna"],
                    gruposInstitucion.Select(TextoMenu));
                void AbrirPortada(FAMenuFlyoutItemBase grupo, string titulo)
                {
                    if (grupo is FAMenuFlyoutItem item)
                    {
                        AbrirMenu(item);
                        return;
                    }

                    AbrirMenu(Assert.Single(
                        Assert.IsType<FAMenuFlyoutSubItem>(grupo).Items.OfType<FAMenuFlyoutItem>(),
                        item => item.Text == $"Ver {titulo}"));
                }

                AbrirPortada(gruposInstitucion[4], "Gobierno");
                Assert.Contains(modelo.SeccionAbierta!.Accesos, a => a.Titulo == "Adoptar resolución");
                AbrirPortada(gruposInstitucion[1], "Créditos");
                Assert.Equal(
                    [
                        "Listado de créditos",
                        "Solicitud y expediente",
                        "Comité, concesión y desembolso",
                        "Garantías y garantes",
                        "Cobranza, diferimiento y precancelación",
                    ],
                    modelo.SeccionAbierta!.Accesos.Select(a => a.Titulo));
                AbrirPortada(gruposInstitucion[2], "Ahorros");
                Assert.Equal(["Apertura de cuenta de ahorro", "Bloqueos y medidas sobre cuentas", "Depósitos, retiros y transferencias"],
                    modelo.SeccionAbierta!.Accesos.Select(a => a.Titulo));
                AbrirPortada(gruposInstitucion[3], "Caja y ventanilla");
                Assert.Equal(["Turnos y arqueo", "Cobros de cuotas y cargos", "Movimientos con bóveda", "Supervisión de caja", "Recaudación compuesta y fondos"],
                    modelo.SeccionAbierta!.Accesos.Select(a => a.Titulo));
                var itemsSocios = Assert.IsType<FAMenuFlyoutSubItem>(gruposInstitucion[0]).Items.OfType<FAMenuFlyoutItem>().ToArray();
                Assert.Equal("Ver Socios", itemsSocios[0].Text);
                Assert.Equal(["Lista de socios", "Ficha de socio", "Admisión de socio",
                    "Liquidación de haberes", "Consentimiento de datos", "Empleados y proveedores"],
                    itemsSocios.Skip(1).Select(item => item.Text));
                AbrirMenu(itemsSocios.Single(item => item.Text == "Ficha de socio"));
                Assert.IsType<PantallaFichaSocioViewModel>(modelo.PantallaActiva);
                AbrirMenu(itemsSocios.Single(item => item.Text == "Lista de socios"));
                Assert.True(Assert.IsType<PantallaSociosViewModel>(modelo.PantallaActiva).MostrarPadron);
                AbrirPortada(gruposInstitucion[0], "Socios");
                Assert.Equal(
                    [
                        "Lista de socios",
                        "Ficha de socio",
                        "Admisión de socio",
                        "Liquidación de haberes",
                        "Consentimiento de datos",
                        "Empleados y proveedores",
                    ],
                    modelo.SeccionAbierta!.Accesos.Select(a => a.Titulo));
                AbrirTarjeta("Lista de socios");
                Assert.IsType<PantallaSociosViewModel>(modelo.PantallaActiva);
                Assert.True(modelo.EsModuloInstitucion);

                void PulsarRuta(string titulo)
                {
                    var item = Assert.Single(ventana.GetVisualDescendants().OfType<FABreadcrumbBarItem>(),
                        i => i.IsEffectivelyVisible && Equals(i.Content, titulo));
                    var boton = Assert.Single(item.GetVisualDescendants().OfType<Button>(),
                        b => b.IsEffectivelyVisible);
                    boton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                }

                PulsarRuta("Socios");
                Assert.Equal("Socios", Assert.Single(ventana.GetVisualDescendants().OfType<EncabezadoPagina>(),
                    e => e.IsEffectivelyVisible).Titulo);
                PulsarRuta("Inicio");
                var inicio = Assert.Single(ventana.GetVisualDescendants().OfType<PantallaInicio>(),
                    vista => vista.IsEffectivelyVisible);
                Assert.Equal("Inicio", Avalonia.Automation.AutomationProperties.GetName(inicio));


                var menuContable = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuContabilidad"));
                var menuReportes = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuReportes"));
                Assert.True(menuReportes.IsVisible);
                var gruposContabilidad = Elementos(Assert.IsType<FAMenuFlyout>(menuContable.Flyout).Items);
                Assert.Equal(["Registro y cierre", "Tesorería", "Riesgo de cartera"],
                    gruposContabilidad.Select(TextoMenu));

                var opcionesReportes = Elementos(Assert.IsType<FAMenuFlyout>(menuReportes.Flyout).Items);
                Assert.Equal(["Ver Reportes", "Reportes contables y exportación", "Estados financieros y firmas", "Estructuras de reporte y envíos", "Créditos atrasados"],
                    opcionesReportes.Select(TextoMenu));
                var verReportes = Assert.IsType<FAMenuFlyoutItem>(opcionesReportes[0]);
                verReportes.Command!.Execute(verReportes.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Inicio › Reportes", modelo.SeccionAbierta?.Ruta);
                Assert.True(modelo.EsModuloReportes);
                Assert.False(modelo.EsModuloContabilidad);

                AbrirPortada(gruposContabilidad[0], "Registro y cierre");
                Assert.Contains(modelo.SeccionAbierta!.Accesos, a => a.Titulo == "Cuentas contables");
                var contabilidad = Assert.Single(pantallas.OfType<PantallaContabilidadViewModel>());
                AbrirTarjeta("Cuentas contables");
                Dispatcher.UIThread.RunJobs();
                var selectorContable = Assert.Single(ventana.GetVisualDescendants().OfType<TabControl>(),
                    p => p.Name == "SeccionesCuentasContables");
                Assert.Equal(["Plan de cuentas", "Matriz contable", "Conceptos de nómina", "Importar plan de cuentas"],
                    selectorContable.Items.OfType<TabItem>().Select(tab => Assert.IsType<string>(tab.Header)));
                var cuenta = contabilidad.Cuenta;
                cuenta.Codigo = "1101";
                foreach (var seccion in Enum.GetValues<SeccionContable>())
                {
                    selectorContable.SelectedIndex = (int)seccion;
                    Dispatcher.UIThread.RunJobs();
                    Assert.Same(contabilidad, modelo.PantallaActiva);
                    Assert.Same(cuenta, contabilidad.Cuenta);
                    Assert.Equal("1101", contabilidad.Cuenta.Codigo);
                    var encabezado = Assert.Single(ventana.GetVisualDescendants().OfType<EncabezadoPagina>());
                    Assert.Equal("Cuentas contables", encabezado.Titulo);
                    Assert.Equal(seccion, contabilidad.SeccionActiva);
                    if (seccion is SeccionContable.Nomina or SeccionContable.Importacion)
                    {
                        var formulario = Assert.Single(ventana.GetVisualDescendants().OfType<Border>(),
                            b => b.IsEffectivelyVisible && b.Name is "FormularioNomina" or "FormularioImportacion");
                        Assert.Equal($"Formulario{seccion}", formulario.Name);
                    }
                    else
                    {
                        var comandoEsperado = seccion == SeccionContable.Cuenta
                            ? contabilidad.AbrirFormularioCuentaCommand
                            : contabilidad.AbrirFormularioMatrizCommand;
                        Assert.Contains(ventana.GetVisualDescendants().OfType<Button>(),
                            b => b.IsEffectivelyVisible && ReferenceEquals(b.Command, comandoEsperado));
                    }
                }

                modelo.PantallaActiva = usuariosVm;
                var sinContabilidad = pantallas.Where(p => !modelo.PantallasMenuContabilidad.Contains(p)).ToArray();
                modelo.Pantallas = sinContabilidad;
                var primerGrupoContabilidad = Assert.IsType<FAMenuFlyoutSubItem>(gruposContabilidad[0]);
                var primerAcceso = primerGrupoContabilidad.Items.OfType<FAMenuFlyoutItem>().First();
                primerAcceso.Command!.Execute(primerAcceso.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.False(menuContable.IsVisible);
                Assert.Same(usuariosVm, modelo.PantallaActiva);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task TablaEstandar_Y_PaginacionControl_SincronizanAnchoYPaginanCorrectamente()
    {
        var paginador = new PaginadorLista<string>(tamanoPagina: 8);
        paginador.RefrescarFuente(Enumerable.Range(1, 18).Select(i => $"Registro {i}"));

        Assert.Equal(3, paginador.TotalPaginas);
        Assert.Equal(1, paginador.MostrandoDesde);
        Assert.Equal(8, paginador.MostrandoHasta);
        Assert.Equal(8, paginador.Elementos.Count);

        paginador.PaginaSiguienteCommand.Execute(null);
        Assert.Equal(2, paginador.PaginaActual);
        Assert.Equal(9, paginador.MostrandoDesde);
        Assert.Equal(16, paginador.MostrandoHasta);

        paginador.IrAPaginaCommand.Execute(3);
        Assert.Equal(3, paginador.PaginaActual);
        Assert.Equal(2, paginador.Elementos.Count);

        paginador.PaginaAnteriorCommand.Execute(null);
        Assert.Equal(2, paginador.PaginaActual);

        await SesionAvalonia.Ejecutar(() =>
        {
            var tabla = new TablaEstandar
            {
                Encabezado = new Grid { ColumnDefinitions = new ColumnDefinitions("130,*,170") },
                Filas = new TextBlock { Text = "Contenido" },
                Pie = new PaginacionControl { DataContext = paginador },
            };

            var ventana = new Window { Width = 900, Height = 500, Content = tabla };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var paginacion = Assert.IsType<PaginacionControl>(tabla.Pie);
                Assert.Contains(":estrecho", paginacion.Classes);
                Assert.True(tabla.AnchoContenido >= tabla.AnchoMinimoContenido);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task DialogoFormulario_Y_SuperficieModal_ConfiguranGeometriaYEstado()
    {
        await SesionAvalonia.Ejecutar(() =>
        {
            var superficie = new SuperficieModal();
            superficie.Configurar(lateral: false, new Size(1280, 800), anchoDialogo: 640);
            Assert.Equal(HorizontalAlignment.Center, superficie.HorizontalAlignment);
            Assert.Equal(640, superficie.Width);

            superficie.Configurar(lateral: true, new Size(1280, 800), anchoDialogo: 640);
            Assert.Equal(HorizontalAlignment.Right, superficie.HorizontalAlignment);
            Assert.Equal(VerticalAlignment.Stretch, superficie.VerticalAlignment);
            Assert.Equal(560, superficie.Width);

            var dialogo = new DialogoFormulario
            {
                Titulo = "Nuevo registro",
                Subtitulo = "Complete los campos.",
                MensajeError = "Error de prueba",
                Ocupado = true,
            };

            using var principal = new MainWindowViewModel();
            var ventana = new Window { Width = 900, Height = 700, Content = dialogo, DataContext = principal };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Null(dialogo.FindControl<Border>("AlertaError"));
                Assert.True(dialogo.IsVisible);
                Assert.True(principal.HayNotificacionAbierta);
                Assert.Equal("Error de prueba", principal.MensajeNotificacion);
                dialogo.MensajeError = "Error de la operación.";
                principal.MostrarNotificacion(TipoNotificacion.Error, "Error de la operación. (E-PRUEBA)");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Error de la operación. (E-PRUEBA)", principal.MensajeNotificacion);
                Assert.True(Assert.IsType<StackPanel>(dialogo.FindControl<StackPanel>("FilaOcupado")).IsVisible);
                Assert.Single(dialogo.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(dialogo.GetLogicalDescendants().OfType<ProgressBar>());
                Assert.False(Assert.IsType<Button>(dialogo.FindControl<Button>("BotonCancelar")).IsEnabled);
                Assert.False(Assert.IsType<ContentControl>(dialogo.FindControl<ContentControl>("ContenedorAccionesAdicionales")).IsEnabled);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task MainWindow_NotificacionFlotante_MuestraClasificaYCierraAutomaticamente()
    {
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        using var servidor = new ServidorGrpcSimulado()
            .Registrar<CrearRolSolicitud, CrearRolRespuesta>(
                "/CrearRol",
                _ => new CrearRolRespuesta
                {
                    Exito = false,
                    Error = new Error
                    {
                        Codigo = "E-AUD-019",
                        Mensaje = "Ya existe un rol registrado con ese nombre.",
                    },
                });
        using var composicion = new Composicion(servidor, opcionesCanal: null, apariencia: null, despachadorUi: null, reloj: reloj);
        var modelo = composicion.ModeloPrincipal;

        var rolesVm = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaCrearRolViewModel>());
        modelo.EstaAutenticado = true;
        modelo.PantallaActiva = rolesVm;

        await SesionAvalonia.EjecutarAsync(async () =>
        {
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var tarjeta = Assert.IsType<Border>(ventana.FindControl<Border>("NotificacionFlotante"));
                Assert.False(tarjeta.IsVisible);

                rolesVm.PublicarAviso(TipoNotificacion.Exito, "Rol creado correctamente.");
                Dispatcher.UIThread.RunJobs();

                Assert.True(modelo.HayNotificacionAbierta);
                Assert.True(tarjeta.IsVisible);
                Assert.Equal(TipoNotificacion.Exito, modelo.TipoNotificacionActual);
                Assert.Equal("Operación exitosa", modelo.TituloNotificacion);
                var paginaRol = Assert.Single(ventana.GetVisualDescendants().OfType<PantallaCrearRol>());
                Assert.Null(paginaRol.FindControl<SelectableTextBlock>("ResultadoOperacion"));
                Assert.Equal("Rol creado correctamente.", modelo.MensajeNotificacion);

                const string rolId = "8c87f77b-deed-55a2-ac01-f70f80e03581";
                rolesVm.RolSeleccionado = new FilaRolTabla(rolId, "Rol de prueba", 0, []);
                Dispatcher.UIThread.RunJobs();
                Assert.Null(paginaRol.FindControl<SelectableTextBlock>("IdentificadorRolSeleccionado"));
                Assert.DoesNotContain(paginaRol.GetVisualDescendants().OfType<TextBlock>(), texto => texto.Text == rolId);

                modelo.CerrarNotificacionCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modelo.HayNotificacionAbierta);
                Assert.False(tarjeta.IsVisible);
                Assert.Null(paginaRol.FindControl<SelectableTextBlock>("ResultadoOperacion"));

                rolesVm.PublicarAviso(TipoNotificacion.Error, "Ingrese un nombre de hasta 200 caracteres.");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(TipoNotificacion.Error, modelo.TipoNotificacionActual);
                Assert.True(tarjeta.IsVisible);

                rolesVm.Nombre = "Duplicado";
                rolesVm.PermisosTexto = "d1.depositar;0";
                await rolesVm.CrearCommand.ExecuteAsync(null);
                Assert.Equal(TipoNotificacion.Error, modelo.TipoNotificacionActual);
                Assert.Equal("Ya existe un rol registrado con ese nombre.", rolesVm.Mensaje);
                modelo.CerrarNotificacionCommand.Execute(null);
                await rolesVm.CrearCommand.ExecuteAsync(null);
                Assert.Contains("E-AUD-019", modelo.MensajeNotificacion);
                Assert.True(modelo.HayNotificacionAbierta);
                Assert.Equal(TipoNotificacion.Error, modelo.TipoNotificacionActual);
                reloj.Advance(TimeSpan.FromSeconds(3));
                Dispatcher.UIThread.RunJobs();
                Assert.True(tarjeta.IsVisible);
                modelo.CerrarNotificacionCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(tarjeta.IsVisible);

                rolesVm.PublicarAviso(TipoNotificacion.Exito, "Rol creado correctamente.");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(TipoNotificacion.Exito, modelo.TipoNotificacionActual);
                Assert.True(tarjeta.IsVisible);
                await VerificarAutocierreAsync();

                foreach (var tipo in new[] { TipoNotificacion.Informacion, TipoNotificacion.Advertencia })
                {
                    rolesVm.PublicarAviso(tipo, "Aviso de prueba.");
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(tipo, modelo.TipoNotificacionActual);
                    Assert.True(tarjeta.IsVisible);
                    await VerificarAutocierreAsync();
                }

                async Task VerificarAutocierreAsync()
                {
                    var cierreNotificacion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    System.ComponentModel.PropertyChangedEventHandler alCambiar = (_, e) =>
                    {
                        if (e.PropertyName == nameof(MainWindowViewModel.HayNotificacionAbierta) && !modelo.HayNotificacionAbierta)
                        {
                            cierreNotificacion.TrySetResult();
                        }
                    };
                    modelo.PropertyChanged += alCambiar;
                    try
                    {
                        reloj.Advance(TimeSpan.FromMilliseconds(2999));
                        Dispatcher.UIThread.RunJobs();
                        Assert.True(modelo.HayNotificacionAbierta);
                        reloj.Advance(TimeSpan.FromMilliseconds(1));
                        await cierreNotificacion.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                        Dispatcher.UIThread.RunJobs();
                    }
                    finally
                    {
                        modelo.PropertyChanged -= alCambiar;
                    }

                    Assert.False(modelo.HayNotificacionAbierta);
                    Assert.False(tarjeta.IsVisible);
                }
            }
            finally
            {
                ventana.Close();
            }
        });
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task AlIniciarSesion_ConPantallasAutorizadas_AterrizaEnInicioYNoEnPantallaInterna() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteInicioSesionAdmin();
            using var composicion = new Composicion(transporte);
            var modelo = composicion.ModeloPrincipal;
            var acceso = Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
            acceso.NombreUsuario = "admin.inicio";
            acceso.Contrasenia = "ClaveSintetica";

            await acceso.IniciarSesionCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            Assert.True(modelo.EstaAutenticado);
            Assert.Contains(modelo.Pantallas, p => p is PantallaDivisionTerritorialViewModel);
            Assert.Equal("Inicio", modelo.SeccionAbierta?.Titulo);
            Assert.False(modelo.MostrarPantallaActiva);

            var rolesVm = Assert.Single(modelo.Pantallas.OfType<PantallaCrearRolViewModel>());
            modelo.AbrirPantallaCommand.Execute(rolesVm);
            Dispatcher.UIThread.RunJobs();
            modelo.AbrirSeccionCommand.Execute("Inicio");
            modelo.AbrirPantallaCommand.Execute(rolesVm);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, transporte.ConsultasRoles);
        });

    private sealed class TransporteInicioSesionAdmin : HttpMessageHandler
    {
        public int ConsultasRoles { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.AbsolutePath;
            if (metodo.EndsWith("/ConsultarRoles", StringComparison.Ordinal))
            {
                ConsultasRoles++;
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(
                    ContratosGrpcPrueba.Crear("ControlAcceso.ConsultarRolesRespuesta", ("exito", true))));
            }

            Assert.EndsWith("/IniciarSesion", metodo, StringComparison.Ordinal);
            var id = Guid.CreateVersion7().ToString("D");
            var resp = ContratosGrpcPrueba.Crear(
                "ControlAcceso.IniciarSesionRespuesta",
                ("exito", true),
                ("sesion_usuario_id", id),
                ("usuario_id", id),
                ("nombre_usuario", "admin.inicio"),
                ("token_sesion", "token-inicio"));
            ContratosGrpcPrueba.AgregarTextos(resp, "roles", "ADMINISTRADOR_SISTEMA");
            ContratosGrpcPrueba.AgregarTextos(
                resp,
                "permisos",
                "d13.mantener_division_territorial_y_tipos_de_relacion",
                "d13.administrar_usuarios_y_roles");
            ContratosGrpcPrueba.AplicarCapacidades(resp);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(resp));
        }
    }
}
