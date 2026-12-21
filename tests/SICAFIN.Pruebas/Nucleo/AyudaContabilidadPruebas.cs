using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class AyudaContabilidadPruebas
{
    private const string PlanCuentas = SICAFIN.Contratos.Comun.CatalogoPermisos.MantenerPlanDeCuentasYMatrizContable;
    private const string AsientoManual = SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarAsientoManual;
    private const string ReportesBasicos = SICAFIN.Contratos.Comun.CatalogoPermisos.ConsultarReportesContablesBasicos;
    private const string CierrePeriodo = SICAFIN.Contratos.Comun.CatalogoPermisos.CerrarPeriodoContable;

    [Fact]
    public void CatalogoPostLogin_TieneGuiasCompletasYExcluyeElAcceso()
    {
        var acceso = typeof(PantallaAdministracionViewModel);
        var operativas = RegistroDescriptoresPantallas.TiposRegistrados.Where(tipo => tipo != acceso).ToArray();

        Assert.Equal(82, operativas.Length);
        Assert.All(operativas, tipo =>
        {
            var guia = GuiasEscritorio.ParaTipo(tipo);
            Assert.True(guia is not null, $"Falta la guía contextual de {tipo.Name}.");
            Assert.False(string.IsNullOrWhiteSpace(guia.Titulo));
            Assert.False(string.IsNullOrWhiteSpace(guia.Temas));
            Assert.InRange(guia.Pasos.Count, 3, 4);
            Assert.All(guia.Pasos, paso =>
            {
                Assert.False(string.IsNullOrWhiteSpace(paso.Titulo));
                Assert.False(string.IsNullOrWhiteSpace(paso.Explicacion));
                Assert.DoesNotMatch(@"(?i)\b(UUID|UTC|tu caja)\b", $"{paso.Titulo} {paso.Explicacion}");
            });
        });
        Assert.Null(GuiasEscritorio.ParaTipo(acceso));
    }

    [Fact]
    public Task GuiasContables_BuscanPorTemaYConservanElAvancePorPantalla() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda(
                [PlanCuentas, AsientoManual, ReportesBasicos, CierrePeriodo],
                canal => [new PantallaContabilidadViewModel(canal), new PantallaAsientosContablesViewModel(canal),
                    new PantallaReportesContablesViewModel(canal), new PantallaCierresContablesViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            Assert.Equal("Inicio", modelo.SeccionAbierta?.Titulo);

            modelo.AbrirAsistenteCommand.Execute(null);
            Assert.Equal(4, modelo.ResultadosAyuda.Count);
            Assert.All(modelo.ResultadosAyuda, resultado => Assert.True(resultado.EsGuia));

            modelo.AbrirBusquedaAyudaCommand.Execute(true);
            modelo.ConsultaAyuda = "BALÁNCE";
            var guiaReporte = Assert.Single(modelo.ResultadosAyuda, resultado => resultado.EsGuia);
            Assert.IsType<PantallaReportesContablesViewModel>(guiaReporte.Pantalla);
            modelo.ElegirResultadoAyudaCommand.Execute(guiaReporte);
            Assert.Contains("reportes", modelo.TituloAyuda, StringComparison.OrdinalIgnoreCase);
            modelo.AvanzarAyudaCommand.Execute(null);
            Assert.Equal("Paso 2 de 4", modelo.ProgresoAyuda);

            modelo.CerrarAyudaCommand.Execute(null);
            modelo.AbrirAsistenteCommand.Execute(null);
            var guiaCierre = Assert.Single(modelo.ResultadosAyuda, r => r.Pantalla is PantallaCierresContablesViewModel);
            modelo.ElegirResultadoAyudaCommand.Execute(guiaCierre);
            Assert.Equal("Paso 1 de 4", modelo.ProgresoAyuda);
            modelo.CerrarAyudaCommand.Execute(null);
            modelo.ElegirResultadoAyudaCommand.Execute(guiaReporte);
            Assert.Equal("Paso 2 de 4", modelo.ProgresoAyuda);
            modelo.CerrarAyudaCommand.Execute(null);

            modelo.AbrirBusquedaAyudaCommand.Execute(true);
            modelo.ConsultaAyuda = "cuentas contables";
            var cuentas = Assert.Single(modelo.ResultadosAyuda, r => !r.EsGuia && r.Pantalla is PantallaContabilidadViewModel);
            modelo.ElegirResultadoAyudaCommand.Execute(cuentas);
            Assert.False(modelo.MostrarAyudaEscritorio);
            Assert.Same(cuentas.Pantalla, modelo.PantallaActiva);

            var ventana = new MainWindow { DataContext = modelo };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var contextual = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), boton =>
                    boton.IsEffectivelyVisible && Equals(boton.Content, "Guía de esta pantalla"));
                contextual.Command!.Execute(null);
                Assert.Contains("plan de cuentas", modelo.TituloAyuda, StringComparison.OrdinalIgnoreCase);
                modelo.IrAPantallaDesdeAyudaCommand.Execute(null);
                Assert.False(modelo.MostrarAyudaEscritorio);
                Assert.Same(cuentas.Pantalla, modelo.PantallaActiva);
                modelo.AbrirSeccionCommand.Execute("Inicio");
                Dispatcher.UIThread.RunJobs();
                Assert.Null(modelo.ComandoGuiaPagina);
                Assert.DoesNotContain(ventana.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && Equals(boton.Content, "Guía de esta pantalla"));
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task Asistente_ListaTodasLasGuiasAutorizadasAunqueLaBusquedaEsteLimitada() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda();
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;

            modelo.AbrirAsistenteCommand.Execute(null);
            Assert.True(modelo.Pantallas.Count > 20);
            Assert.All(modelo.ResultadosAyuda, r => Assert.True(r.EsGuia));
            Assert.Equal(modelo.Pantallas, modelo.ResultadosAyuda.Select(r => r.Pantalla));

            modelo.AbrirBusquedaAyudaCommand.Execute(true);
            Assert.Equal(20, modelo.ResultadosAyuda.Count);
            Assert.All(modelo.ResultadosAyuda, r => Assert.Contains(r.Pantalla, modelo.Pantallas));
        });

    [Theory]
    [InlineData("ARQUÉO", typeof(PantallaTurnosCajaViewModel), SICAFIN.Contratos.Comun.CatalogoPermisos.AbrirTurno)]
    [InlineData("IDÉNTIFICACIÓN", typeof(PantallaFichaSocioViewModel), SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarPersona)]
    [InlineData("CÓBRO", typeof(PantallaCobrosVentanillaViewModel), SICAFIN.Contratos.Comun.CatalogoPermisos.CobrarCuotaDeCredito)]
    public Task GuiasOperativas_SoloAparecenParaPantallasAutorizadas(string consulta, Type destino, string capacidad) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda([capacidad], canal =>
                [new PantallaTurnosCajaViewModel(canal), new PantallaFichaSocioViewModel(canal), new PantallaCobrosVentanillaViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            var pantalla = Assert.Single(modelo.Pantallas);
            Assert.IsType(destino, pantalla);

            modelo.AbrirBusquedaAyudaCommand.Execute(true);
            Assert.Collection(modelo.ResultadosAyuda,
                guia => Assert.True(guia.EsGuia),
                acceso => Assert.False(acceso.EsGuia));
            Assert.All(modelo.ResultadosAyuda, r => Assert.Same(pantalla, r.Pantalla));
            modelo.ConsultaAyuda = consulta;

            var guia = Assert.Single(modelo.ResultadosAyuda, r => r.EsGuia);
            modelo.ElegirResultadoAyudaCommand.Execute(guia);
            Assert.Equal("Paso 1 de 4", modelo.ProgresoAyuda);
            modelo.AvanzarAyudaCommand.Execute(null);
            Assert.Equal("Paso 2 de 4", modelo.ProgresoAyuda);
            Assert.Equal("Inicio", modelo.SeccionAbierta?.Titulo);
        });

    [Fact]
    public Task CapacidadRevocada_CierraLaGuiaYRechazaResultadosAnteriores() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda([PlanCuentas, AsientoManual], canal =>
                [new PantallaContabilidadViewModel(canal), new PantallaAsientosContablesViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            modelo.AbrirBusquedaAyudaCommand.Execute(true);
            var guia = Assert.Single(modelo.ResultadosAyuda, r => r.EsGuia && r.Pantalla is PantallaContabilidadViewModel);
            var destino = Assert.Single(modelo.ResultadosAyuda, r => !r.EsGuia && ReferenceEquals(r.Pantalla, guia.Pantalla));
            modelo.ElegirResultadoAyudaCommand.Execute(guia);
            Assert.True(modelo.MostrarGuiaAyuda);

            sesion.Capacidades = [AsientoManual];
            await sesion.IniciarSesionAsync();
            Assert.DoesNotContain(guia.Pantalla, modelo.Pantallas);
            Assert.False(modelo.MostrarAyudaEscritorio);
            Assert.False(modelo.MostrarGuiaAyuda);
            Assert.Null(modelo.PantallaGuiaAyuda);

            modelo.AbrirBusquedaAyudaCommand.Execute(true);
            Assert.All(modelo.ResultadosAyuda, r => Assert.IsType<PantallaAsientosContablesViewModel>(r.Pantalla));
            modelo.ElegirResultadoAyudaCommand.Execute(guia);
            modelo.ElegirResultadoAyudaCommand.Execute(destino);
            Assert.True(modelo.MostrarAyudaEscritorio);
            Assert.False(modelo.MostrarGuiaAyuda);
            Assert.Equal("Inicio", modelo.SeccionAbierta?.Titulo);
            Assert.NotSame(guia.Pantalla, modelo.PantallaActiva);
        });

    private sealed class SesionAyuda : IDisposable
    {
        private readonly TransporteSesion _transporte;
        private readonly CanalServicio _canal;
        private readonly PantallaAdministracionViewModel _acceso;
        private readonly IPantalla[] _pantallas;

        public SesionAyuda(IReadOnlyList<string>? capacidades = null, Func<CanalServicio, IPantalla[]>? crearPantallas = null)
        {
            _transporte = new TransporteSesion();
            _canal = new ConstructorSesionEscritorio().ConServidor(_transporte).ConstruirCanal();
            var catalogo = crearPantallas is null
                ? new CatalogoPantallas(_canal)
                : new CatalogoPantallas([new PantallaAdministracionViewModel(_canal), .. crearPantallas(_canal)]);
            _acceso = catalogo.Pantallas.OfType<PantallaAdministracionViewModel>().Single();
            _pantallas = [.. catalogo.Pantallas.Where(pantalla => !ReferenceEquals(pantalla, _acceso))];
            _transporte.Capacidades = capacidades ?? [.. _pantallas.SelectMany(pantalla => pantalla.Permisos).Distinct(StringComparer.Ordinal)];
            Modelo = new MainWindowViewModel(catalogo, _canal);
        }

        public MainWindowViewModel Modelo { get; }

        public IReadOnlyList<string> Capacidades
        {
            set => _transporte.Capacidades = value;
        }

        public async Task IniciarSesionAsync()
        {
            _acceso.NombreUsuario = "operador.ayuda";
            _acceso.Contrasenia = "ClaveSintetica";
            await _acceso.IniciarSesionCommand.ExecuteAsync(null);
            Assert.True(Modelo.EstaAutenticado);
        }

        public void Dispose()
        {
            Modelo.Dispose();
            foreach (var pantalla in _pantallas.OfType<IDisposable>())
            {
                pantalla.Dispose();
            }

            _canal.Dispose();
        }
    }

    private sealed class TransporteSesion : HttpMessageHandler
    {
        private readonly string _usuarioId = Guid.CreateVersion7().ToString("D");

        public IReadOnlyList<string> Capacidades { get; set; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
        {
            Assert.EndsWith("/IniciarSesion", solicitud.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var respuesta = ContratosGrpcPrueba.Crear(
                "ControlAcceso.IniciarSesionRespuesta",
                ("exito", true),
                ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                ("usuario_id", _usuarioId),
                ("nombre_usuario", "operador.ayuda"),
                ("token_sesion", "sesion-sintetica-ayuda"));
            ContratosGrpcPrueba.AgregarTextos(respuesta, "capacidades", [.. Capacidades]);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
        }
    }
}
