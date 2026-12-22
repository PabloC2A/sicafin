using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Reportes;

[Trait("Categoria", "Escritorio")]
public sealed class EstructurasReporteUxPruebas
{
    [Fact]
    public Task FlujoGuiadoNoDependeDePrecargaManual() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaEstructurasReporteViewModel(canal);
        var periodoId = Guid.CreateVersion7().ToString("D");
        canal.Operativo.UltimoPeriodoContableId = periodoId;
        var vista = new PantallaEstructurasReporte { DataContext = modelo };

        var ventana = new Window { Content = vista, Width = 1080, Height = 900 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 2;
            ventana.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            var textos = vista.GetVisualDescendants().OfType<TextBlock>().Select(x => x.Text).ToArray();
            Assert.DoesNotContain(textos, x => x?.Contains("Precargar desde sesión", StringComparison.OrdinalIgnoreCase) == true);
            Assert.Contains(textos, x => x?.Contains("2. Preparar y generar", StringComparison.Ordinal) == true);
            Assert.Contains(textos, x => x?.Contains("3. Registrar el envío", StringComparison.Ordinal) == true);
            Assert.Equal(periodoId, modelo.PeriodoPrepararId);
            Assert.DoesNotContain(textos, x => x?.Contains(periodoId, StringComparison.OrdinalIgnoreCase) == true);
        }
        finally { ventana.Close(); }
        return Task.CompletedTask;
    });

    [Fact]
    public Task ResultadoConfirmadoPermaneceAlCambiarSeleccion()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaEstructurasReporteViewModel(canal);
        modelo.RegistrarResultadoSesion("Archivo generado", "C01", "Preparación confirmada");
        modelo.CodigoEstructuraPreparar = "C02";
        var resultado = Assert.Single(modelo.PaginadorResultadosSesion.Elementos);
        Assert.Equal("C01", resultado.Referencia);
        Assert.Equal("Archivo generado", resultado.Tipo);
        Assert.Equal("Preparación confirmada", resultado.Resultado);
        return Task.CompletedTask;
    }

    [Fact]
    public Task InsigniasDeCuadreYSesionConservanSemanticaHumana()
    {
        Assert.Equal("aprobada", new FilaResultadoCuadreTabla("r", "Regla", "1", "1", "0", "CUADRA").TipoEstadoSemantico);
        Assert.Equal("rechazada", new FilaResultadoCuadreTabla("r", "Regla", "1", "2", "-1", "DIFERENCIA").TipoEstadoSemantico);
        Assert.Equal("pendiente", new FilaResultadoCuadreTabla("r", "Regla", "1", "1", "0", "DESCONOCIDO").TipoEstadoSemantico);
        Assert.Equal("aprobada", new FilaResultadoEstructuraSesion("Archivo", "C01", "2026-01-01", "Preparación confirmada").TipoEstadoSemantico);
        Assert.Equal("rechazada", new FilaResultadoEstructuraSesion("Archivo", "C01", "2026-01-01", "Error al generar").TipoEstadoSemantico);
        Assert.Equal("pendiente", new FilaResultadoEstructuraSesion("Envío", "C01", "2026-01-01", "Registrado").TipoEstadoSemantico);
        return Task.CompletedTask;
    }

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task CatalogoPobladoEnTresAnchos(int ancho) => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteEstructuras();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-estructuras");
        using var modelo = new PantallaEstructurasReporteViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        await modelo.ListarEstructurasCommand.ExecuteAsync(null);
        var fila = Assert.Single(modelo.PaginadorEstructuras.Elementos);
        Assert.Equal("1", modelo.TotalEstructuras);
        Assert.Equal("10", modelo.TotalCamposCatalogo);
        Assert.Equal("ZIP · XML y MD5", fila.FormatoVisible);
        var vista = new PantallaEstructurasReporte { DataContext = modelo };
        var ventana = new Window { Content = vista, Width = ancho, Height = 900 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.IsEffectivelyVisible);
            Assert.Single(Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>()).Items);
            Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
            Assert.Equal(ancho == 620, tabla.AnchoContenido > tabla.Bounds.Width + 1);
        }
        finally { ventana.Close(); }
    });

    [Fact]
    public Task CambiarFiltroDesvinculaSeleccionYPreparacion() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteEstructuras();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-estructuras");
        using var modelo = new PantallaEstructurasReporteViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        await modelo.ListarEstructurasCommand.ExecuteAsync(null);
        modelo.EstructuraSeleccionada = Assert.Single(modelo.PaginadorEstructuras.Elementos);
        Assert.NotEmpty(modelo.RequiereEstructuraId);
        modelo.FiltroCodigo = "C02";
        Assert.Null(modelo.EstructuraSeleccionada);
        Assert.Empty(modelo.RequiereEstructuraId);
        Assert.Empty(modelo.CodigoEstructuraPreparar);
        Assert.True(modelo.PaginadorEstructuras.Vacio);
    });

    [Fact]
    public Task CambioDurantePreparacionNoPublicaArchivoObsoleto() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteEstructuras { DemorarPreparacion = true };
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-estructuras");
        using var modelo = new PantallaEstructurasReporteViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.PeriodoPrepararId = Guid.CreateVersion7().ToString("D");
        modelo.CodigoEstructuraPreparar = "C01";
        var tarea = modelo.PrepararEstructuraCommand.ExecuteAsync(null);
        await transporte.Inicio.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        modelo.CodigoEstructuraPreparar = "C02";
        transporte.Responder.TrySetResult();
        await tarea.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.False(modelo.TieneArchivoGenerado);
        Assert.Empty(modelo.ResumenPreparacion);
        Assert.Empty(modelo.ReporteEnvioId);
        Assert.Equal("C01", Assert.Single(modelo.ResultadosSesion).Referencia);
    });

    [Fact]
    public Task AlAbrirCargaLasEstructurasYLosSelectoresReales() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteEstructuras();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-catalogos-fase6");
        using var modelo = new PantallaEstructurasReporteViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.EstablecerAutorizacion(true, true, true);
        var cargado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        modelo.CatalogosDisponibles.CollectionChanged += (_, _) =>
        {
            if (modelo.CatalogosDisponibles.Count == 2)
            {
                cargado.TrySetResult();
            }
        };

        modelo.NotificarApertura();
        await cargado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal("C01", Assert.Single(modelo.EstructurasDisponibles).Codigo);
        var ente = Assert.Single(modelo.EntesDisponibles, opcion => opcion.Id == transporte.EnteId);
        var catalogo = Assert.Single(modelo.CatalogosDisponibles, opcion => opcion.Id == transporte.CatalogoId);
        Assert.Equal("REG · Ente de prueba", ente.Etiqueta);
        Assert.Equal("REG · Catálogo de prueba", catalogo.Etiqueta);
        modelo.EnteSeleccionado = ente;
        modelo.CatalogoCampoSeleccionado = catalogo;
        Assert.Equal(ente.Id, modelo.EnteId);
        Assert.Equal(catalogo.Id, modelo.CatalogoCampoId);
    });

    private sealed class TransporteEstructuras : HttpMessageHandler
    {
        public string EnteId { get; } = Guid.CreateVersion7().ToString("D");
        public string CatalogoId { get; } = Guid.CreateVersion7().ToString("D");
        public bool DemorarPreparacion { get; init; }
        public TaskCompletionSource Inicio { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Responder { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.Segments.Last();
            if (metodo == "ConsultarPlanCuentas")
            {
                return ContratosGrpcPrueba.Enmarcar(new ConsultarPlanCuentasRespuesta { Exito = true });
            }

            if (metodo == "ListarCatalogosExternos")
            {
                var respuesta = new ListarCatalogosExternosRespuesta { Exito = true };
                respuesta.Entes.Add(new EnteReguladorDatosContrato { EnteId = EnteId, Codigo = "REG", Nombre = "Ente de prueba" });
                respuesta.Catalogos.Add(new CatalogoExternoDatosContrato { CatalogoId = CatalogoId, EnteCodigo = "REG", Nombre = "Catálogo de prueba" });
                return ContratosGrpcPrueba.Enmarcar(respuesta);
            }

            if (metodo == "ListarEstructurasReporte")
            {
                var respuesta = ContratosGrpcPrueba.Crear("Reportes.ListarEstructurasReporteRespuesta", ("exito", true));
                ContratosGrpcPrueba.Agregar(respuesta, "estructuras", ContratosGrpcPrueba.Crear(
                    "Reportes.EstructuraReporteDatos", ("estructura_id", Guid.CreateVersion7().ToString("D")),
                    ("codigo", "C01"), ("version_manual", "2.0"), ("formato", "ZIP_XML_MD5"),
                    ("aplicabilidad", "Todas las entidades"), ("vigente_desde", "2026-01-01"),
                    ("cantidad_campos", 10), ("cantidad_reglas_cuadre", 2)));
                return ContratosGrpcPrueba.Enmarcar(respuesta);
            }
            Assert.Equal("PrepararEstructura", metodo);
            Inicio.TrySetResult();
            if (DemorarPreparacion)
            {
                await Responder.Task.WaitAsync(cancellationToken);
            }

            return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear("Reportes.PrepararEstructuraRespuesta",
                ("exito", true), ("resultado", ContratosGrpcPrueba.Crear("Reportes.EstructuraPreparadaDatos",
                    ("reporte_emitido_id", Guid.CreateVersion7().ToString("D")), ("codigo_estructura", "C01"),
                    ("version", 1), ("estado", "GENERADO"), ("validado", true),
                    ("contenido_base64", Convert.ToBase64String("archivo"u8.ToArray()))))));
        }
    }
}
