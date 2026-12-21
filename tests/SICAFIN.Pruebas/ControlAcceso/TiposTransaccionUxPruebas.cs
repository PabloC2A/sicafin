using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Controles.Tarjetas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
public sealed class TiposTransaccionUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task CatalogoPobladoDistribuyeTablaEIndicadores(int ancho) => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var canal = new CanalServicio(new TransporteCatalogo());
        canal.EstablecerSesion("sesion-prueba");
        using var modelo = new PantallaTiposTransaccionViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        await modelo.ConsultarCommand.ExecuteAsync(null);
        Assert.Equal(2, modelo.TotalTipos);
        Assert.Equal(1, modelo.TotalPermitidos);
        Assert.Equal(1, modelo.TotalDobleFirma);
        var ventana = new Window { Content = new PantallaTiposTransaccion { DataContext = modelo }, Width = ancho, Height = 900 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(ventana.GetVisualDescendants().OfType<TablaEstandar>());
            var filas = Assert.IsType<ItemsControl>(tabla.Filas);
            Assert.Equal(2, filas.ItemCount);
            Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
            Assert.Equal(ancho == 620, tabla.AnchoContenido > tabla.Bounds.Width + 1);
            Assert.Contains(ventana.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Ahorros");
            var accion = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), b => b.Name == "ConfigurarTipoTransaccion" && b.IsEffectivelyVisible);
            Assert.NotNull(accion.CommandParameter);
            Assert.Contains("boton-accion-fila", accion.Classes);
            Assert.Equal(HorizontalAlignment.Center, accion.HorizontalAlignment);
            Assert.Contains(ventana.GetVisualDescendants().OfType<TextBlock>(),
                texto => texto.Text is { } nota && nota.Contains("Art. 316", StringComparison.Ordinal));
            Assert.DoesNotContain(ventana.GetVisualDescendants().OfType<Button>(),
                boton => boton.Content is string texto && texto.Contains("Registrar", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(3, ventana.GetVisualDescendants().OfType<TarjetaKpi>().Count());
            Assert.Equal(8, modelo.PaginadorTipos.TamanoPagina);

            Grid encabezado = Assert.IsType<Grid>(tabla.Encabezado);
            Grid fila = Assert.IsType<Grid>(accion.Parent);
            Assert.Equal(encabezado.ColumnDefinitions.Select(columna => columna.Width),
                fila.ColumnDefinitions.Select(columna => columna.Width));
            TextBlock tituloAcciones = Assert.Single(encabezado.Children.OfType<TextBlock>(),
                texto => texto.Text == "ACCIONES");
            Assert.Equal(Avalonia.Media.TextAlignment.Center, tituloAcciones.TextAlignment);
            Assert.True(encabezado.ColumnSpacing >= 16);
        }
        finally
        {
            ventana.Close();
        }
    });

    [Fact]
    public Task CambioDeSesionDescartaTipoYNoEnviaLaEdicionAnterior() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteCatalogo();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prueba");
        using var modelo = new PantallaTiposTransaccionViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        await modelo.ConsultarCommand.ExecuteAsync(null);
        var fila = Assert.Single(modelo.PaginadorTipos.Elementos, f => f.PuedeConfigurar);
        modelo.EditarCommand.Execute(fila);
        Assert.True(modelo.MostrarEdicion);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        Assert.False(modelo.MostrarEdicion);
        modelo.EditarCommand.Execute(fila);
        await modelo.GuardarEdicionCommand.ExecuteAsync(null);
        Assert.False(modelo.MostrarEdicion);
        Assert.Equal(0, transporte.Escrituras);
    });

    private sealed class TransporteCatalogo : HttpMessageHandler
    {
        public int Escrituras { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith("/ListarCajasYTiposTransaccion", StringComparison.Ordinal))
            {
                Escrituras++;
                throw new InvalidOperationException("No se esperaba una escritura.");
            }

            var respuesta = ContratosGrpcPrueba.Crear("ControlAcceso.ListarCajasYTiposTransaccionRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(respuesta, "tipos_transaccion",
                Tipo("DEPOSITO", true, true), Tipo("MULTA", false, false));
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
        }

        private static Google.Protobuf.IMessage Tipo(string codigo, bool permitido, bool firma) =>
            ContratosGrpcPrueba.Crear("ControlAcceso.TipoTransaccionDatosContrato",
                ("tipo_id", Guid.CreateVersion7().ToString("D")), ("codigo", codigo),
                ("modulo", 1), ("naturaleza", 1), ("permitida_norma", permitido),
                ("afecta_efectivo", true), ("requiere_doble_firma", firma),
                ("monto_doble_firma", ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", 12005L))));
    }
}
