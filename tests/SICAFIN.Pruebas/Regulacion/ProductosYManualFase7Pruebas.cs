using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Tarjetas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Escritorio")]
public sealed class ProductosYManualFase7Pruebas
{
    [Fact]
    public Task ProductosCredito_SinKpiSolitarioNiPrecargarYAccionesPorFila() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFase7();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);

            var vm = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaProductosCreditoViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(vm);
            var consulta = vm.ConsultarProductosCommand.ExecutionTask ?? vm.ConsultarProductosCommand.ExecuteAsync(null);
            await transporte.ProductosConsultados.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            await consulta.WaitAsync(TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            Assert.Single(vm.PaginasProductos.Elementos);

            var vista = new PantallaProductosCredito { DataContext = vm };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(vista.GetVisualDescendants().OfType<TarjetaKpi>());
                Assert.DoesNotContain(vista.GetVisualDescendants().OfType<Button>(),
                    b => Equals(b.Content, "Precargar desde sesión"));
                Assert.Contains(vista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "ACCIONES");

                vm.TextoBusqueda = "MICRO";
                Assert.Single(vm.PaginasProductos.Elementos);
                vm.TextoBusqueda = "NO-EXISTE";
                Assert.Empty(vm.PaginasProductos.Elementos);
                vm.TextoBusqueda = string.Empty;
                Assert.Single(vm.PaginasProductos.Elementos);
            }, 1280, 900);

            vm.AbrirSuspenderProductoCommand.Execute(vm.PaginasProductos.Elementos[0]);
            Assert.IsType<FormularioGestionProductoCredito>(vm.ModeloFormularioFlotante);
            Assert.False(vm.FormularioFlotanteEsLateral);

            vm.CerrarFormularioFlotanteCommand.Execute(null);
            vm.AbrirActivarProductoCommand.Execute(new PantallaProductosCreditoViewModel.FilaProducto(
                transporte.ProductoId, "EVAL-1", "En evaluación", "Francés", "12%", "$ 100 – $ 1,000", "En evaluación", transporte.ProductoId));
            Assert.True(vm.FormularioFlotanteEsLateral);
        });

    [Fact]
    public Task CanalesPago_SinKpiSolitarioYUsaModalesYBuscadorPredictivo() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFase7();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);

            var vm = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaCanalesPagoViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(vm);
            await vm.ConsultarCanalesCommand.ExecuteAsync(null);

            var vista = new PantallaCanalesPago { DataContext = vm };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                Assert.Empty(vista.GetVisualDescendants().OfType<TarjetaKpi>());
                Assert.DoesNotContain(vista.GetVisualDescendants().OfType<Button>(),
                    b => Equals(b.Content, "Precargar desde sesión"));
                Assert.Contains(vista.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "ACCIONES");
            }, 1280, 900);

            vm.EditarCanalCommand.Execute(Assert.Single(vm.PaginadorCanales.Elementos));
            Assert.IsType<FormularioConfigurarCanalPago>(vm.ModeloFormularioFlotante);
            Assert.Equal("VENTANILLA", vm.CodigoCanal);

            vm.CerrarFormularioFlotanteCommand.Execute(null);
            vm.AbrirValidarRolCommand.Execute(null);
            var drawer = Assert.IsType<FormularioValidarDescuentoRol>(vm.ModeloFormularioFlotante);
            Assert.True(vm.FormularioFlotanteEsLateral);
            var panel = new PanelValidarDescuentoRol { DataContext = drawer };
            AsistentePresentacionAvalonia.EnVentana(panel, () =>
            {
                Assert.Single(panel.GetVisualDescendants().OfType<BuscadorSocioPredictivo>());
            }, 640, 800);
        });

    [Fact]
    public Task ManualCredito_SinPrecargarNiReferenciasTruncadas() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFase7();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);

            var vm = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaManualCreditoViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(vm);
            var consulta = vm.ConsultarManualCommand.ExecutionTask ?? vm.ConsultarManualCommand.ExecuteAsync(null);
            await transporte.ManualConsultado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            await consulta.WaitAsync(TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();

            var vista = new PantallaManualCredito { DataContext = vm };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                Assert.DoesNotContain(vista.GetVisualDescendants().OfType<Button>(),
                    b => Equals(b.Content, "Precargar desde sesión"));
                Assert.All(vm.TablaNiveles.Paginador.Elementos, f => Assert.DoesNotContain("Ref.", f.C4));
                Assert.All(vm.TablaRequisitos.Paginador.Elementos, f => Assert.DoesNotContain("Ref.", f.C1));
                Assert.All(vm.TablaHistorial.Paginador.Elementos, f =>
                {
                    Assert.DoesNotContain("Ref.", f.C3);
                    Assert.DoesNotContain("Ref.", f.C4);
                });
            }, 1280, 900);

            vm.AbrirVersionarManualCommand.Execute(null);
            var drawer = new PanelVersionarManualCredito { DataContext = new FormularioVersionarManualCredito(vm) };
            AsistentePresentacionAvalonia.EnVentana(drawer, () =>
            {
                var botones = drawer.GetVisualDescendants().OfType<Button>().Select(b => b.Content as string).ToArray();
                Assert.Contains("Agregar nivel", botones);
                Assert.Contains("Agregar requisito", botones);
            }, 720, 760);
        });

    [Fact]
    public Task EstadosFinancieros_FirmarYReemplazarCierranDialogoAntesDeConfirmar() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFase7();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);

            var vm = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaEstadosFinancierosViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(vm);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var fila = Assert.Single(vm.PaginadorEstados.Elementos);
            vm.EstadoSeleccionado = fila;
            vm.RepresentanteDignatarioId = transporte.ProductoId;
            vm.AbrirFormularioFirmaCommand.Execute(fila);
            Assert.True(vm.MostrarFormularioFlotante);

            vm.FirmarEstadoFinancieroCommand.Execute(null);
            Assert.False(vm.MostrarFormularioFlotante);
            Assert.NotNull(comp.ModeloPrincipal.ConfirmacionCreditoActiva);
        });

    private static async Task AutenticarAsync(Composicion comp)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(comp.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "admin.fase7";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(comp.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    private sealed class TransporteFase7 : HttpMessageHandler
    {
        public TaskCompletionSource ProductosConsultados { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ManualConsultado { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string ProductoId { get; } = Guid.CreateVersion7().ToString("D");
        private string Id { get; } = Guid.CreateVersion7().ToString("D");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var metodo = request.RequestUri!.AbsolutePath.Split('/')[^1];
            if (metodo == "ConsultarProductosCredito")
            {
                ProductosConsultados.TrySetResult();
            }
            if (metodo == "ConsultarManualCredito")
            {
                ManualConsultado.TrySetResult();
            }
            if (metodo == "IniciarSesion")
            {
                var sesion = ContratosGrpcPrueba.Crear(
                    "ControlAcceso.IniciarSesionRespuesta",
                    ("exito", true),
                    ("sesion_usuario_id", Id),
                    ("usuario_id", Id),
                    ("nombre_usuario", "admin.fase7"),
                    ("token_sesion", "token-fase7"));
                ContratosGrpcPrueba.AgregarTextos(sesion, "roles", "ADMINISTRADOR_SISTEMA", "REPRESENTANTE_LEGAL", "CONTADOR");
                ContratosGrpcPrueba.AgregarTextos(
                    sesion,
                    "permisos",
                    "d12.definir_producto_de_credito",
                    "d12.configurar_canales_de_pago",
                    "d12.mantener_manual_de_credito",
                    "d10.emitir_estados_financieros",
                    "d10.firmar_estados_financieros",
                    "d10.reemplazar_estado_financiero");
                ContratosGrpcPrueba.AplicarCapacidades(sesion);
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(sesion));
            }

            IMessage respuesta = metodo switch
            {
                "ConsultarProductosCredito" => CrearProductos(),
                "ConsultarCanalesPago" => CrearCanales(),
                "ConsultarManualCredito" => CrearManual(),
                "ConsultarReferenciasRegulacion" => ContratosGrpcPrueba.Crear("Regulacion.ConsultarReferenciasRegulacionRespuesta", ("exito", true)),
                "ListarSesionesOrgano" => ContratosGrpcPrueba.Crear("Gobierno.ListarSesionesOrganoRespuesta", ("exito", true)),
                "ListarOrganos" => ContratosGrpcPrueba.Crear("Gobierno.ListarOrganosRespuesta", ("exito", true)),
                "ConsultarNormasYObligaciones" => ContratosGrpcPrueba.Crear("Regulacion.ConsultarNormasYObligacionesRespuesta", ("exito", true)),
                "ListarUsuarios" => ContratosGrpcPrueba.Crear("ControlAcceso.ListarUsuariosRespuesta", ("exito", true)),
                "ListarDignatarios" => ContratosGrpcPrueba.Crear("Gobierno.ListarDignatariosRespuesta", ("exito", true)),
                "ConsultarUsuarios" => new SICAFIN.Contratos.ControlAcceso.ConsultarUsuariosRespuesta { Exito = true },
                "ListarEmisionesFinancieras" => CrearEmisiones(),
                _ => throw new InvalidOperationException($"Método inesperado: {metodo}"),
            };

            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
        }

        private SICAFIN.Contratos.Reportes.ListarEmisionesFinancierasRespuesta CrearEmisiones()
        {
            var resp = new SICAFIN.Contratos.Reportes.ListarEmisionesFinancierasRespuesta
            {
                Exito = true,
                Pagina = 1,
                TotalRegistros = 1,
            };
            resp.Filas.Add(new SICAFIN.Contratos.Reportes.EmisionFinancieraResumen
            {
                ReporteEmitidoId = ProductoId,
                Periodo = "2026-12",
                FechaCorte = "2026-12-31",
                TipoEstado = "BALANCE_GENERAL",
                Estado = "EMITIDO",
                Version = 1,
            });
            return resp;
        }

        private IMessage CrearProductos()
        {
            var resp = ContratosGrpcPrueba.Crear("Regulacion.ListadoProductosCreditoRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "productos", ContratosGrpcPrueba.Crear(
                "Regulacion.ProductoCreditoDatos",
                ("producto_id", ProductoId),
                ("codigo", "MICRO-01"),
                ("nombre", "Microcrédito productivo"),
                ("metodo", "FRANCES"),
                ("tasa_nominal_anual_millonesimas", 145000L),
                ("monto_minimo_centavos", 10000L),
                ("monto_maximo_centavos", 500000L),
                ("estado", "ACTIVO"),
                ("segmento_id", Id)));
            return resp;
        }

        private IMessage CrearCanales()
        {
            var resp = ContratosGrpcPrueba.Crear("Regulacion.ConsultarCanalesPagoRespuesta", ("exito", true));
            var canal = ContratosGrpcPrueba.Crear(
                "Regulacion.CanalPagoPublicacionDatos",
                ("canal_id", Id),
                ("codigo", "VENTANILLA"));
            ContratosGrpcPrueba.Agregar(canal, "orden_imputacion", ContratosGrpcPrueba.Crear(
                "Regulacion.PosicionImputacionDatos",
                ("producto_id", ProductoId),
                ("componente", "MORA"),
                ("orden", 1)));
            ContratosGrpcPrueba.Agregar(resp, "canales", canal);
            return resp;
        }

        private IMessage CrearManual()
        {
            var version = ContratosGrpcPrueba.Crear(
                "Regulacion.VersionManualCreditoDatos",
                ("version_manual_id", Id),
                ("version", 1),
                ("vigente_desde", "2026-01-01"),
                ("resolucion_aprobacion_id", Id),
                ("archivo_id", Id));
            ContratosGrpcPrueba.Agregar(version, "niveles_aprobacion", ContratosGrpcPrueba.Crear(
                "Regulacion.NivelAprobacionDatos",
                ("monto_desde_centavos", 0L),
                ("riesgo_max", "BAJO"),
                ("organo_id", Id),
                ("firmas_requeridas", 2)));
            ContratosGrpcPrueba.Agregar(version, "requisitos_documentales", ContratosGrpcPrueba.Crear(
                "Regulacion.RequisitoDocumentalManualDatos",
                ("producto_id", ProductoId),
                ("documento", "Cédula vigente"),
                ("obligatorio", true)));
            var manual = ContratosGrpcPrueba.Crear("Regulacion.ManualCreditoDatos", ("version_vigente", version));
            ContratosGrpcPrueba.Agregar(manual, "historial_versiones", version);
            return ContratosGrpcPrueba.Crear("Regulacion.ConsultarManualCreditoRespuesta", ("exito", true), ("manual", manual));
        }
    }
}
