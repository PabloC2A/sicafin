using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Controles.Graficos;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tarjetas;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Collection("TemaGlobalAvalonia")]
[Trait("Categoria", "Escritorio")]
public sealed class PantallaInicioPruebas
{
    [Fact]
    public Task ContextoSesion_ConservaRolesParaPresentacion() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var contexto = CrearContexto(["REPRESENTANTE_LEGAL", "AUDITOR"]);

            Assert.Equal(["REPRESENTANTE_LEGAL", "AUDITOR"], contexto.Roles);
            Assert.True(contexto.TieneCapacidad("socios.consultar"));
            return true;
        });

    [Fact]
    public Task Inicio_RenderizaBannerFiltrosYEstadoVacio() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler(), reloj: new FakeTimeProvider(
                new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero)));
            using var modelo = new PantallaInicioViewModel(canal, static (_, _) =>
                Task.FromResult(new ResumenTableroRespuesta { Exito = true }));
            var vista = new PantallaInicio { DataContext = modelo };
            var ventana = new Window { Width = 1280, Height = 800, Content = vista };
            try
            {
                ventana.Show();
                ventana.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                Assert.True(vista.IsVisible);
                Assert.NotNull(vista.FindControl<ComboBox>("SelectorPeriodoInicio"));
                Assert.Equal("Últimos 30 días", modelo.PeriodoSeleccionado);
                Assert.True(vista.Bounds.Width > 0);
                Assert.Contains("Buenos días", modelo.Saludo, StringComparison.Ordinal);
            }
            finally
            {
                ventana.Close();
            }
            return true;
        });

    [Fact]
    public Task Inicio_ReintentaUnicamenteElBloqueConError() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var canal = new CanalServicio(new HttpClientHandler(), reloj: new FakeTimeProvider());
            var solicitudes = new List<ResumenTableroSolicitud>();
            var modelo = new PantallaInicioViewModel(canal, (solicitud, _) =>
            {
                solicitudes.Add(solicitud.Clone());
                var respuesta = new ResumenTableroRespuesta { Exito = true, FechaDesde = "2026-11-23", FechaHasta = "2026-12-22", Agrupacion = "Semanal" };
                if (solicitud.BloquesSolicitados.Count == 0)
                {
                    respuesta.Bloques.Add(new BloqueTableroDatos
                    {
                        Clave = "SOCIOS",
                        Titulo = "Socios",
                        Kpis = { new KpiTableroDatos { Clave = "activos", Etiqueta = "Socios activos", TextoValor = "12", Unidad = "CONTEO" } },
                    });
                    respuesta.ErroresBloques.Add(new ErrorBloqueTablero { Clave = "FLUJO_FINANCIERO", Mensaje = "No se pudo cargar el flujo." });
                }
                else
                {
                    respuesta.Bloques.Add(new BloqueTableroDatos { Clave = "FLUJO_FINANCIERO", Titulo = "Movimiento financiero" });
                }
                return Task.FromResult(respuesta);
            });
            using (modelo)
            {
                modelo.AplicarSesion(CrearContexto(["REPRESENTANTE_LEGAL"]));
                await Assert.IsAssignableFrom<Task>(modelo.ActualizarCommand.ExecutionTask).WaitAsync(TestContext.Current.CancellationToken);
                Assert.Single(modelo.Bloques);
                Assert.Single(modelo.ErroresBloques);

                await modelo.ReintentarBloqueCommand.ExecuteAsync(modelo.ErroresBloques[0]);

                Assert.Equal(2, solicitudes.Count);
                Assert.Equal(["FLUJO_FINANCIERO"], solicitudes[1].BloquesSolicitados);
                Assert.Equal(2, modelo.Bloques.Count);
                Assert.Empty(modelo.ErroresBloques);
            }
        });

    [Fact]
    public Task Inicio_RenderizaIndicadoresGraficoYMoraEnAnchoMinimo() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var canal = new CanalServicio(new HttpClientHandler(), reloj: new FakeTimeProvider());
            using var modelo = new PantallaInicioViewModel(canal, static (_, _) =>
                Task.FromResult(new ResumenTableroRespuesta
                {
                    Exito = true,
                    RolPrincipal = "OFICIAL_CREDITO",
                    FechaDesde = "2026-11-23",
                    FechaHasta = "2026-12-22",
                    Agrupacion = "Semanal",
                    Bloques =
                    {
                        new BloqueTableroDatos
                        {
                            Clave = "MORA_Y_VENCIMIENTOS",
                            Titulo = "Seguimiento y vencimientos",
                            Kpis = { new KpiTableroDatos { Clave = "creditos_mora", Etiqueta = "Créditos en mora", TextoValor = "3", Unidad = "CONTEO" } },
                            Series =
                            {
                                new SerieTableroDatos
                                {
                                    Clave = "mora",
                                    Titulo = "Créditos en mora",
                                    Tipo = "BARRAS",
                                    Unidad = "USD",
                                    Puntos = { new PuntoTableroDatos { Etiqueta = "1–30 días", Valor = 125000 } },
                                },
                            },
                            TramosMora =
                            {
                                new FilaMoraTramo { Rango = "1–30", Creditos = 3, MontoCentavos = 123456, PorcentajeBps = 4000, Severidad = "ALTA" },
                            },
                        },
                    },
                }));

            modelo.AplicarSesion(CrearContexto(["OFICIAL_CREDITO"]));
            await Assert.IsAssignableFrom<Task>(modelo.ActualizarCommand.ExecutionTask).WaitAsync(TestContext.Current.CancellationToken);
            var vista = new PantallaInicio { DataContext = modelo };
            var ventana = new Window { Width = 800, Height = 800, Content = vista };
            try
            {
                ventana.Show();
                ventana.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(800, vista.Bounds.Width);
                Assert.Contains(vista.GetVisualDescendants().OfType<TarjetaKpi>(), kpi => kpi.Etiqueta == "Créditos en mora");
                Assert.Contains(vista.GetVisualDescendants().OfType<GraficoBarras>(), grafico => grafico.IsEffectivelyVisible);
                Assert.Contains(vista.GetVisualDescendants().OfType<ProgressBar>(), barra => barra.IsEffectivelyVisible && barra.Value == 4000);
                Assert.Contains(vista.GetVisualDescendants().OfType<InsigniaEstado>(), insignia =>
                    insignia.IsEffectivelyVisible && insignia.Texto == "Alta");
                Assert.Contains("$", modelo.BloquesPresentacion[0].TramosMora[0].Monto, StringComparison.Ordinal);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task IrAVentanilla_SoloSeOfreceACajeroConBloqueDeCaja() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var canal = new CanalServicio(new HttpClientHandler(), reloj: new FakeTimeProvider());
            static Task<ResumenTableroRespuesta> RespuestaCaja(bool mostrarVentanilla)
            {
                return Task.FromResult(new ResumenTableroRespuesta
                {
                    Exito = true,
                    Bloques = { new BloqueTableroDatos { Clave = "TURNO_Y_PROYECCION", Titulo = "Mi caja", MostrarIrAVentanilla = mostrarVentanilla } },
                });
            }

            using var cajero = new PantallaInicioViewModel(canal, static (_, _) => RespuestaCaja(true));
            var navego = false;
            cajero.PuedeNavegarVentanilla = static () => true;
            cajero.AccionIrAVentanilla = () => navego = true;
            cajero.AplicarSesion(CrearContexto(["CAJERO"]));
            await Assert.IsAssignableFrom<Task>(cajero.ActualizarCommand.ExecutionTask).WaitAsync(TestContext.Current.CancellationToken);

            Assert.True(cajero.PuedeIrAVentanilla);
            Assert.True(cajero.BloquesPresentacion.Single().MostrarIrAVentanilla);
            cajero.IrAVentanillaCommand.Execute(null);
            Assert.True(navego);

            using var otroRol = new PantallaInicioViewModel(canal, static (_, _) => RespuestaCaja(false));
            otroRol.PuedeNavegarVentanilla = static () => true;
            otroRol.AccionIrAVentanilla = () => navego = true;
            otroRol.AplicarSesion(CrearContexto(["OFICIAL_CREDITO"]));
            await Assert.IsAssignableFrom<Task>(otroRol.ActualizarCommand.ExecutionTask).WaitAsync(TestContext.Current.CancellationToken);

            Assert.False(otroRol.PuedeIrAVentanilla);
            Assert.False(otroRol.BloquesPresentacion.Single().MostrarIrAVentanilla);
        });

    [Fact]
    public Task Inicio_CancelaCargaAlCambiarUsuario() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var canal = new CanalServicio(new HttpClientHandler(), reloj: new FakeTimeProvider());
            var llamadaIniciada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var consultas = 0;
            var modelo = new PantallaInicioViewModel(canal, async (_, cancellationToken) =>
            {
                if (++consultas == 1)
                {
                    llamadaIniciada.TrySetResult();
                    await new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously).Task.WaitAsync(cancellationToken);
                }
                return new ResumenTableroRespuesta { Exito = true };
            });
            using (modelo)
            {
                modelo.AplicarSesion(CrearContexto(["CAJERO"]));
                await llamadaIniciada.Task.WaitAsync(TestContext.Current.CancellationToken);
                modelo.CambiarUsuario(null);
                await Assert.IsAssignableFrom<Task>(modelo.ActualizarCommand.ExecutionTask).WaitAsync(TestContext.Current.CancellationToken);

                Assert.False(modelo.CargaIniciada);
                Assert.Empty(modelo.Bloques);
                modelo.AplicarSesion(CrearContexto(["OFICIAL_CREDITO"]));
                await Assert.IsAssignableFrom<Task>(modelo.ActualizarCommand.ExecutionTask).WaitAsync(TestContext.Current.CancellationToken);
                Assert.Equal(2, consultas);
                Assert.False(modelo.EstaCargando);
            }
        });

    [Fact]
    public Task Inicio_ErrorDeSesionEnRespuestaLimpiaBloquesYNotifica() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var canal = new CanalServicio(new HttpClientHandler(), reloj: new FakeTimeProvider());
            var llamada = 0;
            string? codigoNotificado = null;
            using var modelo = new PantallaInicioViewModel(canal, (_, _) =>
            {
                if (++llamada == 1)
                {
                    return Task.FromResult(new ResumenTableroRespuesta
                    {
                        Exito = true,
                        Bloques = { new BloqueTableroDatos { Clave = "SOCIOS", Titulo = "Socios" } },
                    });
                }
                return Task.FromResult(new ResumenTableroRespuesta
                {
                    Exito = false,
                    Error = new SICAFIN.Contratos.Comun.Error { Codigo = "E-SEG-SESION", Mensaje = "Sesión expirada." },
                });
            });
            modelo.ErrorSesion += codigo => codigoNotificado = codigo;
            modelo.AplicarSesion(CrearContexto(["REPRESENTANTE_LEGAL"]));
            await Assert.IsAssignableFrom<Task>(modelo.ActualizarCommand.ExecutionTask).WaitAsync(TestContext.Current.CancellationToken);
            Assert.Single(modelo.Bloques);

            await modelo.ActualizarCommand.ExecuteAsync(null);
            Assert.Empty(modelo.Bloques);
            Assert.Empty(modelo.ErroresBloques);
            Assert.Equal("E-SEG-SESION", codigoNotificado);
        });

    [Fact]
    public Task Inicio_CambiarUsuarioRestableceEstadoCompleto() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var canal = new CanalServicio(new HttpClientHandler(), reloj: new FakeTimeProvider());
            using var modelo = new PantallaInicioViewModel(canal, static (_, _) =>
                Task.FromResult(new ResumenTableroRespuesta { Exito = true }));
            modelo.AplicarSesion(CrearContexto(["ADMINISTRADOR_SISTEMA"]));
            await Assert.IsAssignableFrom<Task>(modelo.ActualizarCommand.ExecutionTask).WaitAsync(TestContext.Current.CancellationToken);
            modelo.PeriodoSeleccionado = "Personalizado";
            modelo.FechaDesde = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            modelo.FechaHasta = new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero);
            modelo.MensajeValidacion = "Error previo";

            modelo.CambiarUsuario(null);
            Assert.Equal("Últimos 30 días", modelo.PeriodoSeleccionado);
            Assert.Null(modelo.FechaDesde);
            Assert.Null(modelo.FechaHasta);
            Assert.Null(modelo.MensajeValidacion);
            Assert.Equal("Sesión autenticada", modelo.RolVisible);
        });

    [Fact]
    public Task Inicio_ReintentarBloqueReutilizaPeriodoAplicadoYValidaSinCargaPrevia() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var canal = new CanalServicio(new HttpClientHandler(), reloj: new FakeTimeProvider());
            var presets = new List<string>();
            using var modelo = new PantallaInicioViewModel(canal, (sol, _) =>
            {
                presets.Add(sol.Preset);
                return Task.FromResult(new ResumenTableroRespuesta { Exito = true });
            });
            modelo.AplicarSesion(CrearContexto(["REPRESENTANTE_LEGAL"]));
            await Assert.IsAssignableFrom<Task>(modelo.ActualizarCommand.ExecutionTask).WaitAsync(TestContext.Current.CancellationToken);
            modelo.PeriodoSeleccionado = "Personalizado";
            modelo.FechaDesde = null;
            modelo.FechaHasta = null;

            await modelo.ReintentarBloqueCommand.ExecuteAsync(new ErrorBloqueTablero { Clave = "SOCIOS", Mensaje = "Fallo" });
            Assert.Equal(2, presets.Count);
            Assert.Equal("30D", presets[1]);
            Assert.Null(modelo.MensajeValidacion);

            using var sinCarga = new PantallaInicioViewModel(canal, (sol, _) =>
            {
                presets.Add(sol.Preset);
                return Task.FromResult(new ResumenTableroRespuesta { Exito = true });
            });
            sinCarga.PeriodoSeleccionado = "Personalizado";
            sinCarga.FechaDesde = null;
            sinCarga.FechaHasta = null;
            sinCarga.AplicarSesion(CrearContexto(["REPRESENTANTE_LEGAL"]));
            if (sinCarga.ActualizarCommand.ExecutionTask is { } cargaInicial)
            {
                await cargaInicial.WaitAsync(TestContext.Current.CancellationToken);
            }
            sinCarga.MensajeValidacion = null;
            await sinCarga.ReintentarBloqueCommand.ExecuteAsync(new ErrorBloqueTablero { Clave = "SOCIOS", Mensaje = "Fallo" });
            Assert.Equal(2, presets.Count);
            Assert.NotNull(sinCarga.MensajeValidacion);
        });

    private static ContextoSesionCliente CrearContexto(IReadOnlyList<string> roles) =>
        new(new ResultadoInicioSesionCliente(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Denis",
            "token-sesion-pruebas",
            roles,
            ["socios.consultar"],
            ["socios.consultar"]));
}
