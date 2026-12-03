using System.Net.Http;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "U-00")]
public sealed class AccesoInstitucionEscritorioPruebas
{
    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task PantallaAdministracion_ConservaControlesUnicosYEstilosInstitucionales()
    {
        using var manejador = new SocketsHttpHandler();
        using var canal = new CanalServicio(manejador);

        await SesionAvalonia.Ejecutar(() =>
        {
            var modelo = new PantallaAdministracionViewModel(canal);
            var vista = new PantallaAdministracion { DataContext = modelo };
            var ventana = new Window { Width = 1200, Height = 760, Content = vista };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var imagen = Assert.Single(vista.GetLogicalDescendants().OfType<Image>());
                Assert.NotNull(imagen.Source);

                var expansor = Assert.Single(vista.GetLogicalDescendants().OfType<Expander>());
                expansor.IsExpanded = true;
                Dispatcher.UIThread.RunJobs();
                var botonConexion = Assert.Single(expansor.GetLogicalDescendants().OfType<Button>());
                Assert.Same(modelo.Conexion.VerificarConexionCommand, botonConexion.Command);

                Assert.Single(vista.GetLogicalDescendants().OfType<TextBox>(), c => c.PlaceholderText == "Nombre de usuario");
                Assert.Single(vista.GetLogicalDescendants().OfType<TextBox>(), c => c.PlaceholderText == "Contraseña");

                var botonIngreso = Assert.Single(vista.GetLogicalDescendants().OfType<Button>(), c => Equals(c.Content, "Iniciar sesión"));
                Assert.Contains("accent", botonIngreso.Classes);
                Assert.Contains("enviar-acceso", botonIngreso.Classes);
                Assert.True(botonIngreso.IsDefault);
                Assert.Contains(vista.GetLogicalDescendants().OfType<Border>(), b => b.Classes.Contains("formulario-acceso"));
                Assert.Equal(4, vista.GetLogicalDescendants().OfType<Border>().Count(b => b.Classes.Contains("tarjeta-modulo-acceso")));

                var marca = Assert.Single(vista.GetLogicalDescendants().OfType<Viewbox>(), v => v.Name == "PresentacionMarca");
                Assert.Equal(new Thickness(0, 0, 40, 0), marca.Margin);

                var enlaceAcercaDe = Assert.Single(vista.GetLogicalDescendants().OfType<Button>(), b => b.Name == "EnlaceAcercaDe");
                Assert.Equal("Acerca de SICAFIN", enlaceAcercaDe.Content);
                Assert.Contains("enlace-acceso", enlaceAcercaDe.Classes);
                Assert.True(enlaceAcercaDe.IsVisible);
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
    public async Task PantallaInstitucion_RenderizaEncabezadoEstadoVacioYCamposNombrados()
    {
        using var manejador = new SocketsHttpHandler();
        using var canal = new CanalServicio(manejador);

        await SesionAvalonia.Ejecutar(() =>
        {
            using var modelo = new PantallaInstitucionViewModel(canal);
            var vista = new PantallaInstitucion { DataContext = modelo };
            var ventana = new Window { Width = 1200, Height = 820, Content = vista };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var encabezado = Assert.Single(vista.GetLogicalDescendants().OfType<EncabezadoPagina>());
                Assert.Equal("Institución y oficina", encabezado.Titulo);

                var botonEncabezado = vista.FindControl<Button>("BotonConsultarEncabezado");
                Assert.NotNull(botonEncabezado);
                Assert.False(botonEncabezado.IsVisible);

                var estadoVacio = Assert.Single(vista.GetLogicalDescendants().OfType<EstadoVacio>());
                Assert.True(estadoVacio.IsVisible);

                modelo.Consultado = true;
                Dispatcher.UIThread.RunJobs();
                Assert.False(estadoVacio.IsVisible);
                Assert.True(botonEncabezado.IsVisible);

                Assert.Equal(2, vista.GetLogicalDescendants().OfType<InsigniaEstado>().Count());
                Assert.NotNull(vista.FindControl<TextBox>("RucCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("TipoEntidadCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("EstadoJuridicoCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("EstadoRegularizacionCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("ReglaSocioGaranteCaja"));
                Assert.NotNull(vista.FindControl<TextBox>("DireccionOficina"));
                Assert.NotNull(vista.FindControl<ComboBox>("TipoVinculoCaja"));
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }
}
