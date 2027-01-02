using System.Collections.Concurrent;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Escritorio")]
public sealed class SelectoresCatalogoPruebas
{
    [Fact]
    public Task OrdenesUsanCodigoDeCuentaEnAmbosFormularios() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteCatalogos();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prueba");
        using var modelo = new PantallaOrdenesTesoreriaViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var cargado = EsperarCambio(modelo.CuentasDisponibles);
        modelo.NotificarApertura();
        await cargado.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var cuenta = Assert.Single(modelo.CuentasDisponibles);
        Assert.Equal("110101", cuenta.Codigo);
        modelo.CuentaPagoSeleccionada = cuenta;
        modelo.CuentaIngresoSeleccionada = cuenta;
        Assert.Equal("110101", modelo.CodigoCuentaPago);
        Assert.Equal("110101", modelo.CodigoCuentaIngreso);
        Assert.Contains("ConsultarPlanCuentas", transporte.Metodos);
    });

    [Fact]
    public Task BovedaUsaCodigoDeTipoYNoIdentificador() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteCatalogos();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prueba");
        using var modelo = new PantallaMovimientosBovedaViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var cargado = EsperarCambio(modelo.TiposDisponibles);
        modelo.NotificarApertura();
        await cargado.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        modelo.TipoSeleccionado = Assert.Single(modelo.TiposDisponibles);
        Assert.Equal("DOTACION", modelo.CodigoTipoTransaccion);
        Assert.Contains("ListarCajasYTiposTransaccion", transporte.Metodos);
    });

    [Fact]
    public Task CobrosCargaCanalesSinProducto() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteCatalogos();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prueba");
        using var modelo = new PantallaCobrosVentanillaViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var cargado = EsperarCambio(modelo.CanalesDisponibles);
        modelo.NotificarApertura();
        await cargado.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        modelo.CanalCodigo = Assert.Single(modelo.CanalesDisponibles);
        Assert.Equal("VENTANILLA", modelo.CanalCodigo);
        Assert.Equal(string.Empty, transporte.ProductoId);
    });

    [Fact]
    public Task OrdenesPresentanSelectorDeCuenta() => AsistentePresentacionAvalonia.EnVentanaAsync(
        canal =>
        {
            var modelo = new PantallaOrdenesTesoreriaViewModel(canal);
            return (modelo, new PantallaOrdenesTesoreria { DataContext = modelo });
        },
        vista => Assert.Contains(vista.GetVisualDescendants().OfType<SelectorBuscable>(),
            selector => AutomationProperties.GetName(selector) == "Cuenta contable de pago"));

    [Fact]
    public Task BovedaPresentaSelectorDeTipo() => AsistentePresentacionAvalonia.EnVentanaAsync(
        canal =>
        {
            var modelo = new PantallaMovimientosBovedaViewModel(canal);
            return (modelo, new PantallaMovimientosBoveda { DataContext = modelo });
        },
        vista => Assert.Contains(vista.GetVisualDescendants().OfType<SelectorBuscable>(),
            selector => AutomationProperties.GetLabeledBy(selector) is TextBlock
            { Text: "Código de tipo de transacción (opcional)" }));

    [Fact]
    public Task CobrosPresentaSelectorDeCanal() => AsistentePresentacionAvalonia.EnVentanaAsync(
        canal =>
        {
            var modelo = new PantallaCobrosVentanillaViewModel(canal);
            return (modelo, new PantallaCobrosVentanilla { DataContext = modelo });
        },
        vista => Assert.Contains(vista.GetVisualDescendants().OfType<SelectorBuscable>(),
            selector => AutomationProperties.GetName(selector) == "Código de canal"));

    [Fact]
    public Task CobrosConCanalNuloNoLanzaYPublicaValidacion() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteCatalogos();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prueba");
        using var modelo = new PantallaCobrosVentanillaViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.CanalCodigo = null;
        modelo.BusquedaCredito = "CR-001";
        modelo.MontoCuotaTexto = "10.00";

        await modelo.CobrarCuotaCommand.ExecuteAsync(null);

        Assert.NotNull(modelo.Mensaje);
        Assert.Contains("canal", modelo.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CobrarCuotaCredito", transporte.Metodos);
    });

    [Fact]
    public Task CambiarUsuarioLimpiaSelectoresDeBovedaYOrdenes() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteCatalogos();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prueba");
        using var boveda = new PantallaMovimientosBovedaViewModel(canal);
        boveda.CambiarUsuario(Guid.CreateVersion7());
        var cargadoBoveda = EsperarCambio(boveda.TiposDisponibles);
        boveda.NotificarApertura();
        await cargadoBoveda.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        boveda.TipoSeleccionado = Assert.Single(boveda.TiposDisponibles);
        boveda.CambiarUsuario(null);
        Assert.Null(boveda.TipoSeleccionado);

        using var ordenes = new PantallaOrdenesTesoreriaViewModel(canal);
        ordenes.CambiarUsuario(Guid.CreateVersion7());
        var cargadoOrdenes = EsperarCambio(ordenes.CuentasDisponibles);
        ordenes.NotificarApertura();
        await cargadoOrdenes.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var cuenta = Assert.Single(ordenes.CuentasDisponibles);
        ordenes.CuentaPagoSeleccionada = cuenta;
        ordenes.CuentaIngresoSeleccionada = cuenta;
        ordenes.CambiarUsuario(null);
        Assert.Null(ordenes.CuentaPagoSeleccionada);
        Assert.Null(ordenes.CuentaIngresoSeleccionada);
    });

    private static Task EsperarCambio<T>(System.Collections.ObjectModel.ObservableCollection<T> opciones)
    {
        var cargado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        opciones.CollectionChanged += (_, _) =>
        {
            if (opciones.Count > 0)
            {
                cargado.TrySetResult();
            }
        };
        return cargado.Task;
    }

    private sealed class TransporteCatalogos : HttpMessageHandler
    {
        public ConcurrentQueue<string> Metodos { get; } = [];
        public string? ProductoId { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var metodo = request.RequestUri?.Segments.Last() ?? string.Empty;
            Metodos.Enqueue(metodo);
            switch (metodo)
            {
                case "ConsultarPlanCuentas":
                    var plan = new ConsultarPlanCuentasRespuesta { Exito = true };
                    plan.Cuentas.Add(new PlanCuentaResumen { Codigo = "110101", Nombre = "Caja" });
                    return ContratosGrpcPrueba.Enmarcar(plan);
                case "ListarCajasYTiposTransaccion":
                    var cajas = new ListarCajasYTiposTransaccionRespuesta { Exito = true };
                    cajas.TiposTransaccion.Add(new TipoTransaccionDatosContrato { TipoId = Guid.CreateVersion7().ToString(), Codigo = "DOTACION" });
                    return ContratosGrpcPrueba.Enmarcar(cajas);
                case "ConsultarCanalesPago":
                    var payload = await request.Content!.ReadAsByteArrayAsync(ct);
                    var solicitud = Assert.IsType<ConsultarCanalesPagoSolicitud>(
                        ContratosGrpcPrueba.LeerSolicitud("Regulacion.ConsultarCanalesPagoSolicitud", payload));
                    ProductoId = solicitud.ProductoId;
                    var canales = new ConsultarCanalesPagoRespuesta { Exito = true };
                    canales.Canales.Add(new CanalPagoPublicacionDatos { Codigo = "VENTANILLA" });
                    return ContratosGrpcPrueba.Enmarcar(canales);
                case "ConsultarUsuarios":
                    return ContratosGrpcPrueba.Enmarcar(new ConsultarUsuariosRespuesta { Exito = true });
                default:
                    throw new InvalidOperationException($"Consulta inesperada: {metodo}");
            }
        }
    }
}
