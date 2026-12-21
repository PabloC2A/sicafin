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

namespace SICAFIN.Pruebas.ProcesosProgramados;

[Trait("Categoria", "Escritorio")]
public sealed class OperacionTecnicaEscritorioPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task SellosPobladosMantienenElListadoEnTresAnchos(int ancho) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteTecnicoCompleto();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);
            var op = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaSelladoYMigracionBaseViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(op);
            await op.ConsultarSellosCommand.ExecuteAsync(null);
            var vista = new PantallaSelladoYMigracionBase { DataContext = op };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                var tabla = Assert.Single(vista.GetVisualDescendants()
                    .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>(), elemento => elemento.IsEffectivelyVisible);
                Assert.InRange(tabla.Bounds.Width, 1, ancho);
                Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>().Single().Items);
                Assert.Contains(vista.GetVisualDescendants().OfType<SICAFIN.Escritorio.Controles.Tarjetas.TarjetaKpi>(), kpi => kpi.Valor == "1");
                Assert.Contains(vista.GetVisualDescendants().OfType<SICAFIN.Escritorio.Controles.Tarjetas.TarjetaKpi>(), kpi => kpi.Valor == "01/12/2026");
                Assert.Contains(tabla.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "ACCIONES");
                var detalle = Assert.Single(tabla.GetVisualDescendants().OfType<Button>(),
                    boton => Avalonia.Automation.AutomationProperties.GetName(boton) == "Ver detalle del sello");
                Assert.Contains("boton-accion-fila", detalle.Classes);
                Assert.Equal("Ver detalle del sello", ToolTip.GetTip(detalle));
                detalle.Command!.Execute(detalle.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(vista.GetVisualDescendants().OfType<SelectableTextBlock>(),
                    texto => texto.IsEffectivelyVisible && texto.Text == "abc123");
            }, ancho, 900);
        });

    [Fact]
    public Task RecargarSellosSinCoincidenciasLimpiaSeleccionYHash() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteTecnicoCompleto();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);
            var op = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaSelladoYMigracionBaseViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(op);
            await op.ConsultarSellosCommand.ExecuteAsync(null);
            op.VerDetalleSelloCommand.Execute(Assert.Single(op.TablaSellos.Paginador.Elementos));
            Assert.Equal("abc123", op.HashSelloSeleccionado);

            transporte.SinSellos = true;
            await op.ConsultarSellosCommand.ExecuteAsync(null);

            Assert.Null(op.TablaSellos.Seleccionada);
            Assert.Empty(op.HashSelloSeleccionado);
            Assert.Equal("0", op.CantidadSellosVisible);
        });

    [Fact]
    public Task AdministradorNoAuditorConPermiso_VeOperacionTecnicaConCapacidadesAsignadas() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var compAdmin = new Composicion(new TransporteAcceso(
                ["ADMINISTRADOR_SISTEMA"],
                "d15.sellar_bitacora",
                "d16.actualizar_version_y_migrar_la_base"));

            await AutenticarAsync(compAdmin);

            var op = Assert.Single(compAdmin.ModeloPrincipal.Pantallas.OfType<PantallaSelladoYMigracionBaseViewModel>());
            Assert.DoesNotContain(compAdmin.ModeloPrincipal.Pantallas, p => p is PantallaProcesosFinancierosViewModel or PantallaCuentasGrupoYCumplimientoViewModel);
            Assert.True(op.PuedeSellarBitacora);
            Assert.True(op.PuedeMigrarBase);
            Assert.False(op.PuedeMarcarInactivas);
            Assert.False(op.PuedeReclasificarGrupo);
            Assert.False(op.PuedeEvaluarReglas);
            Assert.False(op.PuedeDevengarInteres);
            Assert.False(op.PuedeCapitalizarIntereses);
            Assert.False(op.PuedeGenerarMora);
        });

    [Theory]
    [InlineData("AUDITOR")]
    [InlineData("CAJERO")]
    [InlineData("SECRETARIO")]
    [InlineData("CONTADOR")]
    [InlineData("OFICIAL_CUMPLIMIENTO")]
    [InlineData("REPRESENTANTE_LEGAL")]
    [InlineData("ADMINISTRADOR_SISTEMA", "AUDITOR")]
    public Task PerfilesExcluidos_NoVenOperacionTecnica(params string[] roles) =>
        SesionAvalonia.EjecutarAsync(async () =>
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
        });

    [Fact]
    public Task RecorridoCompleto_NueveOperacionesProgramadasYTecnicasConConfirmacion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var transporte = new TransporteTecnicoCompleto();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);

            var sellado = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaSelladoYMigracionBaseViewModel>());
            var financieros = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaProcesosFinancierosViewModel>());
            var cumplimiento = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaCuentasGrupoYCumplimientoViewModel>());

            Task ConfirmarAsync() =>
                comp.ModeloPrincipal.ConfirmacionCreditoActiva!.ConfirmarOperacionCommand.ExecuteAsync(null);

            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(sellado);
            await sellado.ConsultarSellosCommand.ExecuteAsync(null);
            sellado.SelloFecha = "2026-12-01";
            sellado.SolicitarSelladoCommand.Execute(null);
            await ConfirmarAsync();

            sellado.VersionObjetivoTexto = "4";
            sellado.SolicitarMigracionCommand.Execute(null);
            await ConfirmarAsync();
            Assert.Single(sellado.TablaEjecucionesMigracion.Paginador.Elementos);

            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(financieros);
            financieros.DevengoFecha = "2026-12-01";
            financieros.SolicitarDevengoCommand.Execute(null);
            await ConfirmarAsync();

            financieros.CapitalizacionFecha = "2026-12-31";
            financieros.SolicitarCapitalizacionCommand.Execute(null);
            await ConfirmarAsync();

            financieros.MoraFechaCorte = "2026-12-01";
            financieros.SolicitarMoraYDebitoCommand.Execute(null);
            await ConfirmarAsync();
            Assert.Equal(3, financieros.TablaEjecucionesFinancieras.Paginador.TotalRegistros);
            Assert.Equal("3", financieros.CantidadProcesosFinancierosVisible);
            Assert.Equal("Mora y débitos", financieros.UltimoProcesoFinancieroVisible);

            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(cumplimiento);
            cumplimiento.InactivasFechaCorte = "2026-12-01";
            cumplimiento.SolicitarCuentasInactivasCommand.Execute(null);
            await ConfirmarAsync();

            cumplimiento.GrupoFechaCorte = "2026-12-31";
            cumplimiento.ActivosTotalesTexto = "150000.00";
            cumplimiento.SolicitarReclasificacionGrupoCommand.Execute(null);
            await ConfirmarAsync();

            cumplimiento.ReglasFechaCorte = "2026-12-31";
            cumplimiento.ValoresMedidosTexto = "REG_CAP=12";
            cumplimiento.SolicitarEvaluacionReglasCommand.Execute(null);
            await ConfirmarAsync();
            Assert.Equal(3, cumplimiento.TablaEjecucionesCumplimiento.Paginador.TotalRegistros);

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
    public Task CambiarAsientoDuranteConfirmacionNoReclasifica() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteTecnicoCompleto();
            using var comp = new Composicion(transporte);
            await AutenticarAsync(comp);
            var op = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaCuentasGrupoYCumplimientoViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(op);
            op.GrupoFechaCorte = "2026-12-31";
            op.AsientoCierreId = Guid.CreateVersion7().ToString("D");
            op.SolicitarReclasificacionGrupoCommand.Execute(null);
            Assert.NotNull(comp.ModeloPrincipal.ConfirmacionCreditoActiva);

            op.AsientoCierreId = string.Empty;
            await comp.ModeloPrincipal.ConfirmacionCreditoActiva!.ConfirmarOperacionCommand.ExecuteAsync(null);

            Assert.DoesNotContain("ReclasificarGrupoDeLaCaja", transporte.Metodos);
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

                var op = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaSelladoYMigracionBaseViewModel>());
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
                "ControlAcceso.IniciarSesionRespuesta",
                ("exito", true),
                ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                ("usuario_id", Guid.CreateVersion7().ToString("D")),
                ("nombre_usuario", "admin.tecnico"),
                ("token_sesion", "token-tecnico"));
            ContratosGrpcPrueba.AgregarTextos(resp, "roles", roles);
            ContratosGrpcPrueba.AgregarTextos(resp, "permisos", permisos);
            ContratosGrpcPrueba.AplicarCapacidades(resp);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(resp));
        }
    }

    private sealed class TransporteTecnicoCompleto : HttpMessageHandler
    {
        public List<string> Metodos { get; } = [];
        public bool SinSellos { get; set; }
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
                ContratosGrpcPrueba.AplicarCapacidades(sesion);
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(sesion));
            }

            IMessage respuesta = metodo switch
            {
                "ConsultarSellosBitacora" => CrearSellos(),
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
                "DevengarInteresDiario" => ContratosGrpcPrueba.Crear(
                    "ProcesosProgramados.DevengarInteresDiarioRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "ProcesosProgramados.DevengarInteresDiarioDatos",
                        ("fecha", "2026-12-01"),
                        ("cuentas_evaluadas", 10),
                        ("devengos_registrados", 10)))),
                "CapitalizarIntereses" => ContratosGrpcPrueba.Crear(
                    "ProcesosProgramados.CapitalizarInteresesRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "ProcesosProgramados.CapitalizarInteresesDatos",
                        ("periodo", "2026-12"),
                        ("fecha_cierre_mes", "2026-12-31"),
                        ("cuentas_capitalizadas", 10),
                        ("total_interes_capitalizado_centavos", 2500L)))),
                "GenerarMoraYDebitarCuotas" => ContratosGrpcPrueba.Crear(
                    "ProcesosProgramados.GenerarMoraYDebitarCuotasRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "ProcesosProgramados.GenerarMoraYDebitarCuotasDatos",
                        ("fecha_corte", "2026-12-01"),
                        ("cuotas_vencidas_procesadas", 2),
                        ("mora_generada_delta_centavos", 300L),
                        ("cuotas_debitadas", 1),
                        ("total_debitado_centavos", 5000L)))),
                "MarcarCuentasInactivas" => ContratosGrpcPrueba.Crear(
                    "ProcesosProgramados.MarcarCuentasInactivasRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "ProcesosProgramados.MarcarCuentasInactivasDatos",
                        ("fecha_corte", "2026-12-01"),
                        ("meses_inactividad_vigentes", 12),
                        ("cuentas_evaluadas", 10),
                        ("cuentas_inactivadas", 1)))),
                "ReclasificarGrupoDeLaCaja" => ContratosGrpcPrueba.Crear(
                    "ProcesosProgramados.ReclasificarGrupoDeLaCajaRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "ProcesosProgramados.ReclasificacionGrupoDatos",
                        ("fecha_corte", "2026-12-31"),
                        ("codigo_grupo", "G1"),
                        ("activos_totales_centavos", 15_000_000L),
                        ("tope_activos_vigente_centavos", 100_000_000L)))),
                "EvaluarReglasDeCumplimiento" => CrearEvaluaciones(),
                "ActualizarVersionYMigrarBase" => ContratosGrpcPrueba.Crear(
                    "OperacionTecnica.ActualizarVersionYMigrarBaseRespuesta",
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
            var resp = ContratosGrpcPrueba.Crear("ProcesosProgramados.ConsultarSellosBitacoraRespuesta", ("exito", true));
            if (SinSellos)
            {
                return resp;
            }

            ContratosGrpcPrueba.Agregar(resp, "sellos", ContratosGrpcPrueba.Crear(
                "ProcesosProgramados.SelloBitacoraDatos",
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
                "ProcesosProgramados.EvaluarReglasDeCumplimientoDatos",
                ("fecha_corte", "2026-12-31"),
                ("reglas_evaluadas", 1),
                ("reglas_cumplidas", 1));
            ContratosGrpcPrueba.Agregar(resultado, "detalle", ContratosGrpcPrueba.Crear(
                "ProcesosProgramados.EvaluacionReglaResultadoDatos",
                ("evaluacion_id", Id),
                ("regla_id", Id),
                ("codigo_regla", "REG_CAP"),
                ("valor_medido", 12L),
                ("valor_limite", 10L),
                ("resultado", "CUMPLE")));
            return ContratosGrpcPrueba.Crear("ProcesosProgramados.EvaluarReglasDeCumplimientoRespuesta", ("exito", true), ("resultado", resultado));
        }
    }
}
