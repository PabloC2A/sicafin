using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Escritorio")]
public sealed class PantallaLiquidacionHaberesEscritorioPruebas
{
    [Fact]
    public async Task EditarTextoDelBuscadorInvalidaLaSeleccionDeSocio()
    {
        using var transporte = new SociosEscritorioPruebas.TransporteSocios();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.LiquidarHaberesCalcular);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaLiquidacionHaberesViewModel(canal));
        var opcion = new OpcionBusquedaSocio(Guid.CreateVersion7().ToString("D"), Guid.CreateVersion7().ToString("D"),
            "S-001", "C", "0102030405", "Persona prueba", "ACTIVO");
        modelo.Buscador.Texto = "Persona prueba";
        await modelo.Buscador.SeleccionarAsync(opcion);
        Assert.Equal(opcion.SocioId, modelo.LiquidacionSocioId);

        modelo.Buscador.Texto = "0102030406";

        Assert.Empty(modelo.LiquidacionSocioId);
        Assert.Empty(modelo.ResumenSocioLiquidacion);
    }

    [Fact]
    public void CambiarPermisosNotificaLaVisibilidadDeLasAcciones()
    {
        using var transporte = new SociosEscritorioPruebas.TransporteSocios();
        using var canal = new ConstructorSesionEscritorio().ConServidor(transporte).ConstruirCanal();
        using var modelo = new PantallaLiquidacionHaberesViewModel(canal);
        modelo.AplicarSesion(new ConstructorSesionEscritorio().ConCapacidades(CatalogoPermisos.LiquidarHaberesCalcular)
            .ConstruirContextoSesion());
        var notificados = new HashSet<string?>();
        modelo.PropertyChanged += (_, cambio) => notificados.Add(cambio.PropertyName);

        modelo.AplicarSesion(new ConstructorSesionEscritorio().ConCapacidades(CatalogoPermisos.LiquidarHaberesPagar)
            .ConstruirContextoSesion());

        Assert.Contains(nameof(modelo.PuedeLiquidarHaberes), notificados);
        Assert.Contains(nameof(modelo.PuedePagarLiquidacion), notificados);
        Assert.False(modelo.PuedeLiquidarHaberes);
        Assert.True(modelo.PuedePagarLiquidacion);
    }

    [Fact]
    public Task PresentaSuOperacionEnVistaDedicada() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new SociosEscritorioPruebas.TransporteSocios();
            using var canal = new ConstructorSesionEscritorio().ConServidor(transporte).ConstruirCanal();
            using var modelo = new PantallaLiquidacionHaberesViewModel(canal);
            var vista = new PantallaLiquidacionHaberes { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1100, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(vista.GetLogicalDescendants().OfType<TabControl>());
                Assert.Single(vista.GetLogicalDescendants().OfType<BuscadorSocioPredictivo>());
                Assert.Contains(vista.GetLogicalDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.LiquidarHaberesCommand));
                Assert.Contains(vista.GetLogicalDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.PagarLiquidacionCommand));
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SeleccionConfirmadaNoSeReemplazaConBusquedaAnterior(bool desdeOtraPantalla)
    {
        var pedido = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var transporte = Retener("/ListarPadronSocios", pedido, liberar);
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.LiquidarHaberesCalcular);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaLiquidacionHaberesViewModel(canal));
        var opcion = OtroSocio();
        var anterior = modelo.Buscador.BuscarTextoAsync("0102030418");
        try
        {
            await pedido.Task.WaitAsync(TestContext.Current.CancellationToken);
            if (desdeOtraPantalla)
            {
                await ((IPantallaConIntencionSocios)modelo).AplicarIntencionSociosAsync(
                    new IntencionSocios(DestinoSocios.Liquidacion, opcion));
            }
            else
            {
                await modelo.Buscador.SeleccionarAsync(opcion);
            }

            Assert.Equal(opcion.SocioId, modelo.LiquidacionSocioId);
        }
        finally
        {
            liberar.TrySetResult();
            await anterior;
        }

        Assert.Equal(opcion.SocioId, modelo.LiquidacionSocioId);
        Assert.Contains(opcion.NombreCompleto, modelo.ResumenSocioLiquidacion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task NavegacionConOtraPersonaNoAbreDestinoOcupado(bool haciaBaja) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var pedido = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var transporte = Retener(haciaBaja ? "/DarDeBajaSocio" : "/LiquidarHaberes", pedido, liberar);
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConCapacidades(
                CatalogoPermisos.RegistrarPersona, CatalogoPermisos.DarDeBajaSocio, CatalogoPermisos.LiquidarHaberesCalcular);
            using var canal = sesion.ConstruirCanal();
            using var padron = sesion.PrepararPantalla(new PantallaSociosViewModel(canal));
            using var baja = sesion.PrepararPantalla(new PantallaBajaSocioViewModel(canal));
            using var liquidacion = sesion.PrepararPantalla(new PantallaLiquidacionHaberesViewModel(canal));
            using var principal = new MainWindowViewModel(new CatalogoPantallas([padron, baja, liquidacion]), canal);
            principal.EstaAutenticado = true;
            principal.AbrirPantallaCommand.Execute(padron);

            baja.BajaSocioId = liquidacion.LiquidacionSocioId = transporte.SocioId;
            baja.BajaCausa = baja.CausasBaja.Single(causa => causa.Codigo == "PERDIDA_DE_VINCULO");
            baja.BajaMotivoSalida = "Cierre de vínculo";
            var operacion = haciaBaja ? baja.DarDeBajaSocioCommand.ExecuteAsync(null)
                : liquidacion.LiquidarHaberesCommand.ExecuteAsync(null);
            var destino = haciaBaja ? DestinoSocios.Baja : DestinoSocios.Liquidacion;
            var navegar = ((IPantallaConIntencionSocios)padron).SolicitarNavegacionSocios!;
            var opcion = OtroSocio();
            try
            {
                await pedido.Task.WaitAsync(TestContext.Current.CancellationToken);
                await navegar(destino, opcion);
                Assert.Same(padron, principal.PantallaActiva);
                Assert.Equal(TipoNotificacion.Advertencia, principal.TipoNotificacionActual);
                Assert.NotEmpty(principal.MensajeNotificacion);
            }
            finally
            {
                liberar.TrySetResult();
                await operacion;
            }

            await navegar(destino, opcion);
            if (haciaBaja)
            {
                Assert.Same(padron, principal.PantallaActiva);
                Assert.Same(baja, principal.FormularioFlotanteActivo);
                Assert.True(baja.FormularioFlotanteEsLateral);
                Assert.True(baja.MostrarFormularioFlotante);
                principal.LimpiarNotificacion();
                baja.PublicarAviso(TipoNotificacion.Error, "Compruebe la causa.");
                Assert.Equal("Compruebe la causa.", baja.MensajeErrorActual);
                Assert.Equal("Compruebe la causa.", principal.MensajeNotificacion);
                baja.CerrarFormularioFlotanteCommand.Execute(null);
                Assert.Same(padron, principal.FormularioFlotanteActivo);
            }
            else
            {
                Assert.Same(liquidacion, principal.PantallaActiva);
            }
            Assert.Equal(opcion.SocioId, haciaBaja ? baja.BajaSocioId : liquidacion.LiquidacionSocioId);
        });

    private static SociosEscritorioPruebas.TransporteSocios Retener(
        string sufijo, TaskCompletionSource pedido, TaskCompletionSource liberar) =>
        new()
        {
            AntesDeResponder = async (ruta, ct) =>
            {
                if (ruta.EndsWith(sufijo, StringComparison.Ordinal))
                {
                    pedido.TrySetResult();
                    await liberar.Task.WaitAsync(ct);
                }
            },
        };

    private static OpcionBusquedaSocio OtroSocio() =>
        new(Guid.CreateVersion7().ToString("D"), Guid.CreateVersion7().ToString("D"), "S-002", "C",
            "0102030429", "Otra persona", "ACTIVO");
}
