using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Categoria", "Escritorio")]
public sealed class ConsultarContabilidadEscritorioPruebas
{
    [Fact]
    public Task BuscarPlanYMatriz_ConsultanServidorPaginanDiezYNoCambianPadreAlSeleccionar() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteContabilidad();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaContabilidadViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.BusquedaPlanCuentas = "  1101  ";
            pantalla.SoloMovimientoPlan = true;

            await pantalla.BuscarPlanCuentasCommand.ExecuteAsync(null);

            var solPlan = Assert.Single(transporte.ConsultasPlan);
            Assert.Equal("1101", ContratosGrpcPrueba.Campo<string>(solPlan, "filtro_texto"));
            Assert.True(ContratosGrpcPrueba.Campo<bool>(solPlan, "solo_vigentes"));
            Assert.True(ContratosGrpcPrueba.Campo<bool>(solPlan, "solo_movimiento"));
            Assert.Equal(8, pantalla.PaginadorPlanCuentas.Elementos.Count);
            Assert.Equal(2, pantalla.PaginadorPlanCuentas.TotalPaginas);

            var primera = pantalla.PaginadorPlanCuentas.Elementos[0];
            pantalla.CuentaSeleccionada = primera;
            Assert.True(string.IsNullOrEmpty(pantalla.Cuenta.CodigoPadre));
            pantalla.UsarCuentaComoPadreCommand.Execute(null);
            Assert.Equal(primera.Codigo, pantalla.Cuenta.CodigoPadre);
            Assert.IsType<PanelFormularioCuentaContable>(pantalla.ModeloFormularioFlotante);
            pantalla.CerrarFormularioFlotanteCommand.Execute(null);

            pantalla.BusquedaMatrizContable = "  DEPOSITO  ";
            pantalla.ModuloFiltroMatriz = "AHO";
            await pantalla.BuscarMatrizContableCommand.ExecuteAsync(null);

            var solMatriz = Assert.Single(transporte.ConsultasMatriz);
            Assert.Equal("DEPOSITO", ContratosGrpcPrueba.Campo<string>(solMatriz, "filtro_texto"));
            Assert.Equal("AHO", ContratosGrpcPrueba.Campo<string>(solMatriz, "modulo"));
            Assert.Equal(8, pantalla.PaginadorMatrizContable.Elementos.Count);
            Assert.Equal(2, pantalla.PaginadorMatrizContable.TotalPaginas);

            pantalla.CambiarUsuario(Guid.CreateVersion7());
            Assert.Empty(pantalla.PaginadorPlanCuentas.Elementos);
            Assert.Empty(pantalla.PaginadorMatrizContable.Elementos);
        });

    [Fact]
    public Task Matriz_EquilibraLasContrapartidasYConservaSelectoresYComando() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaContabilidadViewModel(canal);
                return (modelo, new PantallaContabilidad { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaContabilidadViewModel>(vista.DataContext);
                Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                var tabla = Assert.IsType<TablaEstandar>(vista.FindControl<TablaEstandar>("TablaMatrizContable"));
                Assert.Equal(960, tabla.AnchoMinimoContenido);
                var grilla = Assert.IsType<Grid>(tabla.Encabezado);
                Assert.Equal(grilla.ColumnDefinitions[3].Width, grilla.ColumnDefinitions[4].Width);

                var panel = new PanelMatrizContable { DataContext = new PanelFormularioMatrizContable(modelo) };
                var ventanaPanel = new Window { Content = panel, Width = 900, Height = 760 };
                try
                {
                    ventanaPanel.Show();
                    Dispatcher.UIThread.RunJobs();
                    var selectores = panel.GetVisualDescendants()
                        .OfType<SICAFIN.Escritorio.Controles.Formularios.SelectorBuscable>()
                        .ToArray();
                    Assert.Contains(selectores,
                        selector => Avalonia.Automation.AutomationProperties.GetName(selector) == "Tipo de transacción");
                    Assert.Contains(selectores,
                        selector => Avalonia.Automation.AutomationProperties.GetName(selector) == "Cuenta del debe");
                    Assert.Contains(selectores,
                        selector => Avalonia.Automation.AutomationProperties.GetName(selector) == "Cuenta del haber");
                    var guardar = Assert.Single(panel.GetVisualDescendants().OfType<Button>(),
                        boton => ReferenceEquals(boton.Command, modelo.GuardarMatrizCommand));
                    Assert.True(guardar.IsEffectivelyVisible);
                }
                finally
                {
                    ventanaPanel.Close();
                }
            });

    [Fact]
    public Task Importacion_DistingueArchivoYRespaldoSinCambiarLosComandos() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaContabilidadViewModel(canal);
                return (modelo, new PantallaContabilidad { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaContabilidadViewModel>(vista.DataContext);
                Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 3;
                Dispatcher.UIThread.RunJobs();
                var formulario = Assert.IsType<Border>(vista.FindControl<Border>("FormularioImportacion"));
                Assert.Contains(formulario.GetVisualDescendants().OfType<SICAFIN.Escritorio.Controles.Formularios.SelectorBuscable>(),
                    selector => Avalonia.Automation.AutomationProperties.GetName(selector) == "Resolución de aprobación del lote");
                var archivos = Assert.IsType<WrapPanel>(vista.FindControl<WrapPanel>("AccionesArchivoPlan"));
                Assert.Collection(archivos.Children.OfType<Button>(),
                    plantilla => Assert.Same(modelo.GuardarPlantillaCommand, plantilla.Command),
                    elegir => Assert.Same(modelo.ElegirCsvCommand, elegir.Command));
                var importar = Assert.Single(formulario.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.ImportarCommand));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, importar.HorizontalAlignment);
            });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DebounceContable_ReemplazaElFiltroAunqueHayaUnaConsultaActiva(bool matriz) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            var reloj = new FakeTimeProvider();
            var iniciada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var recargada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var llamadas = 0;
            using var transporte = new TransporteContabilidad
            {
                AntesDeResponder = async cancellationToken =>
                {
                    if (Interlocked.Increment(ref llamadas) == 1)
                    {
                        iniciada.TrySetResult();
                        await liberar.Task.WaitAsync(cancellationToken);
                    }
                },
            };
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConReloj(reloj);
            using var canal = sesion.ConstruirCanal();
            using var pantalla = sesion.PrepararPantalla(new PantallaContabilidadViewModel(canal));
            pantalla.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(pantalla.Ocupado) && !pantalla.Ocupado
                    && Volatile.Read(ref llamadas) == 2)
                {
                    recargada.TrySetResult();
                }
            };

            var comando = matriz ? pantalla.BuscarMatrizContableCommand : pantalla.BuscarPlanCuentasCommand;
            Task consulta = comando.ExecuteAsync(null);
            try
            {
                await iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                Assert.False(comando.CanExecute(null));
                if (matriz)
                {
                    pantalla.BusquedaMatrizContable = "  Nuevo  ";
                    pantalla.ModuloFiltroMatriz = "AHO";
                }
                else
                {
                    pantalla.BusquedaPlanCuentas = "  Nuevo  ";
                    pantalla.SoloMovimientoPlan = true;
                }

                reloj.Advance(TimeSpan.FromMilliseconds(300));
                Dispatcher.UIThread.RunJobs();
            }
            finally
            {
                liberar.TrySetResult();
            }

            await consulta.WaitAsync(TimeSpan.FromSeconds(5), ct);
            await recargada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            List<IMessage> solicitudes = matriz ? transporte.ConsultasMatriz : transporte.ConsultasPlan;
            var vigente = solicitudes[^1];
            Assert.Equal("Nuevo", ContratosGrpcPrueba.Campo<string>(vigente, "filtro_texto"));
            if (matriz)
            {
                Assert.Equal("AHO", ContratosGrpcPrueba.Campo<string>(vigente, "modulo"));
                Assert.NotEmpty(pantalla.PaginadorMatrizContable.Elementos);
            }
            else
            {
                Assert.True(ContratosGrpcPrueba.Campo<bool>(vigente, "solo_movimiento"));
                Assert.NotEmpty(pantalla.PaginadorPlanCuentas.Elementos);
            }
        });

    private sealed class TransporteContabilidad : HttpMessageHandler
    {
        public List<IMessage> ConsultasPlan { get; } = [];
        public List<IMessage> ConsultasMatriz { get; } = [];
        public Func<CancellationToken, Task>? AntesDeResponder { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var payload = await request.Content!.ReadAsByteArrayAsync(ct);
            if (AntesDeResponder is { } antesDeResponder)
            {
                await antesDeResponder(ct);
            }

            if (request.RequestUri!.AbsolutePath.EndsWith("/ConsultarPlanCuentas", StringComparison.Ordinal))
            {
                ConsultasPlan.Add(ContratosGrpcPrueba.LeerSolicitud("Contabilidad.ConsultarPlanCuentasSolicitud", payload));
                var resp = ContratosGrpcPrueba.Crear("Contabilidad.ConsultarPlanCuentasRespuesta", ("exito", true));
                for (var i = 0; i < 11; i++)
                {
                    ContratosGrpcPrueba.Agregar(
                        resp,
                        "cuentas",
                        ContratosGrpcPrueba.Crear(
                            "Contabilidad.PlanCuentaResumen",
                            ("cuenta_contable_id", Guid.CreateVersion7().ToString("D")),
                            ("codigo", $"1101{i:D2}"),
                            ("nombre", $"Cuenta {i}"),
                            ("nivel", 3),
                            ("codigo_padre", "1101"),
                            ("naturaleza", "D"),
                            ("movimiento", true),
                            ("vigente_desde", "2026-01-01")));
                }

                return ContratosGrpcPrueba.Enmarcar(resp);
            }

            Assert.EndsWith("/ConsultarMatrizContable", request.RequestUri.AbsolutePath, StringComparison.Ordinal);
            ConsultasMatriz.Add(ContratosGrpcPrueba.LeerSolicitud("Contabilidad.ConsultarMatrizContableSolicitud", payload));
            var respMatriz = ContratosGrpcPrueba.Crear("Contabilidad.ConsultarMatrizContableRespuesta", ("exito", true));
            for (var i = 0; i < 11; i++)
            {
                ContratosGrpcPrueba.Agregar(
                    respMatriz,
                    "reglas",
                    ContratosGrpcPrueba.Crear(
                        "Contabilidad.MatrizContableResumen",
                        ("matriz_id", Guid.CreateVersion7().ToString("D")),
                        ("tipo_codigo", $"TIPO_{i}"),
                        ("tipo_modulo", "AHO"),
                        ("componente", "CAPITAL"),
                        ("cuenta_debe_codigo", "110105"),
                        ("cuenta_debe_nombre", "Caja"),
                        ("cuenta_haber_codigo", "210105"),
                        ("cuenta_haber_nombre", "Ahorro"),
                        ("vigente_desde", "2026-01-01")));
            }

            return ContratosGrpcPrueba.Enmarcar(respMatriz);
        }
    }
}
