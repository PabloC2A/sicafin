using System.Net.Http;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.D15;

[Trait("Categoria", "Escritorio")]
public sealed class OperacionTecnicaEscritorioPruebas
{
    [Fact]
    public Task SeparacionRoles_SoloAdministradorNoAuditorConPermisoVeOperacionTecnica() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using (var compAdmin = new Composicion(new TransporteAcceso(
                ["ADMINISTRADOR_SISTEMA"],
                "d15.sellar_bitacora",
                "d16.actualizar_version_y_migrar_la_base")))
            {
                await AutenticarAsync(compAdmin);
                var op = Assert.Single(compAdmin.ModeloPrincipal.Pantallas.OfType<PantallaOperacionTecnicaViewModel>());
                Assert.True(op.PuedeSellarBitacora);
                Assert.True(op.PuedeMigrarBase);
                Assert.False(op.PuedeMarcarInactivas);
                Assert.False(op.PuedeReclasificarGrupo);
                Assert.False(op.PuedeEvaluarReglas);
                Assert.False(op.PuedeDevengarInteres);
                Assert.False(op.PuedeCapitalizarIntereses);
                Assert.False(op.PuedeGenerarMora);
            }

            string[][] perfilesExcluidos =
            [
                ["AUDITOR"],
                ["CAJERO"],
                ["SECRETARIO"],
                ["CONTADOR"],
                ["OFICIAL_CUMPLIMIENTO"],
                ["REPRESENTANTE_LEGAL"],
                ["ADMINISTRADOR_SISTEMA", "AUDITOR"],
            ];

            foreach (var roles in perfilesExcluidos)
            {
                using var comp = new Composicion(new TransporteAcceso(
                    roles,
                    "d15.sellar_bitacora",
                    "d15.marcar_cuentas_inactivas",
                    "d15.reclasificar_grupo_de_la_caja",
                    "d15.evaluar_reglas_de_cumplimiento",
                    "d15.devengar_interes_diario",
                    "d15.capitalizar_intereses",
                    "d15.generar_mora_y_debitar_cuotas_vencidas",
                    "d16.actualizar_version_y_migrar_la_base"));
                await AutenticarAsync(comp);
                Assert.DoesNotContain(comp.ModeloPrincipal.Pantallas, p => p is PantallaOperacionTecnicaViewModel);
            }
        });

    [Fact]
    public Task RecorridoCompleto_NueveOperacionesTecnicasD15YD16ConConfirmacion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var transporte = new TransporteTecnicoCompleto();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);

            var op = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaOperacionTecnicaViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(op);

            Task ConfirmarAsync() =>
                comp.ModeloPrincipal.ConfirmacionCreditoActiva!.ConfirmarOperacionCommand.ExecuteAsync(null);

            var id = Guid.CreateVersion7().ToString("D");

            await op.ConsultarSellosCommand.ExecuteAsync(null);
            op.SelloFecha = "2026-12-01";
            op.SolicitarSelladoCommand.Execute(null);
            await ConfirmarAsync();

            op.DevengoFecha = "2026-12-01";
            op.SolicitarDevengoCommand.Execute(null);
            await ConfirmarAsync();

            op.CapitalizacionFecha = "2026-12-31";
            op.SolicitarCapitalizacionCommand.Execute(null);
            await ConfirmarAsync();

            op.MoraFechaCorte = "2026-12-01";
            op.CreditosDebitoAutorizadoTexto = id;
            op.SolicitarMoraYDebitoCommand.Execute(null);
            await ConfirmarAsync();

            op.InactivasFechaCorte = "2026-12-01";
            op.SolicitarCuentasInactivasCommand.Execute(null);
            await ConfirmarAsync();

            op.GrupoFechaCorte = "2026-12-31";
            op.ActivosTotalesTexto = "150000.00";
            op.SolicitarReclasificacionGrupoCommand.Execute(null);
            await ConfirmarAsync();

            op.ReglasFechaCorte = "2026-12-31";
            op.ValoresMedidosTexto = "REG_CAP=12";
            op.SolicitarEvaluacionReglasCommand.Execute(null);
            await ConfirmarAsync();

            op.VersionObjetivoTexto = "4";
            op.SolicitarMigracionCommand.Execute(null);
            await ConfirmarAsync();

            string[] rpcEsperados =
            [
                "ConsultarSellosBitacora",
                "SellarBitacora",
                "DevengarInteresDiario",
                "CapitalizarIntereses",
                "GenerarMoraYDebitarCuotas",
                "MarcarCuentasInactivas",
                "ReclasificarGrupoDeLaCaja",
                "EvaluarReglasDeCumplimiento",
                "ActualizarVersionYMigrarBase",
            ];

            foreach (var rpc in rpcEsperados)
            {
                Assert.Contains(rpc, transporte.Metodos);
            }
        });

    [Fact]
    public Task ModalConfirmacion_BloqueaCarcasaAntesDeMigrarBase() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var comp = new Composicion(new TransporteTecnicoCompleto());
            await AutenticarAsync(comp);

            var ventana = comp.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var op = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaOperacionTecnicaViewModel>());
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(op);
                Dispatcher.UIThread.RunJobs();

                op.VersionObjetivoTexto = "4";
                op.SolicitarMigracionCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                var modal = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("ModalConfirmarOperacionCredito"));
                var barraSuperior = Assert.Single(ventana.GetLogicalDescendants().OfType<BarraSuperior>());
                var barraLateral = Assert.Single(ventana.GetVisualDescendants().OfType<Control>(), c => c.Name == "BarraLateralPrincipal");
                Assert.True(modal.IsVisible);
                Assert.False(barraSuperior.IsEffectivelyEnabled);
                Assert.False(barraLateral.IsEffectivelyEnabled);

                comp.ModeloPrincipal.ConfirmacionCreditoActiva!.CancelarConfirmacionCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modal.IsVisible);
                Assert.True(barraSuperior.IsEffectivelyEnabled);
                Assert.True(barraLateral.IsEffectivelyEnabled);
            }
            finally
            {
                ventana.Close();
            }
        });

    private static async Task AutenticarAsync(Composicion comp)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(comp.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "admin.tecnico";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(comp.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    private sealed class TransporteAcceso(string[] roles, params string[] permisos) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var resp = ContratosGrpcPrueba.Crear(
                "D13.IniciarSesionRespuesta",
                ("exito", true),
                ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                ("usuario_id", Guid.CreateVersion7().ToString("D")),
                ("nombre_usuario", "admin.tecnico"),
                ("token_sesion", "token-tecnico"));
            ContratosGrpcPrueba.AgregarTextos(resp, "roles", roles);
            ContratosGrpcPrueba.AgregarTextos(resp, "permisos", permisos);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(resp));
        }
    }

    private sealed class TransporteTecnicoCompleto : HttpMessageHandler
    {
        public List<string> Metodos { get; } = [];
        private string Id { get; } = Guid.CreateVersion7().ToString("D");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var metodo = request.RequestUri!.AbsolutePath.Split('/')[^1];
            Metodos.Add(metodo);

            if (metodo == "IniciarSesion")
            {
                var sesion = ContratosGrpcPrueba.Crear(
                    "D13.IniciarSesionRespuesta",
                    ("exito", true),
                    ("sesion_usuario_id", Id),
                    ("usuario_id", Id),
                    ("nombre_usuario", "admin.tecnico"),
                    ("token_sesion", "token-tecnico"));
                ContratosGrpcPrueba.AgregarTextos(sesion, "roles", "ADMINISTRADOR_SISTEMA");
                ContratosGrpcPrueba.AgregarTextos(
                    sesion,
                    "permisos",
                    "d15.sellar_bitacora",
                    "d15.marcar_cuentas_inactivas",
                    "d15.reclasificar_grupo_de_la_caja",
                    "d15.evaluar_reglas_de_cumplimiento",
                    "d15.devengar_interes_diario",
                    "d15.capitalizar_intereses",
                    "d15.generar_mora_y_debitar_cuotas_vencidas",
                    "d16.actualizar_version_y_migrar_la_base");
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(sesion));
            }

            IMessage respuesta = metodo switch
            {
                "ConsultarSellosBitacora" => CrearSellos(),
                "SellarBitacora" => ContratosGrpcPrueba.Crear(
                    "D15.SellarBitacoraRespuesta",
                    ("exito", true),
                    ("sello", ContratosGrpcPrueba.Crear(
                        "D15.SelloBitacoraDatos",
                        ("sello_id", Id),
                        ("fecha", "2026-12-01"),
                        ("evento_desde", 1L),
                        ("evento_hasta", 50L),
                        ("cantidad_eventos", 50),
                        ("hash_raiz", "abc123")))),
                "DevengarInteresDiario" => ContratosGrpcPrueba.Crear(
                    "D15.DevengarInteresDiarioRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "D15.DevengarInteresDiarioDatos",
                        ("fecha", "2026-12-01"),
                        ("cuentas_evaluadas", 10),
                        ("devengos_registrados", 10)))),
                "CapitalizarIntereses" => ContratosGrpcPrueba.Crear(
                    "D15.CapitalizarInteresesRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "D15.CapitalizarInteresesDatos",
                        ("periodo", "2026-12"),
                        ("fecha_cierre_mes", "2026-12-31"),
                        ("cuentas_capitalizadas", 10),
                        ("total_interes_capitalizado_centavos", 2500L)))),
                "GenerarMoraYDebitarCuotas" => ContratosGrpcPrueba.Crear(
                    "D15.GenerarMoraYDebitarCuotasRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "D15.GenerarMoraYDebitarCuotasDatos",
                        ("fecha_corte", "2026-12-01"),
                        ("cuotas_vencidas_procesadas", 2),
                        ("mora_generada_delta_centavos", 300L),
                        ("cuotas_debitadas", 1),
                        ("total_debitado_centavos", 5000L)))),
                "MarcarCuentasInactivas" => ContratosGrpcPrueba.Crear(
                    "D15.MarcarCuentasInactivasRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "D15.MarcarCuentasInactivasDatos",
                        ("fecha_corte", "2026-12-01"),
                        ("meses_inactividad_vigentes", 12),
                        ("cuentas_evaluadas", 10),
                        ("cuentas_inactivadas", 1)))),
                "ReclasificarGrupoDeLaCaja" => ContratosGrpcPrueba.Crear(
                    "D15.ReclasificarGrupoDeLaCajaRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "D15.ReclasificacionGrupoDatos",
                        ("fecha_corte", "2026-12-31"),
                        ("codigo_grupo", "G1"),
                        ("activos_totales_centavos", 15_000_000L),
                        ("tope_activos_vigente_centavos", 100_000_000L)))),
                "EvaluarReglasDeCumplimiento" => CrearEvaluaciones(),
                "ActualizarVersionYMigrarBase" => ContratosGrpcPrueba.Crear(
                    "D16.ActualizarVersionYMigrarBaseRespuesta",
                    ("exito", true),
                    ("version_anterior", 4),
                    ("version_aplicada", 4),
                    ("migracion_ejecutada", false),
                    ("cadena_bitacora_integra", true)),
                _ => throw new InvalidOperationException($"Método inesperado: {metodo}"),
            };

            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
        }

        private IMessage CrearSellos()
        {
            var resp = ContratosGrpcPrueba.Crear("D15.ConsultarSellosBitacoraRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "sellos", ContratosGrpcPrueba.Crear(
                "D15.SelloBitacoraDatos",
                ("sello_id", Id),
                ("fecha", "2026-12-01"),
                ("evento_desde", 1L),
                ("evento_hasta", 50L),
                ("cantidad_eventos", 50),
                ("hash_raiz", "abc123")));
            return resp;
        }

        private IMessage CrearEvaluaciones()
        {
            var resultado = ContratosGrpcPrueba.Crear(
                "D15.EvaluarReglasDeCumplimientoDatos",
                ("fecha_corte", "2026-12-31"),
                ("reglas_evaluadas", 1),
                ("reglas_cumplidas", 1));
            ContratosGrpcPrueba.Agregar(resultado, "detalle", ContratosGrpcPrueba.Crear(
                "D15.EvaluacionReglaResultadoDatos",
                ("evaluacion_id", Id),
                ("regla_id", Id),
                ("codigo_regla", "REG_CAP"),
                ("valor_medido", 12L),
                ("valor_limite", 10L),
                ("resultado", "CUMPLE")));
            return ContratosGrpcPrueba.Crear("D15.EvaluarReglasDeCumplimientoRespuesta", ("exito", true), ("resultado", resultado));
        }
    }
}
