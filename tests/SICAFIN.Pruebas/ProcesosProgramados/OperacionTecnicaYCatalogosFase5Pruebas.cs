using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ProcesosProgramados;

[Trait("Categoria", "Escritorio")]
public sealed class OperacionTecnicaYCatalogosFase5Pruebas
{
    [Fact]
    public Task SubseccionOperacionTecnica_AgrupaTresPantallasEnOrden() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFase5();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);

            comp.ModeloPrincipal.AbrirSeccionCommand.Execute("Operación técnica");
            Assert.Equal("Operación técnica", comp.ModeloPrincipal.SeccionAbierta?.Titulo);
            Assert.Equal(
                ["Sellado y migración de base", "Procesos financieros", "Cuentas, grupo y cumplimiento"],
                comp.ModeloPrincipal.SeccionAbierta!.Accesos.Select(a => a.Titulo));
            Assert.Equal(
                [typeof(PantallaSelladoYMigracionBaseViewModel), typeof(PantallaProcesosFinancierosViewModel), typeof(PantallaCuentasGrupoYCumplimientoViewModel)],
                RegistroDescriptoresPantallas.FiltrarPorSeccion(comp.ModeloPrincipal.Pantallas, "Operación técnica").Select(p => p.GetType()));
        });

    [Fact]
    public Task Sellado_AutoCargaYRefrescaTrasEmitirSello() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFase5();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);

            var sellado = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaSelladoYMigracionBaseViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(sellado);
            await transporte.PrimeraConsultaSellos.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            if (sellado.ConsultarSellosCommand.ExecutionTask is { } consulta)
            {
                await consulta.WaitAsync(TestContext.Current.CancellationToken);
            }
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, transporte.ConsultasSellos);
            Assert.Equal("1", sellado.CantidadSellosVisible);

            sellado.SelloFecha = "2026-12-01";
            sellado.SolicitarSelladoCommand.Execute(null);
            await comp.ModeloPrincipal.ConfirmacionCreditoActiva!.ConfirmarOperacionCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            Assert.Contains("SellarBitacora", transporte.Metodos);
            Assert.True(transporte.ConsultasSellos >= 2);
            Assert.Contains("Sello de bitácora generado", sellado.Mensaje ?? comp.ModeloPrincipal.MensajeNotificacion);
        });

    [Fact]
    public Task EvaluacionReglas_OcultaUuidDeAlertaYSinPrecargarEnEncabezado() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFase5();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);

            var cumplimiento = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaCuentasGrupoYCumplimientoViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(cumplimiento);
            cumplimiento.ReglasFechaCorte = "2026-12-31";
            cumplimiento.SolicitarEvaluacionReglasCommand.Execute(null);
            await comp.ModeloPrincipal.ConfirmacionCreditoActiva!.ConfirmarOperacionCommand.ExecuteAsync(null);

            var fila = Assert.Single(cumplimiento.TablaEvaluaciones.Paginador.Elementos);
            Assert.Equal("Alerta generada", fila.C5);
            Assert.DoesNotContain(transporte.AlertaId, fila.C5);

            var vista = new PantallaCuentasGrupoYCumplimiento { DataContext = cumplimiento };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                var encabezado = Assert.Single(vista.GetVisualDescendants().OfType<EncabezadoPagina>());
                Assert.Null(encabezado.AccionesAdicionales);
                Assert.DoesNotContain(vista.GetVisualDescendants().OfType<Button>(),
                    b => Equals(b.Content, "Precargar desde sesión"));
            }, 1280, 900);

            cumplimiento.AbrirCuentasInactivasCommand.Execute(null);
            Assert.IsType<FormularioCuentasInactivas>(cumplimiento.ModeloFormularioFlotante);
            cumplimiento.AbrirReclasificarGrupoCommand.Execute(null);
            Assert.IsType<FormularioReclasificarGrupo>(cumplimiento.ModeloFormularioFlotante);
            cumplimiento.AbrirEvaluarReglasCommand.Execute(null);
            Assert.IsType<FormularioEvaluarReglas>(cumplimiento.ModeloFormularioFlotante);
        });

    [Fact]
    public Task CargarCatalogoYConsultarTraduccion_MuestranHistorialYEstadoVacio() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFase5();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);

            var cargar = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaCargarCatalogoViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(cargar);
            cargar.EnteCodigo = "SEPS";
            cargar.EnteNombre = "Ente";
            cargar.Numero = "018";
            cargar.NombreCatalogo = "Destinos";
            cargar.VersionFuente = "2026.12";
            cargar.VigenteDesde = "2026-12-01";
            cargar.ValoresTexto = "001\tProductivo\t2026-12-01";
            cargar.HomologacionesTexto = "DESTINOS\tP\t001\t2026-12-01";
            cargar.ListaVerificacion = "DESTINOS";
            cargar.ValorVerificacion = "P";
            cargar.FechaVerificacion = "2026-12-01";
            cargar.Confirmada = true;
            await cargar.CargarCommand.ExecuteAsync(null);
            Assert.Single(cargar.TablaCargasRecientes.Paginador.Elementos);
            Assert.Equal("001", cargar.TablaCargasRecientes.Paginador.Elementos[0].C4);

            var traducir = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaConsultarTraduccionViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(traducir);
            traducir.ListaInterna = "DESTINOS";
            traducir.ValorInterno = "X";
            traducir.FechaHecho = "2026-12-01";
            await traducir.ConsultarCommand.ExecuteAsync(null);
            Assert.True(traducir.SinCoincidencias);

            var vistaTraduccion = new PantallaConsultarTraduccion { DataContext = traducir };
            AsistentePresentacionAvalonia.EnVentana(vistaTraduccion, () =>
            {
                Assert.Contains(vistaTraduccion.GetVisualDescendants().OfType<EstadoVacio>(),
                    e => e.IsEffectivelyVisible && e.Titulo == "Sin homologación vigente");
            }, 1024, 800);
        });

    private static async Task AutenticarAsync(Composicion comp)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(comp.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "admin.fase5";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(comp.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    private sealed class TransporteFase5 : HttpMessageHandler
    {
        public List<string> Metodos { get; } = [];
        public int ConsultasSellos { get; private set; }
        public TaskCompletionSource PrimeraConsultaSellos { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string AlertaId { get; } = Guid.CreateVersion7().ToString("D");
        private string Id { get; } = Guid.CreateVersion7().ToString("D");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var metodo = request.RequestUri!.AbsolutePath.Split('/')[^1];
            Metodos.Add(metodo);

            if (metodo == "IniciarSesion")
            {
                var sesion = ContratosGrpcPrueba.Crear(
                    "ControlAcceso.IniciarSesionRespuesta",
                    ("exito", true),
                    ("sesion_usuario_id", Id),
                    ("usuario_id", Id),
                    ("nombre_usuario", "admin.fase5"),
                    ("token_sesion", "token-fase5"));
                ContratosGrpcPrueba.AgregarTextos(sesion, "roles", "ADMINISTRADOR_SISTEMA");
                ContratosGrpcPrueba.AgregarTextos(
                    sesion,
                    "permisos",
                    "d13.mantener_catalogos_externos",
                    "d15.sellar_bitacora",
                    "d15.marcar_cuentas_inactivas",
                    "d15.reclasificar_grupo_de_la_caja",
                    "d15.evaluar_reglas_de_cumplimiento",
                    "d15.devengar_interes_diario",
                    "d15.capitalizar_intereses",
                    "d15.generar_mora_y_debitar_cuotas_vencidas",
                    "d16.actualizar_version_y_migrar_la_base");
                ContratosGrpcPrueba.AplicarCapacidades(sesion);
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(sesion));
            }

            if (metodo == "ConsultarSellosBitacora")
            {
                ConsultasSellos++;
                PrimeraConsultaSellos.TrySetResult();
                var resp = ContratosGrpcPrueba.Crear("ProcesosProgramados.ConsultarSellosBitacoraRespuesta", ("exito", true));
                ContratosGrpcPrueba.Agregar(resp, "sellos", ContratosGrpcPrueba.Crear(
                    "ProcesosProgramados.SelloBitacoraDatos",
                    ("sello_id", Id),
                    ("fecha", "2026-12-01"),
                    ("evento_desde", 1L),
                    ("evento_hasta", 50L),
                    ("cantidad_eventos", 50),
                    ("hash_raiz", "abc123")));
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(resp));
            }

            IMessage respuesta = metodo switch
            {
                "SellarBitacora" => ContratosGrpcPrueba.Crear(
                    "ProcesosProgramados.SellarBitacoraRespuesta",
                    ("exito", true),
                    ("sello", ContratosGrpcPrueba.Crear(
                        "ProcesosProgramados.SelloBitacoraDatos",
                        ("sello_id", Id),
                        ("fecha", "2026-12-01"),
                        ("evento_desde", 1L),
                        ("evento_hasta", 50L),
                        ("cantidad_eventos", 50),
                        ("hash_raiz", "abc123")))),
                "EvaluarReglasDeCumplimiento" => CrearEvaluaciones(),
                "CargarCatalogoExterno" => ContratosGrpcPrueba.Crear(
                    "ControlAcceso.CargarCatalogoExternoRespuesta",
                    ("exito", true),
                    ("codigo_verificado", "001")),
                "TraducirCodigoExterno" => ContratosGrpcPrueba.Crear(
                    "ControlAcceso.TraducirCodigoExternoRespuesta",
                    ("exito", true),
                    ("encontrado", false)),
                "ListarUsuarios" => ContratosGrpcPrueba.Crear("ControlAcceso.ListarUsuariosRespuesta", ("exito", true)),
                "ListarPoliticasRetencion" => ContratosGrpcPrueba.Crear("ControlAcceso.ListarPoliticasRetencionRespuesta", ("exito", true)),
                _ => throw new InvalidOperationException($"Método inesperado: {metodo}"),
            };

            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
        }

        private IMessage CrearEvaluaciones()
        {
            var resultado = ContratosGrpcPrueba.Crear(
                "ProcesosProgramados.EvaluarReglasDeCumplimientoDatos",
                ("fecha_corte", "2026-12-31"),
                ("reglas_evaluadas", 1),
                ("reglas_incumplidas", 1),
                ("alertas_generadas", 1));
            ContratosGrpcPrueba.Agregar(resultado, "detalle", ContratosGrpcPrueba.Crear(
                "ProcesosProgramados.EvaluacionReglaResultadoDatos",
                ("evaluacion_id", Id),
                ("regla_id", Id),
                ("codigo_regla", "REG_CAP"),
                ("valor_medido", 12L),
                ("valor_limite", 10L),
                ("resultado", "INCUMPLE"),
                ("alerta_cumplimiento_id", AlertaId)));
            return ContratosGrpcPrueba.Crear("ProcesosProgramados.EvaluarReglasDeCumplimientoRespuesta", ("exito", true), ("resultado", resultado));
        }
    }
}
