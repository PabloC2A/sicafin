using System.Net.Http;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "U-00")]
public sealed class SeguridadEscritorioPruebas
{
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
                Assert.Equal("Usuarios y asignaciones", encabezadoUsuarios.Titulo);
                Assert.Equal(2, vistaUsuarios.GetLogicalDescendants().OfType<GrillaCamposAdaptativa>().Count());

                var campoClave = Assert.IsType<CampoContrasenia>(vistaUsuarios.FindControl<CampoContrasenia>("CampoClaveInicial"));
                usuariosVm.ContraseniaInicial = "ClaveTemporal2026";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("ClaveTemporal2026", campoClave.Texto);

                Assert.Same(usuariosVm.CrearUsuarioCommand, Assert.IsType<Button>(vistaUsuarios.FindControl<Button>("BotonCrearUsuario")).Command);
                Assert.Same(usuariosVm.AsignarRolCommand, Assert.IsType<Button>(vistaUsuarios.FindControl<Button>("BotonAsignarRol")).Command);
                Assert.Same(usuariosVm.RetirarRolCommand, Assert.IsType<Button>(vistaUsuarios.FindControl<Button>("BotonRetirarRol")).Command);
                Assert.Equal(3, vistaUsuarios.GetLogicalDescendants().OfType<EtiquetaIcono>().Count());

                ventana.Content = vistaCrearRol;
                Dispatcher.UIThread.RunJobs();

                var encabezadoRol = Assert.Single(vistaCrearRol.GetLogicalDescendants().OfType<EncabezadoPagina>());
                Assert.Equal("Crear rol", encabezadoRol.Titulo);
                Assert.Single(vistaCrearRol.GetLogicalDescendants().OfType<GrillaCamposAdaptativa>());
                Assert.Same(crearRolVm.CrearCommand, Assert.IsType<Button>(vistaCrearRol.FindControl<Button>("BotonCrearRol")).Command);
                Assert.Single(vistaCrearRol.GetLogicalDescendants().OfType<EtiquetaIcono>());

                ventana.Content = vistaSuplencia;
                Dispatcher.UIThread.RunJobs();

                var encabezadoSuplencia = Assert.Single(vistaSuplencia.GetLogicalDescendants().OfType<EncabezadoPagina>());
                Assert.Equal("Suplencia de cumplimiento", encabezadoSuplencia.Titulo);
                Assert.Equal(2, vistaSuplencia.GetLogicalDescendants().OfType<InsigniaEstado>().Count());
                Assert.Same(suplenciaVm.RegistrarCommand, Assert.IsType<Button>(vistaSuplencia.FindControl<Button>("BotonRegistrarSuplencia")).Command);
                Assert.Same(suplenciaVm.CerrarCommand, Assert.IsType<Button>(vistaSuplencia.FindControl<Button>("BotonCerrarSuplencia")).Command);
                Assert.Equal(2, vistaSuplencia.GetLogicalDescendants().OfType<EtiquetaIcono>().Count());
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

        Assert.DoesNotContain(modelo.PantallasBarraLateral, p => p is PantallaUsuariosViewModel
            or PantallaCrearRolViewModel
            or PantallaSuplenciaViewModel
            or PantallaInstitucionViewModel
            or PantallaContabilidadViewModel
            or PantallaNormativaViewModel);
        Assert.Contains(modelo.PantallasBarraLateral, p => p is PantallaSociosViewModel);
        Assert.Contains(modelo.PantallasBarraLateral, p => p is PantallaConsentimientoViewModel);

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

                var flyout = Assert.IsType<MenuFlyout>(menuAdmin.Flyout);
                var grupoSeguridad = Assert.Single(flyout.Items.OfType<MenuItem>(), m => Equals(m.Header, "Seguridad"));
                var textosSeguridad = grupoSeguridad.Items.OfType<MenuItem>()
                    .Select(item => Assert.IsType<EtiquetaIcono>(item.Header).Texto)
                    .ToArray();

                Assert.Contains("Usuarios y asignaciones", textosSeguridad);
                Assert.Contains("Crear rol", textosSeguridad);
                Assert.Contains("Suplencia de cumplimiento", textosSeguridad);
                Assert.All(grupoSeguridad.Items.OfType<MenuItem>(), item => Assert.Same(modelo.AbrirPantallaCommand, item.Command));
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }
}
