using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;
using static SICAFIN.Pruebas.Comun.MenuFluentPrueba;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Categoria", "Escritorio")]
public sealed class CumplimientoPrivacidadAuditoriaYConfigEscritorioPruebas
{
    private static readonly Type[] TiposCumplimientoYConfiguracion =
    [
        typeof(PantallaDignatariosYRequisitosViewModel),
        typeof(PantallaMultasSociosViewModel),
        typeof(PantallaDebidaDiligenciaYLicitudViewModel),
        typeof(PantallaAlertasLavadoViewModel),
        typeof(PantallaReportesRosViewModel),
        typeof(PantallaReportesResuViewModel),
        typeof(PantallaOficialYPlanPrevencionViewModel),
        typeof(PantallaDerechosTitularViewModel),
        typeof(PantallaIncidentesSeguridadViewModel),
        typeof(PantallaAuditoriasYHallazgosViewModel),
        typeof(PantallaPlanesAccionAuditoriaViewModel),
        typeof(PantallaIntegridadAuditoriaViewModel),
        typeof(PantallaRevisionCarteraAuditoriaViewModel),
        typeof(PantallaProductosCreditoViewModel),
        typeof(PantallaCanalesPagoViewModel),
        typeof(PantallaManualCreditoViewModel),
        typeof(PantallaParametrosInstitucionalesViewModel),
        typeof(PantallaParametrosNormativosViewModel),
        typeof(PantallaTasasAlivioRequisitosViewModel),
        typeof(PantallaCalendarioFeriadosViewModel),
        typeof(PantallaPoliticasRiesgoViewModel),
        typeof(PantallaNormasYAlertasViewModel),
        typeof(PantallaDivisionTerritorialViewModel),
    ];

    [Fact]
    public Task SeparacionRoles_SecretarioOficialAdminRepresentanteAuditorYCajeroRespetanPermisos() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using (var compSecretario = new Composicion(new TransporteAcceso(
                ["SECRETARIO"],
                "d4.posesionar_dignatario",
                "d4.verificar_requisitos_del_cargo",
                "d4.multar_socio")))
            {
                await AutenticarAsync(compSecretario);
                var pantallas = compSecretario.ModeloPrincipal.Pantallas;
                Assert.Contains(pantallas, p => p is PantallaDignatariosYRequisitosViewModel);
                Assert.Contains(pantallas, p => p is PantallaMultasSociosViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaDebidaDiligenciaYLicitudViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaDerechosTitularViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaAuditoriasYHallazgosViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaProductosCreditoViewModel);
            }

            using (var compOficial = new Composicion(new TransporteAcceso(
                ["OFICIAL_CUMPLIMIENTO"],
                "d11.aplicar_debida_diligencia",
                "d11.analizar_alerta",
                "d11.generar_ros_y_registrar_su_envio_manual",
                "d11.generar_resu_y_registrar_su_envio_manual",
                "d11.planificar_y_capacitar_en_prevencion")))
            {
                await AutenticarAsync(compOficial);
                var pantallas = compOficial.ModeloPrincipal.Pantallas;
                Assert.Contains(pantallas, p => p is PantallaDebidaDiligenciaYLicitudViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.Contains(pantallas, p => p is PantallaAlertasLavadoViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.Contains(pantallas, p => p is PantallaReportesRosViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.Contains(pantallas, p => p is PantallaReportesResuViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.Contains(pantallas, p => p is PantallaOficialYPlanPrevencionViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.DoesNotContain(pantallas, p => p is PantallaAuditoriasYHallazgosViewModel);
            }

            using (var compAdmin = new Composicion(new TransporteAcceso(
                ["ADMINISTRADOR_SISTEMA"],
                "d13.atender_derechos_del_titular",
                "d13.gestionar_incidente_de_seguridad",
                "d13.mantener_division_territorial_y_tipos_de_relacion")))
            {
                await AutenticarAsync(compAdmin);
                var pantallas = compAdmin.ModeloPrincipal.Pantallas;
                Assert.Contains(pantallas, p => p is PantallaDerechosTitularViewModel);
                Assert.Contains(pantallas, p => p is PantallaIncidentesSeguridadViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.Contains(pantallas, p => p is PantallaDivisionTerritorialViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaAuditoriasYHallazgosViewModel);
            }

            using (var compRep = new Composicion(new TransporteAcceso(
                ["REPRESENTANTE_LEGAL"],
                "d12.definir_producto_de_credito",
                "d12.configurar_canales_de_pago",
                "d12.mantener_manual_de_credito",
                "d12.versionar_parametro_normativo",
                "d12.fijar_politicas_de_riesgo_y_cumplimiento",
                "d12.registrar_norma_y_obligaciones",
                "d12.atender_alertas_de_cumplimiento")))
            {
                await AutenticarAsync(compRep);
                var pantallas = compRep.ModeloPrincipal.Pantallas;
                Assert.Contains(pantallas, p => p is PantallaProductosCreditoViewModel);
                Assert.Contains(pantallas, p => p is PantallaCanalesPagoViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.Contains(pantallas, p => p is PantallaManualCreditoViewModel);
                Assert.Contains(pantallas, p => p is PantallaParametrosInstitucionalesViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.Contains(pantallas, p => p is PantallaParametrosNormativosViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.Contains(pantallas, p => p is PantallaTasasAlivioRequisitosViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.Contains(pantallas, p => p is PantallaCalendarioFeriadosViewModel { SoloLectura: false, PuedeEscribir: true });
                Assert.Contains(pantallas, p => p is PantallaPoliticasRiesgoViewModel);
                Assert.Contains(pantallas, p => p is PantallaNormasYAlertasViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaAuditoriasYHallazgosViewModel);
            }

            using (var compAuditor = new Composicion(new TransporteAcceso(
                ["AUDITOR"],
                "d11.analizar_alerta",
                "d11.generar_ros_y_registrar_su_envio_manual",
                "d11.generar_resu_y_registrar_su_envio_manual",
                "d11.planificar_y_capacitar_en_prevencion",
                "d13.gestionar_incidente_de_seguridad",
                "d12.configurar_canales_de_pago",
                "d12.versionar_parametro_normativo",
                "d14.seguir_plan_de_accion",
                "d14.verificar_bitacora_y_documentos",
                "d14.revisar_cartera")))
            {
                await AutenticarAsync(compAuditor);
                var pantallas = compAuditor.ModeloPrincipal.Pantallas;
                Assert.Contains(pantallas, p => p is PantallaAuditoriasYHallazgosViewModel);
                Assert.Contains(pantallas, p => p is PantallaPlanesAccionAuditoriaViewModel);
                Assert.Contains(pantallas, p => p is PantallaIntegridadAuditoriaViewModel);
                Assert.Contains(pantallas, p => p is PantallaRevisionCarteraAuditoriaViewModel);

                Assert.Contains(pantallas, p => p is PantallaAlertasLavadoViewModel { SoloLectura: true, PuedeEscribir: false });
                Assert.Contains(pantallas, p => p is PantallaReportesRosViewModel { SoloLectura: true, PuedeEscribir: false });
                Assert.Contains(pantallas, p => p is PantallaReportesResuViewModel { SoloLectura: true, PuedeEscribir: false });
                Assert.Contains(pantallas, p => p is PantallaOficialYPlanPrevencionViewModel { SoloLectura: true, PuedeEscribir: false });
                Assert.Contains(pantallas, p => p is PantallaIncidentesSeguridadViewModel { SoloLectura: true, PuedeEscribir: false });
                Assert.Contains(pantallas, p => p is PantallaCanalesPagoViewModel { SoloLectura: true, PuedeEscribir: false });
                Assert.Contains(pantallas, p => p is PantallaParametrosInstitucionalesViewModel { SoloLectura: true, PuedeEscribir: false });
                Assert.Contains(pantallas, p => p is PantallaParametrosNormativosViewModel { SoloLectura: true, PuedeEscribir: false });
                Assert.Contains(pantallas, p => p is PantallaTasasAlivioRequisitosViewModel { SoloLectura: true, PuedeEscribir: false });
                Assert.Contains(pantallas, p => p is PantallaCalendarioFeriadosViewModel { SoloLectura: true, PuedeEscribir: false });

                Assert.DoesNotContain(pantallas, p => p is PantallaDignatariosYRequisitosViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaMultasSociosViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaDebidaDiligenciaYLicitudViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaDerechosTitularViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaProductosCreditoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaManualCreditoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaPoliticasRiesgoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaNormasYAlertasViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaDivisionTerritorialViewModel);
            }

            using (var compAuditorMixto = new Composicion(new TransporteAcceso(
                ["AUDITOR", "CAJERO"],
                "d14.seguir_plan_de_accion",
                "d14.verificar_bitacora_y_documentos",
                "d14.revisar_cartera")))
            {
                await AutenticarAsync(compAuditorMixto);
                var pantallas = compAuditorMixto.ModeloPrincipal.Pantallas;
                Assert.DoesNotContain(pantallas, p => p is PantallaAuditoriasYHallazgosViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaPlanesAccionAuditoriaViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaIntegridadAuditoriaViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaRevisionCarteraAuditoriaViewModel);
            }

            using (var compCajero = new Composicion(new TransporteAcceso(["CAJERO"], "d1.depositar_ahorro")))
            {
                await AutenticarAsync(compCajero);
                Assert.DoesNotContain(compCajero.ModeloPrincipal.Pantallas, p => TiposCumplimientoYConfiguracion.Contains(p.GetType()));
            }
        });

    [Fact]
    public Task RecorridoCompleto_SetentaYTresOperacionesCumplimientoPrivacidadAuditoriaYConfig() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var metodos = new List<string>();
            var id = Guid.CreateVersion7().ToString("D");
            var archivoGuardado = false;

            static void ConectarArchivo(PantallaOperativaViewModel vm, Action alGuardar) =>
                vm.ConectarArchivos(
                    async (cargar, ct) =>
                    {
                        await using var ms = new MemoryStream("respaldo-sintetico"u8.ToArray());
                        await cargar("respaldo.pdf", ms, ct);
                    },
                    (_, _, _) =>
                    {
                        alGuardar();
                        return Task.FromResult(true);
                    });

            using (var comp = new Composicion(new TransporteCumplimientoYConfiguracion(soloAuditor: false, metodos)))
            {
                await AutenticarAsync(comp);

                Task ConfirmarAsync() =>
                    comp.ModeloPrincipal.ConfirmacionCreditoActiva!.ConfirmarOperacionCommand.ExecuteAsync(null);

                // 1. D4 Dignatarios y requisitos (4 RPCs)
                var dig = Pant<PantallaDignatariosYRequisitosViewModel>(comp);
                ConectarArchivo(dig, () => { });
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(dig);
                dig.DignatarioConsultaId = id;
                await dig.ConsultarRequisitosCommand.ExecuteAsync(null);
                dig.VerifDignatarioId = id;
                dig.RequisitoId = id;
                dig.Clasificacion = dig.Clasificaciones[1];
                dig.PoliticaRetencionId = id;
                await dig.ElegirRespaldoCommand.ExecuteAsync(null);
                await dig.VerificarRequisitoCommand.ExecuteAsync(null);
                dig.OrganoId = id;
                dig.SocioId = id;
                dig.Cargo = dig.Cargos[0];
                dig.Calidad = dig.Calidades[0];
                dig.FechaPosesion = "2026-01-15";
                await dig.PosesionarCommand.ExecuteAsync(null);
                dig.CeseOrganoId = id;
                dig.CeseDignatarioId = id;
                dig.FechaCese = "2026-02-01";
                dig.Motivo = dig.Motivos[0];
                dig.SolicitarCeseCommand.Execute(null);
                await ConfirmarAsync();

                // 2. D4 Multas a socios (1 RPC)
                var multas = Pant<PantallaMultasSociosViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(multas);
                multas.SesionId = id;
                multas.ConceptoId = id;
                multas.SociosIdsTexto = id;
                multas.Causal = multas.Causales[0];
                multas.MontoBaseTexto = "15.00";
                multas.SolicitarMultaCommand.Execute(null);
                await ConfirmarAsync();

                // 3. D11 Debida diligencia y licitud (4 RPCs)
                var dd = Pant<PantallaDebidaDiligenciaYLicitudViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(dd);
                dd.PersonaId = id;
                dd.RolContraparte = dd.RolesContraparte[0];
                dd.TipoDiligencia = dd.TiposDiligencia[0];
                await dd.IniciarDiligenciaCommand.ExecuteAsync(null);
                dd.CiudadInicio = "Quito";
                dd.FechaInicio = "2026-01-15";
                dd.IngresoMensualTexto = "1200.00";
                dd.ActivosTexto = "5000.00";
                dd.PasivosTexto = "1000.00";
                dd.PatrimonioTexto = "4000.00";
                await dd.RegistrarConozcaCommand.ExecuteAsync(null);
                dd.EvalSocioId = id;
                dd.EvalMontoTexto = "3500.00";
                await dd.EvaluarControlEfectivoCommand.ExecuteAsync(null);
                dd.LicitudTransaccionId = id;
                dd.LicitudContraparteId = id;
                dd.FormaLicitud = dd.FormasLicitud[0];
                dd.LicitudOrigenFondos = "Ahorro personal";
                await dd.RegistrarFormularioLicitudCommand.ExecuteAsync(null);

                // 4. D11 Alertas de lavado (3 RPCs)
                var alertasLavado = Pant<PantallaAlertasLavadoViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(alertasLavado);
                await alertasLavado.ConsultarAlertasCommand.ExecuteAsync(null);
                alertasLavado.AlertaLavadoId = id;
                alertasLavado.Analisis = "Análisis de movimientos en efectivo";
                await alertasLavado.RevisarAlertaCommand.ExecuteAsync(null);
                alertasLavado.DecisionCierre = alertasLavado.Decisiones[3];
                alertasLavado.SolicitarCierreCommand.Execute(null);
                await ConfirmarAsync();

                // 5. D11 Reportes ROS (3 RPCs)
                var ros = Pant<PantallaReportesRosViewModel>(comp);
                ConectarArchivo(ros, () => archivoGuardado = true);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(ros);
                await ros.ConsultarRosCommand.ExecuteAsync(null);
                ros.AlertaLavadoId = id;
                ros.MotivoManual = "Operación inusual";
                await ros.ReportarRosCommand.ExecuteAsync(null);
                await ros.GuardarExpedienteCommand.ExecuteAsync(null);
                ros.FechaEnvio = "2026-01-20";
                ros.NumeroUafe = "UAFE-ROS-2026";
                ros.SolicitarEnvioRosCommand.Execute(null);
                await ConfirmarAsync();

                // 6. D11 Reportes RESU (3 RPCs)
                var resu = Pant<PantallaReportesResuViewModel>(comp);
                ConectarArchivo(resu, () => { });
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(resu);
                await resu.ConsultarResuCommand.ExecuteAsync(null);
                resu.PeriodoContableId = id;
                await resu.GenerarResuCommand.ExecuteAsync(null);
                await resu.GuardarArchivoResuCommand.ExecuteAsync(null);
                resu.FechaEnvio = "2026-02-10";
                resu.AcuseRecibo = "ACUSE-RESU-01";
                resu.SolicitarEnvioResuCommand.Execute(null);
                await ConfirmarAsync();

                // 7. D11 Oficial y plan de prevención (4 RPCs)
                var oficial = Pant<PantallaOficialYPlanPrevencionViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(oficial);
                await oficial.ConsultarPlanesCommand.ExecuteAsync(null);
                oficial.ContraparteId = id;
                oficial.ResolucionDesignacionId = id;
                oficial.FechaCalificacion = "2026-01-10";
                await oficial.RegistrarOficialCommand.ExecuteAsync(null);
                oficial.AnioPlanTexto = "2026";
                oficial.ResolucionAprobacionId = id;
                await oficial.PlanificarPrevencionCommand.ExecuteAsync(null);
                oficial.CapPlanId = id;
                oficial.Tema = "Prevención PLA/FT";
                oficial.FechaCapacitacion = "2026-03-01";
                oficial.AsistentesTexto = $"{id}|SI";
                await oficial.CapacitarPrevencionCommand.ExecuteAsync(null);

                // 8. D13 Derechos del titular (4 RPCs)
                var derechos = Pant<PantallaDerechosTitularViewModel>(comp);
                ConectarArchivo(derechos, () => { });
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(derechos);
                await derechos.ListarSolicitudesCommand.ExecuteAsync(null);
                derechos.SocioId = id;
                derechos.Derecho = derechos.Derechos[4];
                await derechos.RegistrarSolicitudCommand.ExecuteAsync(null);
                derechos.RespSolicitudDerechoId = id;
                derechos.Resultado = derechos.Resultados[0];
                derechos.Motivo = "Entrega estructurada";
                derechos.SolicitarRespuestaCommand.Execute(null);
                await ConfirmarAsync();
                derechos.ExpSolicitudDerechoId = id;
                derechos.FormatoExportacion = derechos.FormatosPortabilidad[0];
                await derechos.ExportarPortabilidadCommand.ExecuteAsync(null);
                await ConfirmarAsync();
                await derechos.GuardarExportacionCommand.ExecuteAsync(null);

                // 9. D13 Incidentes de seguridad (6 RPCs)
                var incidentes = Pant<PantallaIncidentesSeguridadViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(incidentes);
                await incidentes.ListarIncidentesCommand.ExecuteAsync(null);
                incidentes.DetectadoUtc = "2026-01-15T10:00:00Z";
                incidentes.TipoIncidente = incidentes.TiposIncidente[0];
                incidentes.MedidasIniciales = "Bloqueo de credenciales";
                await incidentes.RegistrarIncidenteCommand.ExecuteAsync(null);
                incidentes.MedidasContencion = "Rotación de llaves";
                await incidentes.RegistrarContencionAsyncProxy();
                incidentes.JustificacionRiesgo = "Cifrado íntegro";
                await incidentes.MarcarRiesgoImprobableCommand.ExecuteAsync(null);
                incidentes.Destinatario = incidentes.Destinatarios[0];
                incidentes.FechaNotificacionUtc = "2026-01-16T09:00:00Z";
                await incidentes.NotificarIncidenteCommand.ExecuteAsync(null);
                incidentes.MedidasCorrectivasCierre = "Parche aplicado";
                incidentes.SolicitarCierreCommand.Execute(null);
                await ConfirmarAsync();

                // 14. D12 Productos de crédito (5 RPCs)
                var prod = Pant<PantallaProductosCreditoViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(prod);
                await prod.ConsultarProductosCommand.ExecuteAsync(null);
                prod.Codigo = "MICRO-01";
                prod.Nombre = "Microcrédito productivo";
                prod.SegmentoId = id;
                prod.TasaNominalTexto = "14.50";
                prod.MontoMinimoTexto = "100.00";
                prod.MontoMaximoTexto = "5000.00";
                prod.VigenteDesde = "2026-01-01";
                prod.ResolucionId = id;
                await prod.DefinirProductoCommand.ExecuteAsync(null);
                prod.GestionResolucionId = id;
                await prod.ActivarProductoCommand.ExecuteAsync(null);
                prod.SolicitarSuspensionCommand.Execute(null);
                await ConfirmarAsync();
                prod.SolicitarRetiroCommand.Execute(null);
                await ConfirmarAsync();

                // 15. D12 Canales de pago (3 RPCs)
                var canales = Pant<PantallaCanalesPagoViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(canales);
                await canales.ConsultarCanalesCommand.ExecuteAsync(null);
                canales.CodigoCanal = "VENTANILLA";
                canales.ProductoId = id;
                canales.ResolucionId = id;
                await canales.ConfigurarCanalCommand.ExecuteAsync(null);
                canales.SocioId = id;
                canales.AutorizacionArchivoId = id;
                canales.RemuneracionTexto = "1000.00";
                canales.DescuentoSolicitadoTexto = "200.00";
                await canales.ValidarRolPagosCommand.ExecuteAsync(null);

                // 16. D12 Manual de crédito (2 RPCs)
                var manual = Pant<PantallaManualCreditoViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(manual);
                await manual.ConsultarManualCommand.ExecuteAsync(null);
                manual.AbrirVersionarManualCommand.Execute(null);
                ConectarArchivo(manual, () => { });
                var resolucionManual = new SICAFIN.Escritorio.Servicios.OpcionResolucionOrganoCatalogo(id, "Resolución de prueba");
                manual.ResolucionesDisponibles.Add(resolucionManual);
                manual.ResolucionAprobacionSeleccionada = resolucionManual;
                manual.VigenteDesde = "2026-01-01";
                await manual.ElegirArchivoManualCommand.ExecuteAsync(null);
                await manual.VersionarManualCommand.ExecuteAsync(null);

                // 17. D12 Parámetros y feriados (9 RPCs)
                var param = Pant<PantallaParametrosNormativosViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(param);
                await param.ConsultarParametrosCommand.ExecuteAsync(null);
                param.CodigoParametro = "TOPE_EFECTIVO";
                param.ValorParametroTexto = "10000";
                param.UnidadParametro = "USD";
                param.VigenteDesdeParametro = "2026-01-01";
                param.ArticuloParametroId = id;
                await param.VersionarParametroCommand.ExecuteAsync(null);
                param.SegmentoId = id;
                param.TasaMaxTexto = "18.50";
                param.TasaMaxDesde = "2026-01-01";
                param.TasaMaxNormaId = id;
                await param.FijarTasaMaximaCommand.ExecuteAsync(null);
                param.AlivioNormaId = id;
                param.AlivioCodigoReporte = "ALIVIO-01";
                param.AlivioDesde = "2026-01-01";
                param.AlivioHasta = "2026-06-30";
                param.AlivioReportarHasta = "2026-07-15";
                await param.RegistrarMedidaAlivioCommand.ExecuteAsync(null);
                param.ReqGrupoId = id;
                param.ReqCargo = "VOCAL";
                param.ReqTexto = "Certificado";
                param.ReqDesde = "2026-01-01";
                param.ReqArticuloId = id;
                await param.VersionarRequisitoCargoCommand.ExecuteAsync(null);
                await param.ConsultarFeriadosCommand.ExecuteAsync(null);
                param.FeriadoFecha = "2026-08-10";
                param.FeriadoNombre = "Primer Grito";
                param.FeriadoDesde = "2026-01-01";
                await param.RegistrarFeriadoCommand.ExecuteAsync(null);
                await param.ConsultarFeriadosCommand.ExecuteAsync(null);
                param.TablaFeriados.Seleccionada = Assert.Single(param.TablaFeriados.Paginador.Elementos);
                param.FechaCierreAnterior = "2026-08-09";
                await param.CorregirFeriadoCommand.ExecuteAsync(null);
                param.BajaFeriadoHasta = "2026-12-31";
                param.SolicitarBajaFeriadoCommand.Execute(null);
                await ConfirmarAsync();

                // 18. D12 Políticas de riesgo (2 RPCs)
                var pol = Pant<PantallaPoliticasRiesgoViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(pol);
                await pol.ConsultarPoliticasCommand.ExecuteAsync(null);
                pol.ResolucionId = id;
                pol.BandaArticuloId = id;
                pol.BandaSegmentoId = id;
                pol.BandaCategoria = "A1";
                pol.BandaDesde = "2026-01-01";
                await pol.FijarPoliticaCommand.ExecuteAsync(null);

                // 19. D12 Normas y alertas de cumplimiento (6 RPCs)
                var normas = Pant<PantallaNormasYAlertasViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(normas);
                normas.FiltroNormaId = id;
                await normas.ConsultarNormasCommand.ExecuteAsync(null);
                normas.EnteId = id;
                normas.NumeroNorma = "SEPS-2026-01";
                normas.TituloNorma = "Norma de prueba";
                normas.FechaExpedicion = "2026-01-01";
                normas.VigenteDesde = "2026-01-01";
                await normas.RegistrarNormaCommand.ExecuteAsync(null);
                normas.DerogarArticuloId = id;
                normas.FechaDerogacion = "2026-06-01";
                normas.SolicitarDerogacionCommand.Execute(null);
                await ConfirmarAsync();
                await normas.ConsultarAlertasCommand.ExecuteAsync(null);
                normas.AlertaCumplimientoId = id;
                var responsable = new SICAFIN.Escritorio.Servicios.OpcionUsuarioCatalogo(id, "Responsable de prueba");
                normas.UsuariosDisponibles.Add(responsable);
                normas.ResponsableSeleccionado = responsable;
                normas.AccionCorrectiva = "Ajuste de límite";
                await normas.GestionarAlertaCommand.ExecuteAsync(null);
                normas.JustificacionCierre = "Umbral corregido";
                normas.SolicitarCierreAlertaCommand.Execute(null);
                await ConfirmarAsync();

                // 20. D13 División territorial (2 RPCs)
                var terr = Pant<PantallaDivisionTerritorialViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(terr);
                await terr.ListarCatalogosCommand.ExecuteAsync(null);
                terr.ProvinciaId = "17";
                terr.ProvinciaNombre = "Pichincha";
                await terr.GuardarElementoCommand.ExecuteAsync(null);
            }

            using (var compAud = new Composicion(new TransporteCumplimientoYConfiguracion(soloAuditor: true, metodos)))
            {
                await AutenticarAsync(compAud);

                Task ConfirmarAudAsync() =>
                    compAud.ModeloPrincipal.ConfirmacionCreditoActiva!.ConfirmarOperacionCommand.ExecuteAsync(null);

                // 10. D14 Auditorías y hallazgos (5 RPCs)
                var aud = Pant<PantallaAuditoriasYHallazgosViewModel>(compAud);
                compAud.ModeloPrincipal.AbrirPantallaCommand.Execute(aud);
                aud.AuditorPersonaId = id;
                aud.RegistroCalificacionSeps = "SEPS-AUD-01";
                await aud.RegistrarAuditorCommand.ExecuteAsync(null);
                aud.PeriodoDesde = "2026-01-01";
                aud.PeriodoHasta = "2026-06-30";
                await aud.AbrirAuditoriaCommand.ExecuteAsync(null);
                aud.ConsultaAuditoriaId = id;
                await aud.ConsultarAuditoriaCommand.ExecuteAsync(null);
                aud.HallazgoAuditoriaId = id;
                aud.HallazgoTitulo = "Control de arqueos";
                aud.HallazgoCondicion = "Diferencia documental";
                await aud.RegistrarHallazgoCommand.ExecuteAsync(null);
                aud.InformeAuditoriaId = id;
                aud.InformeOpinion = "Favorable con salvedades";
                aud.SolicitarInformeCommand.Execute(null);
                await ConfirmarAudAsync();

                // 11. D14 Planes de acción (3 RPCs)
                var planes = Pant<PantallaPlanesAccionAuditoriaViewModel>(compAud);
                compAud.ModeloPrincipal.AbrirPantallaCommand.Execute(planes);
                planes.HallazgoId = id;
                planes.AccionComprometida = "Implementar checklist";
                planes.ResponsableId = id;
                planes.FechaCompromiso = "2026-08-30";
                await planes.ComprometerPlanCommand.ExecuteAsync(null);
                planes.ConsultaPlanId = id;
                await planes.ConsultarPlanCommand.ExecuteAsync(null);
                planes.SeguimientoPlanId = id;
                planes.FechaSeguimiento = "2026-07-15";
                planes.Avance = "50% implementado";
                await planes.RegistrarSeguimientoCommand.ExecuteAsync(null);

                // 12. D14 Integridad bitácora y documentos (1 RPC)
                var integ = Pant<PantallaIntegridadAuditoriaViewModel>(compAud);
                compAud.ModeloPrincipal.AbrirPantallaCommand.Execute(integ);
                await integ.VerificarIntegridadCommand.ExecuteAsync(null);

                // 13. D14 Revisión de cartera (3 RPCs)
                var rev = Pant<PantallaRevisionCarteraAuditoriaViewModel>(compAud);
                compAud.ModeloPrincipal.AbrirPantallaCommand.Execute(rev);
                rev.MuestraFechaDesde = "2026-01-01";
                rev.MuestraFechaHasta = "2026-06-30";
                await rev.SeleccionarMuestraCommand.ExecuteAsync(null);
                rev.Conclusiones = "Cartera conforme";
                rev.SolicitarRevisionCommand.Execute(null);
                await ConfirmarAudAsync();
                await rev.ConsultarRevisionCommand.ExecuteAsync(null);
            }

            Assert.True(archivoGuardado);

            string[] rpcEsperados =
            [
                // D4 (5)
                "ConsultarRequisitosDignatario", "VerificarRequisito", "PosesionarDignatario", "CesarDignatario", "MultarSocio",
                // D11 (17)
                "IniciarDiligencia", "RegistrarConozca", "EvaluarControlEfectivo", "RegistrarFormularioLicitud",
                "ConsultarAlertasLavado", "RevisarAlerta", "CerrarAlerta",
                "ReportarRos", "RegistrarEnvioRos", "ConsultarReportesRos",
                "GenerarResu", "RegistrarEnvioResu", "ConsultarReportesResu",
                "RegistrarOficialCumplimiento", "PlanificarPrevencion", "CapacitarPrevencion", "ConsultarPlanesPrevencion",
                // D13 Privacidad & Territorial (12)
                "RegistrarSolicitudDerecho", "ResponderSolicitudDerecho", "ExportarDatosPortabilidad", "ListarSolicitudesDerechos",
                "RegistrarIncidenteSeguridad", "RegistrarContencionIncidente", "MarcarRiesgoImprobableIncidente",
                "NotificarIncidenteSeguridad", "CerrarIncidenteSeguridad", "ListarIncidentesSeguridad",
                "MantenerDivisionTerritorialYTiposRelacion", "ListarDivisionTerritorialYTiposRelacion",
                // D14 (12)
                "RegistrarOActualizarAuditor", "AbrirAuditoria", "RegistrarHallazgo", "EmitirInformeAuditoria", "ConsultarAuditoria",
                "ComprometerPlanAccion", "RegistrarSeguimientoPlanAccion", "ConsultarPlanAccion",
                "VerificarBitacoraYDocumentos", "SeleccionarMuestraCartera", "RevisarCartera", "ConsultarRevisionCartera",
                // D12 (27)
                "DefinirProductoCredito", "ActivarProductoCredito", "SuspenderProductoCredito", "RetirarProductoCredito", "ConsultarProductosCredito",
                "ConfigurarCanalPago", "ValidarDescuentoRolPagos", "ConsultarCanalesPago",
                "VersionarParametroNormativo", "FijarTasaMaximaSegmento", "RegistrarMedidaAlivio", "VersionarRequisitoCargo",
                "RegistrarFeriado", "CorregirFeriado", "DarDeBajaFeriado", "ConsultarParametrosNormativos", "ConsultarCalendarioFeriados",
                "VersionarManualCredito", "ConsultarManualCredito",
                "FijarPoliticaRiesgoCumplimiento", "ConsultarPoliticasRiesgoCumplimiento",
                "RegistrarNormaYObligaciones", "DerogarArticuloNorma", "ConsultarNormasYObligaciones",
                "GestionarAlertaCumplimiento", "CerrarAlertaCumplimiento", "ConsultarAlertasCumplimiento",
            ];

            Assert.Equal(73, rpcEsperados.Length);
            foreach (var rpc in rpcEsperados)
            {
                Assert.Contains(rpc, metodos);
            }
        });

    [Fact]
    public Task Carcasa_NavegaMenusCumplimientoYModalBloqueaMultasSocios() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var metodos = new List<string>();
            using var comp = new Composicion(new TransporteCumplimientoYConfiguracion(soloAuditor: false, metodos));
            await AutenticarAsync(comp);

            var ventana = comp.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var barraSuperior = Assert.Single(ventana.GetLogicalDescendants().OfType<BarraSuperior>());
                var menuInstitucion = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuInstitucion"));
                var grupos = Elementos(Assert.IsType<FAMenuFlyout>(menuInstitucion.Flyout).Items);
                Assert.Equal(
                    ["Gobierno", "Cumplimiento", "Privacidad y seguridad"],
                    grupos.Select(TextoMenu));

                var verCumplimiento = Assert.Single(
                    Assert.IsType<FAMenuFlyoutSubItem>(grupos[1]).Items.OfType<FAMenuFlyoutItem>(),
                    item => item.Text == "Ver Cumplimiento");
                verCumplimiento.Command!.Execute(verCumplimiento.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Inicio › Institución › Cumplimiento", comp.ModeloPrincipal.SeccionAbierta?.Ruta);

                var rosVm = Pant<PantallaReportesRosViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(rosVm);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(
                    ventana.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsEffectivelyVisible && t.Text is { } txt && txt.Contains("no transmite reportes a la UAFE", StringComparison.OrdinalIgnoreCase));

                var menuAdmin = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuAdministracion"));
                var gruposAdmin = Elementos(Assert.IsType<FAMenuFlyout>(menuAdmin.Flyout).Items);
                Assert.Equal(["Usuarios", "Organización", "Sistema", "Productos"],
                    gruposAdmin.Select(TextoMenu));

                var multasVm = Pant<PantallaMultasSociosViewModel>(comp);
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(multasVm);
                Dispatcher.UIThread.RunJobs();

                var id = Guid.CreateVersion7().ToString("D");
                multasVm.SesionId = id;
                multasVm.ConceptoId = id;
                multasVm.SociosIdsTexto = id;
                multasVm.Causal = multasVm.Causales[0];
                multasVm.SolicitarMultaCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                var modal = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("ModalConfirmarOperacionCredito"));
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

    private static T Pant<T>(Composicion comp) where T : class =>
        Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<T>());

    private static async Task AutenticarAsync(Composicion comp)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(comp.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "usuario.fase5";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(comp.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    private sealed class TransporteAcceso(string[] roles, params string[] permisos) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/IniciarSesion", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var resp = ContratosGrpcPrueba.Crear(
                "ControlAcceso.IniciarSesionRespuesta",
                ("exito", true),
                ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                ("usuario_id", Guid.CreateVersion7().ToString("D")),
                ("nombre_usuario", "usuario.fase5"),
                ("token_sesion", "token-fase5"));
            ContratosGrpcPrueba.AgregarTextos(resp, "roles", roles);
            ContratosGrpcPrueba.AgregarTextos(resp, "permisos", permisos);
            ContratosGrpcPrueba.AplicarCapacidades(resp);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(resp));
        }
    }

    private sealed class TransporteCumplimientoYConfiguracion(bool soloAuditor, List<string> metodos) : HttpMessageHandler
    {
        private string Id { get; } = Guid.CreateVersion7().ToString("D");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var metodo = request.RequestUri!.AbsolutePath.Split('/')[^1];
            metodos.Add(metodo);

            if (metodo == "IniciarSesion")
            {
                var sesion = ContratosGrpcPrueba.Crear(
                    "ControlAcceso.IniciarSesionRespuesta",
                    ("exito", true),
                    ("sesion_usuario_id", Id),
                    ("usuario_id", Id),
                    ("nombre_usuario", "usuario.fase5"),
                    ("token_sesion", "token-fase5"));
                if (soloAuditor)
                {
                    ContratosGrpcPrueba.AgregarTextos(sesion, "roles", "AUDITOR");
                    ContratosGrpcPrueba.AgregarTextos(
                        sesion,
                        "permisos",
                        "d14.seguir_plan_de_accion",
                        "d14.verificar_bitacora_y_documentos",
                        "d14.revisar_cartera");
                }
                else
                {
                    ContratosGrpcPrueba.AgregarTextos(
                        sesion,
                        "roles",
                        "SECRETARIO",
                        "OFICIAL_CUMPLIMIENTO",
                        "ADMINISTRADOR_SISTEMA",
                        "REPRESENTANTE_LEGAL");
                    ContratosGrpcPrueba.AgregarTextos(
                        sesion,
                        "permisos",
                        "d4.posesionar_dignatario",
                        "d4.verificar_requisitos_del_cargo",
                        "d4.multar_socio",
                        "d11.aplicar_debida_diligencia",
                        "d11.analizar_alerta",
                        "d11.generar_ros_y_registrar_su_envio_manual",
                        "d11.generar_resu_y_registrar_su_envio_manual",
                        "d11.planificar_y_capacitar_en_prevencion",
                        "d13.atender_derechos_del_titular",
                        "d13.gestionar_incidente_de_seguridad",
                        "d13.mantener_division_territorial_y_tipos_de_relacion",
                        "d12.definir_producto_de_credito",
                        "d12.configurar_canales_de_pago",
                        "d12.mantener_manual_de_credito",
                        "d12.versionar_parametro_normativo",
                        "d12.fijar_politicas_de_riesgo_y_cumplimiento",
                        "d12.registrar_norma_y_obligaciones",
                        "d12.atender_alertas_de_cumplimiento");
                }

                ContratosGrpcPrueba.AplicarCapacidades(sesion);
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(sesion));
            }

            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(CrearRespuesta(metodo)));
        }

        private IMessage CrearRespuesta(string metodo) => metodo switch
        {
            "ConsultarRequisitosDignatario" => CrearConsultarRequisitosDignatario(),
            "VerificarRequisito" => ContratosGrpcPrueba.Crear(
                "Gobierno.VerificarRequisitoRespuesta",
                ("exito", true),
                ("verificacion", ContratosGrpcPrueba.Crear(
                    "Gobierno.VerificacionRequisitoContrato",
                    ("verificacion_id", Id),
                    ("dignatario_id", Id),
                    ("requisito_id", Id)))),
            "PosesionarDignatario" => ContratosGrpcPrueba.Crear(
                "Gobierno.PosesionarDignatarioRespuesta",
                ("exito", true),
                ("dignatario", ContratosGrpcPrueba.Crear(
                    "Gobierno.DignatarioPosesionadoContrato",
                    ("dignatario_id", Id),
                    ("organo_id", Id),
                    ("fecha_posesion", "2026-01-15"),
                    ("fecha_limite_registro_seps", "2026-01-30")))),
            "CesarDignatario" => ContratosGrpcPrueba.Crear(
                "Gobierno.CesarDignatarioRespuesta",
                ("exito", true),
                ("dignatario", ContratosGrpcPrueba.Crear(
                    "Gobierno.DignatarioCesadoContrato",
                    ("dignatario_id", Id),
                    ("organo_id", Id),
                    ("fecha_cese", "2026-02-01")))),
            "MultarSocio" => CrearMultarSocio(),
            "IniciarDiligencia" => ContratosGrpcPrueba.Crear(
                "PrevencionLavado.IniciarDiligenciaRespuesta",
                ("exito", true),
                ("dd_id", Id),
                ("contraparte_id", Id),
                ("etapa", "INICIAL"),
                ("resultado", "EN_PROCESO")),
            "RegistrarConozca" => ContratosGrpcPrueba.Crear(
                "PrevencionLavado.RegistrarConozcaRespuesta",
                ("exito", true),
                ("formulario_id", Id),
                ("perfil_riesgo_id", Id),
                ("contraparte_id", Id),
                ("dd_id", Id),
                ("puntaje_total_millonesimas", 25_000_000L),
                ("nivel_riesgo", "MEDIO"),
                ("etapa_diligencia", "COMPLETA"),
                ("resultado_diligencia", "APROBADA")),
            "EvaluarControlEfectivo" => ContratosGrpcPrueba.Crear(
                "PrevencionLavado.EvaluarControlEfectivoRespuesta",
                ("exito", true),
                ("permitida", true),
                ("alerta_lavado_id", Id),
                ("acumulado_ventana_efectivo", Dinero(350000L)),
                ("acumulado_mes_efectivo", Dinero(350000L)),
                ("mensaje", "Control evaluado")),
            "RegistrarFormularioLicitud" => ContratosGrpcPrueba.Crear(
                "PrevencionLavado.RegistrarFormularioLicitudRespuesta",
                ("exito", true),
                ("licitud_id", Id),
                ("transaccion_id", Id),
                ("contraparte_id", Id),
                ("periodo", "2026-01"),
                ("efectivo_acumulado_mes", Dinero(350000L)),
                ("forma", "EFECTIVO")),
            "ConsultarAlertasLavado" => CrearConsultarAlertasLavado(),
            "RevisarAlerta" or "CerrarAlerta" => ContratosGrpcPrueba.Crear(
                "PrevencionLavado.AnalizarAlertaRespuesta",
                ("exito", true),
                ("alerta_lavado_id", Id),
                ("estado", metodo == "CerrarAlerta" ? "CERRADA" : "EN_REVISION"),
                ("fecha_revision", "2026-01-16"),
                ("decision", "REPORTAR"),
                ("plazo_ros_dias_termino", 4)),
            "ReportarRos" or "RegistrarEnvioRos" => ContratosGrpcPrueba.Crear(
                "PrevencionLavado.ReporteRosRespuesta",
                ("exito", true),
                ("ros_id", Id),
                ("alerta_lavado_id", Id),
                ("fecha_limite_envio", "2026-01-22"),
                ("plazo_ros_dias_termino", 4),
                ("fecha_envio", "2026-01-20"),
                ("numero_uafe", "UAFE-ROS-2026"),
                ("dentro_de_plazo", true),
                ("nombre_archivo_sugerido", "ros-2026.txt"),
                ("sha256_archivo", "abc123"),
                ("contenido_expediente", "EXPEDIENTE ROS")),
            "ConsultarReportesRos" => CrearConsultarReportesRos(),
            "GenerarResu" or "RegistrarEnvioResu" => CrearReporteResu(),
            "ConsultarReportesResu" => CrearConsultarReportesResu(),
            "RegistrarOficialCumplimiento" => ContratosGrpcPrueba.Crear(
                "PrevencionLavado.RegistrarOficialCumplimientoRespuesta",
                ("exito", true),
                ("oficial_id", Id),
                ("contraparte_id", Id),
                ("modalidad", "INTERNO"),
                ("calidad", "TITULAR"),
                ("vigencia_hasta", "2028-01-10"),
                ("meses_vigencia_aplicados", 24)),
            "PlanificarPrevencion" => ContratosGrpcPrueba.Crear(
                "PrevencionLavado.PlanificarPrevencionRespuesta",
                ("exito", true),
                ("plan_pla_id", Id),
                ("anio", 2026),
                ("fecha_proxima_revision_manual", "2027-01-10")),
            "CapacitarPrevencion" => ContratosGrpcPrueba.Crear(
                "PrevencionLavado.CapacitarPrevencionRespuesta",
                ("exito", true),
                ("capacitacion_id", Id),
                ("plan_pla_id", Id),
                ("tema", "Prevención PLA/FT"),
                ("fecha", "2026-03-01"),
                ("horas", 4)),
            "ConsultarPlanesPrevencion" => CrearConsultarPlanesPrevencion(),
            "RegistrarSolicitudDerecho" or "ResponderSolicitudDerecho" => ContratosGrpcPrueba.Crear(
                $"ControlAcceso.{metodo}Respuesta",
                ("exito", true),
                ("solicitud", ContratosGrpcPrueba.Crear(
                    "ControlAcceso.SolicitudDerechoDatosContrato",
                    ("solicitud_derecho_id", Id),
                    ("socio_id", Id),
                    ("fecha_limite", "2026-01-30")))),
            "ExportarDatosPortabilidad" => CrearExportarPortabilidad(),
            "ListarSolicitudesDerechos" => CrearListarSolicitudesDerechos(),
            "RegistrarIncidenteSeguridad" or "RegistrarContencionIncidente"
                or "MarcarRiesgoImprobableIncidente" or "NotificarIncidenteSeguridad"
                or "CerrarIncidenteSeguridad" => ContratosGrpcPrueba.Crear(
                $"ControlAcceso.{metodo}Respuesta",
                ("exito", true),
                ("incidente", CrearIncidenteDatos())),
            "ListarIncidentesSeguridad" => CrearListarIncidentes(),
            "MantenerDivisionTerritorialYTiposRelacion" => ContratosGrpcPrueba.Crear(
                "ControlAcceso.MantenerDivisionTerritorialYTiposRelacionRespuesta",
                ("exito", true),
                ("tabla", "reg_provincia"),
                ("registro_id", "17")),
            "ListarDivisionTerritorialYTiposRelacion" => CrearListarDivisionTerritorial(),
            "RegistrarOActualizarAuditor" => ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.RegistrarOActualizarAuditorRespuesta",
                ("exito", true),
                ("auditor", ContratosGrpcPrueba.Crear(
                    "AuditoriaInterna.AuditorRegistradoContrato",
                    ("auditor_id", Id),
                    ("persona_id", Id),
                    ("tipo", "INTERNO"),
                    ("registro_calificacion_seps", "SEPS-AUD-01")))),
            "AbrirAuditoria" => ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.AbrirAuditoriaRespuesta",
                ("exito", true),
                ("auditoria", ContratosGrpcPrueba.Crear(
                    "AuditoriaInterna.AuditoriaAbiertaContrato",
                    ("auditoria_id", Id),
                    ("auditor_id", Id),
                    ("tipo_auditoria", "INTERNA"),
                    ("periodo_desde", "2026-01-01"),
                    ("periodo_hasta", "2026-06-30")))),
            "RegistrarHallazgo" => ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.RegistrarHallazgoRespuesta",
                ("exito", true),
                ("hallazgo", ContratosGrpcPrueba.Crear(
                    "AuditoriaInterna.HallazgoRegistradoContrato",
                    ("hallazgo_id", Id),
                    ("auditoria_id", Id),
                    ("titulo", "Control de arqueos"),
                    ("riesgo", "MEDIO")))),
            "EmitirInformeAuditoria" => ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.EmitirInformeAuditoriaRespuesta",
                ("exito", true),
                ("informe", ContratosGrpcPrueba.Crear(
                    "AuditoriaInterna.InformeAuditoriaEmitidoContrato",
                    ("auditoria_id", Id),
                    ("periodo_desde", "2026-01-01"),
                    ("periodo_hasta", "2026-06-30"),
                    ("opinion", "Favorable con salvedades")))),
            "ConsultarAuditoria" => CrearConsultarAuditoria(),
            "ComprometerPlanAccion" => ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.ComprometerPlanAccionRespuesta",
                ("exito", true),
                ("plan", ContratosGrpcPrueba.Crear(
                    "AuditoriaInterna.PlanAccionComprometidoContrato",
                    ("plan_accion_id", Id),
                    ("hallazgo_id", Id),
                    ("fecha_compromiso", "2026-08-30"),
                    ("estado", "COMPROMETIDO")))),
            "RegistrarSeguimientoPlanAccion" => ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.RegistrarSeguimientoPlanAccionRespuesta",
                ("exito", true),
                ("seguimiento", ContratosGrpcPrueba.Crear(
                    "AuditoriaInterna.SeguimientoPlanAccionRegistradoContrato",
                    ("seguimiento_id", Id),
                    ("plan_accion_id", Id),
                    ("estado_plan", "EN_PROGRESO")))),
            "ConsultarPlanAccion" => ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.ConsultarPlanAccionRespuesta",
                ("exito", true),
                ("plan", ContratosGrpcPrueba.Crear(
                    "AuditoriaInterna.PlanAccionDetalleContrato",
                    ("plan_accion_id", Id),
                    ("hallazgo_id", Id),
                    ("fecha_compromiso", "2026-08-30"),
                    ("estado", "COMPROMETIDO")))),
            "VerificarBitacoraYDocumentos" => ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.VerificarBitacoraYDocumentosRespuesta",
                ("exito", true),
                ("dictamen", ContratosGrpcPrueba.Crear(
                    "AuditoriaInterna.DictamenIntegridadAuditoriaContrato",
                    ("es_integro", true),
                    ("cadena_bitacora_integra", true),
                    ("vista_cadena_rota_vacia", true),
                    ("sellos_integros", true),
                    ("documentos_integros", true),
                    ("cantidad_eventos_verificados", 10L)))),
            "SeleccionarMuestraCartera" => CrearSeleccionarMuestraCartera(),
            "RevisarCartera" or "ConsultarRevisionCartera" => ContratosGrpcPrueba.Crear(
                $"AuditoriaInterna.{metodo}Respuesta",
                ("exito", true),
                ("revision", ContratosGrpcPrueba.Crear(
                    "AuditoriaInterna.RevisionCarteraContrato",
                    ("revision_cartera_id", Id),
                    ("periodicidad", "TRIMESTRAL"),
                    ("fecha_corte", "2026-06-30"),
                    ("conclusiones", "Cartera conforme")))),
            "DefinirProductoCredito" or "ActivarProductoCredito"
                or "SuspenderProductoCredito" or "RetirarProductoCredito" => ContratosGrpcPrueba.Crear(
                "Regulacion.ProductoCreditoRespuesta",
                ("exito", true),
                ("producto", CrearProductoCreditoDatos(metodo switch
                {
                    "DefinirProductoCredito" => "EN_EVALUACION",
                    "SuspenderProductoCredito" => "SUSPENDIDO",
                    "RetirarProductoCredito" => "RETIRADO",
                    _ => "ACTIVO",
                }))),
            "ConsultarProductosCredito" => CrearConsultarProductosCredito(),
            "ConfigurarCanalPago" => ContratosGrpcPrueba.Crear(
                "Regulacion.ConfigurarCanalPagoRespuesta",
                ("exito", true),
                ("canal", ContratosGrpcPrueba.Crear(
                    "Regulacion.CanalPagoDatos",
                    ("canal_id", Id),
                    ("codigo", "VENTANILLA"),
                    ("producto_id", Id)))),
            "ValidarDescuentoRolPagos" => ContratosGrpcPrueba.Crear(
                "Regulacion.ValidarDescuentoRolPagosRespuesta",
                ("exito", true),
                ("validacion", ContratosGrpcPrueba.Crear(
                    "Regulacion.ValidacionDescuentoRolPagosDatos",
                    ("canal_id", Id),
                    ("descuento_maximo_permitido_centavos", 50000L),
                    ("porcentaje_maximo_millonesimas", 50_000_000L),
                    ("fecha_evaluacion", "2026-01-15")))),
            "ConsultarCanalesPago" => CrearConsultarCanalesPago(),
            "VersionarParametroNormativo" => ContratosGrpcPrueba.Crear(
                "Regulacion.ParametroNormativoRespuesta",
                ("exito", true),
                ("parametro", ContratosGrpcPrueba.Crear(
                    "Regulacion.ParametroNormativoDatos",
                    ("parametro_id", Id),
                    ("codigo", "TOPE_EFECTIVO"),
                    ("valor", 10000L),
                    ("unidad", "USD"),
                    ("vigente_desde", "2026-01-01")))),
            "FijarTasaMaximaSegmento" => ContratosGrpcPrueba.Crear(
                "Regulacion.TasaMaximaRespuesta",
                ("exito", true),
                ("tasa_maxima", ContratosGrpcPrueba.Crear(
                    "Regulacion.TasaMaximaSegmentoDatos",
                    ("tasa_maxima_id", Id),
                    ("codigo_segmento", "MICRO"),
                    ("tasa_efectiva_maxima_millonesimas", 185_000_000L),
                    ("vigente_desde", "2026-01-01")))),
            "RegistrarMedidaAlivio" => ContratosGrpcPrueba.Crear(
                "Regulacion.MedidaAlivioRespuesta",
                ("exito", true),
                ("medida", ContratosGrpcPrueba.Crear(
                    "Regulacion.MedidaAlivioDatos",
                    ("medida_id", Id),
                    ("codigo_reporte", "ALIVIO-01"),
                    ("aplicable_desde", "2026-01-01"),
                    ("aplicable_hasta", "2026-06-30")))),
            "VersionarRequisitoCargo" => ContratosGrpcPrueba.Crear(
                "Regulacion.RequisitoCargoRespuesta",
                ("exito", true),
                ("requisito", ContratosGrpcPrueba.Crear(
                    "Regulacion.VersionRequisitoCargoDatos",
                    ("requisito_id", Id),
                    ("cargo", "VOCAL"),
                    ("vigente_desde", "2026-01-01")))),
            "RegistrarFeriado" or "CorregirFeriado" or "DarDeBajaFeriado" => ContratosGrpcPrueba.Crear(
                "Regulacion.FeriadoRespuesta",
                ("exito", true),
                ("feriado", ContratosGrpcPrueba.Crear(
                    "Regulacion.FeriadoDatos",
                    ("feriado_id", Id),
                    ("fecha", "2026-08-10"),
                    ("nombre", "Primer Grito"),
                    ("ambito", "NACIONAL"),
                    ("vigente_hasta", "2026-12-31")))),
            "ConsultarParametrosNormativos" => CrearConsultarParametros(),
            "ConsultarCalendarioFeriados" => CrearConsultarFeriados(),
            "VersionarManualCredito" => ContratosGrpcPrueba.Crear(
                "Regulacion.VersionManualCreditoRespuesta",
                ("exito", true),
                ("version_manual", ContratosGrpcPrueba.Crear(
                    "Regulacion.VersionManualCreditoDatos",
                    ("version_manual_id", Id),
                    ("version", 2),
                    ("vigente_desde", "2026-01-01")))),
            "ConsultarManualCredito" => ContratosGrpcPrueba.Crear(
                "Regulacion.ConsultarManualCreditoRespuesta",
                ("exito", true),
                ("manual", ContratosGrpcPrueba.Crear(
                    "Regulacion.ManualCreditoDatos",
                    ("manual_id", Id),
                    ("tipo", "CREDITO")))),
            "FijarPoliticaRiesgoCumplimiento" => ContratosGrpcPrueba.Crear(
                "Regulacion.FijarPoliticaRiesgoCumplimientoRespuesta",
                ("exito", true),
                ("politica", ContratosGrpcPrueba.Crear(
                    "Regulacion.PoliticaRiesgoCumplimientoDatos",
                    ("tipo_elemento", "BANDA_CALIFICACION"),
                    ("banda_calificacion", ContratosGrpcPrueba.Crear(
                        "Regulacion.MatrizCalificacionDatos",
                        ("matriz_calificacion_id", Id),
                        ("categoria", "A1")))))),
            "ConsultarPoliticasRiesgoCumplimiento" => CrearConsultarPoliticas(),
            "RegistrarNormaYObligaciones" => ContratosGrpcPrueba.Crear(
                "Regulacion.RegistrarNormaYObligacionesRespuesta",
                ("exito", true),
                ("norma", ContratosGrpcPrueba.Crear(
                    "Regulacion.NormaDatos",
                    ("norma_id", Id),
                    ("numero", "SEPS-2026-01")))),
            "DerogarArticuloNorma" => ContratosGrpcPrueba.Crear(
                "Regulacion.DerogarArticuloNormaRespuesta",
                ("exito", true),
                ("articulo", ContratosGrpcPrueba.Crear(
                    "Regulacion.ArticuloNormaDatos",
                    ("articulo_id", Id),
                    ("numero", "Art. 1"),
                    ("estado_vigencia", "DEROGADO")))),
            "ConsultarNormasYObligaciones" => CrearConsultarNormas(),
            "GestionarAlertaCumplimiento" or "CerrarAlertaCumplimiento" => ContratosGrpcPrueba.Crear(
                "Regulacion.AlertaCumplimientoRespuesta",
                ("exito", true),
                ("alerta", ContratosGrpcPrueba.Crear(
                    "Regulacion.AlertaCumplimientoDatos",
                    ("alerta_cumplimiento_id", Id),
                    ("codigo_regla", "REG-01"),
                    ("estado", metodo == "CerrarAlertaCumplimiento" ? "CERRADA" : "EN_GESTION")))),
            "ConsultarAlertasCumplimiento" => CrearConsultarAlertasCumplimiento(),
            _ => throw new InvalidOperationException($"Método inesperado: {metodo}"),
        };

        private IMessage CrearConsultarRequisitosDignatario()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "Gobierno.ConsultarRequisitosDignatarioRespuesta",
                ("exito", true),
                ("dignatario_id", Id),
                ("organo_id", Id),
                ("cargo_dignatario", "PRESIDENTE"),
                ("codigo_grupo", "G1"),
                ("fecha_operativa", "2026-01-15"));
            ContratosGrpcPrueba.Agregar(resp, "requisitos_vigentes", ContratosGrpcPrueba.Crear(
                "Gobierno.RequisitoCargoContrato",
                ("requisito_id", Id),
                ("cargo_normativo", "PRESIDENTE"),
                ("requisito", "Declaración patrimonial")));
            return resp;
        }

        private IMessage CrearMultarSocio()
        {
            var multa = ContratosGrpcPrueba.Crear(
                "Gobierno.MultaAplicadaContrato",
                ("sesion_id", Id),
                ("concepto_id", Id),
                ("codigo_concepto", "MULTA-INAS"),
                ("fecha", "2026-01-15"),
                ("total_cargos_centavos", 1500L));
            ContratosGrpcPrueba.Agregar(multa, "cargos", ContratosGrpcPrueba.Crear(
                "Gobierno.CargoMultaGeneradoContrato",
                ("cargo_socio_id", Id),
                ("socio_id", Id),
                ("fecha", "2026-01-15"),
                ("valor_centavos", 1500L)));
            return ContratosGrpcPrueba.Crear("Gobierno.MultarSocioRespuesta", ("exito", true), ("multa", multa));
        }

        private IMessage CrearConsultarAlertasLavado()
        {
            var resp = ContratosGrpcPrueba.Crear("PrevencionLavado.ConsultarAlertasLavadoRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "alertas", ContratosGrpcPrueba.Crear(
                "PrevencionLavado.AlertaLavadoResumenContrato",
                ("alerta_lavado_id", Id),
                ("fecha", "2026-01-15"),
                ("monto", Dinero(350000L)),
                ("estado", "ABIERTA")));
            return resp;
        }

        private IMessage CrearConsultarReportesRos()
        {
            var resp = ContratosGrpcPrueba.Crear("PrevencionLavado.ConsultarReportesRosRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "reportes", ContratosGrpcPrueba.Crear(
                "PrevencionLavado.ReporteRosResumenContrato",
                ("ros_id", Id),
                ("fecha_conocimiento", "2026-01-15")));
            return resp;
        }

        private IMessage CrearReporteResu()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "PrevencionLavado.ReporteResuRespuesta",
                ("exito", true),
                ("reporte_emitido_id", Id),
                ("periodo_contable_id", Id),
                ("anio", 2026),
                ("mes", 1),
                ("version", 1),
                ("estado", "GENERADO"),
                ("registros", 1),
                ("total_reportado", Dinero(1200000L)),
                ("nombre_archivo_sugerido", "resu-2026-01.txt"),
                ("sha256_archivo", "resu-sha"),
                ("contenido_archivo", "LINEA RESU"));
            ContratosGrpcPrueba.Agregar(resp, "lineas", ContratosGrpcPrueba.Crear(
                "PrevencionLavado.LineaResuContrato",
                ("linea", 1),
                ("transaccion_id", Id),
                ("socio_id", Id),
                ("valor", Dinero(1200000L)),
                ("umbral_aplicado", Dinero(1000000L))));
            return resp;
        }

        private IMessage CrearConsultarReportesResu()
        {
            var resp = ContratosGrpcPrueba.Crear("PrevencionLavado.ConsultarReportesResuRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "reportes", ContratosGrpcPrueba.Crear(
                "PrevencionLavado.ReporteResuResumenContrato",
                ("reporte_emitido_id", Id),
                ("fecha_corte", "2026-01-31"),
                ("version", 1),
                ("estado", "GENERADO"),
                ("registros", 1)));
            return resp;
        }

        private IMessage CrearConsultarPlanesPrevencion()
        {
            var resp = ContratosGrpcPrueba.Crear("PrevencionLavado.ConsultarPlanesPrevencionRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "planes", ContratosGrpcPrueba.Crear(
                "PrevencionLavado.PlanPrevencionResumenContrato",
                ("plan_pla_id", Id),
                ("anio", 2026),
                ("oficial_id", Id)));
            return resp;
        }

        private IMessage CrearExportarPortabilidad()
        {
            var datos = Encoding.UTF8.GetBytes("{\"socio\":\"prueba\"}");
            return ContratosGrpcPrueba.Crear(
                "ControlAcceso.ExportarDatosPortabilidadRespuesta",
                ("exito", true),
                ("solicitud_derecho_id", Id),
                ("socio_id", Id),
                ("tipo_contenido", "application/json"),
                ("nombre_archivo", "portabilidad.json"),
                ("contenido", ByteString.CopyFrom(datos)),
                ("huella_sha256", Convert.ToHexStringLower(SHA256.HashData(datos))),
                ("acceso_dato_id", Id));
        }

        private IMessage CrearListarSolicitudesDerechos()
        {
            var resp = ContratosGrpcPrueba.Crear("ControlAcceso.ListarSolicitudesDerechosRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "solicitudes", ContratosGrpcPrueba.Crear(
                "ControlAcceso.SolicitudDerechoDatosContrato",
                ("solicitud_derecho_id", Id),
                ("socio_id", Id),
                ("fecha_limite", "2026-01-30")));
            return resp;
        }

        private IMessage CrearIncidenteDatos() =>
            ContratosGrpcPrueba.Crear(
                "ControlAcceso.IncidenteSeguridadDatosContrato",
                ("incidente_id", Id),
                ("detectado_utc", "2026-01-15T10:00:00Z"),
                ("fecha_limite_autoridades", "2026-01-20T10:00:00Z"),
                ("fecha_limite_titulares", "2026-01-18T10:00:00Z"),
                ("autoridad_en_plazo", true));

        private IMessage CrearListarIncidentes()
        {
            var resp = ContratosGrpcPrueba.Crear("ControlAcceso.ListarIncidentesSeguridadRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "incidentes", CrearIncidenteDatos());
            return resp;
        }

        private static IMessage CrearListarDivisionTerritorial()
        {
            var resp = ContratosGrpcPrueba.Crear("ControlAcceso.ListarDivisionTerritorialYTiposRelacionRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "provincias", ContratosGrpcPrueba.Crear(
                "ControlAcceso.ProvinciaDatosContrato",
                ("provincia_id", "17"),
                ("nombre", "Pichincha")));
            return resp;
        }

        private IMessage CrearConsultarAuditoria()
        {
            var detalle = ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.AuditoriaDetalleContrato",
                ("auditoria_id", Id),
                ("auditor_id", Id),
                ("tipo_auditoria", "INTERNA"),
                ("periodo_desde", "2026-01-01"),
                ("periodo_hasta", "2026-06-30"));
            ContratosGrpcPrueba.Agregar(detalle, "hallazgos", ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.HallazgoAuditoriaContrato",
                ("hallazgo_id", Id),
                ("titulo", "Control de arqueos"),
                ("riesgo", "MEDIO")));
            return ContratosGrpcPrueba.Crear("AuditoriaInterna.ConsultarAuditoriaRespuesta", ("exito", true), ("auditoria", detalle));
        }

        private IMessage CrearSeleccionarMuestraCartera()
        {
            var muestra = ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.MuestraCarteraContrato",
                ("fecha_desde", "2026-01-01"),
                ("fecha_hasta", "2026-06-30"),
                ("total_creditos_periodo", 5),
                ("morosidad_ampliada", 350000L),
                ("cobertura_provisiones", 1_000_000L));
            ContratosGrpcPrueba.Agregar(muestra, "elementos", ContratosGrpcPrueba.Crear(
                "AuditoriaInterna.ElementoMuestraCarteraContrato",
                ("expediente_credito_id", Id),
                ("numero_operacion", "OP-001"),
                ("saldo_capital", 250000L),
                ("resultado_sugerido", "CONFORME"),
                ("observaciones_sugeridas", "Sin novedad")));
            return ContratosGrpcPrueba.Crear("AuditoriaInterna.SeleccionarMuestraCarteraRespuesta", ("exito", true), ("muestra", muestra));
        }

        private IMessage CrearProductoCreditoDatos(string estado = "ACTIVO") =>
            ContratosGrpcPrueba.Crear(
                "Regulacion.ProductoCreditoDatos",
                ("producto_id", Id),
                ("codigo", "MICRO-01"),
                ("nombre", "Microcrédito"),
                ("estado", estado),
                ("segmento_id", Id),
                ("metodo", "FRANCES"),
                ("tasa_nominal_anual_millonesimas", 145_000_000L),
                ("monto_minimo_centavos", 10000L),
                ("monto_maximo_centavos", 500000L));

        private IMessage CrearConsultarProductosCredito()
        {
            var resp = ContratosGrpcPrueba.Crear("Regulacion.ListadoProductosCreditoRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "productos", CrearProductoCreditoDatos());
            return resp;
        }

        private IMessage CrearConsultarCanalesPago()
        {
            var resp = ContratosGrpcPrueba.Crear("Regulacion.ConsultarCanalesPagoRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "canales", ContratosGrpcPrueba.Crear(
                "Regulacion.CanalPagoPublicacionDatos",
                ("canal_id", Id),
                ("codigo", "VENTANILLA")));
            return resp;
        }

        private IMessage CrearConsultarParametros()
        {
            var resp = ContratosGrpcPrueba.Crear("Regulacion.ConsultarParametrosNormativosRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "parametros", ContratosGrpcPrueba.Crear(
                "Regulacion.ParametroNormativoDatos",
                ("parametro_id", Id),
                ("codigo", "TOPE_EFECTIVO"),
                ("valor", 10000L),
                ("unidad", "USD"),
                ("vigente_desde", "2026-01-01")));
            return resp;
        }

        private IMessage CrearConsultarFeriados()
        {
            var resp = ContratosGrpcPrueba.Crear("Regulacion.ConsultarCalendarioFeriadosRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "feriados", ContratosGrpcPrueba.Crear(
                "Regulacion.FeriadoDatos",
                ("feriado_id", Id),
                ("fecha", "2026-08-10"),
                ("nombre", "Primer Grito"),
                ("vigente_desde", "2026-01-01"),
                ("ambito", "NACIONAL")));
            return resp;
        }

        private IMessage CrearConsultarPoliticas()
        {
            var resp = ContratosGrpcPrueba.Crear("Regulacion.ConsultarPoliticasRiesgoCumplimientoRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "bandas_calificacion", ContratosGrpcPrueba.Crear(
                "Regulacion.MatrizCalificacionDatos",
                ("matriz_calificacion_id", Id),
                ("categoria", "A1")));
            return resp;
        }

        private IMessage CrearConsultarNormas()
        {
            var resp = ContratosGrpcPrueba.Crear("Regulacion.ConsultarNormasYObligacionesRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "normas", ContratosGrpcPrueba.Crear(
                "Regulacion.NormaDatos",
                ("norma_id", Id),
                ("numero", "SEPS-2026-01"),
                ("titulo", "Norma prueba")));
            ContratosGrpcPrueba.Agregar(resp, "articulos", ContratosGrpcPrueba.Crear(
                "Regulacion.ArticuloNormaDatos",
                ("articulo_id", Id),
                ("numero", "Art. 1"),
                ("estado_vigencia", "VIGENTE")));
            return resp;
        }

        private IMessage CrearConsultarAlertasCumplimiento()
        {
            var resp = ContratosGrpcPrueba.Crear("Regulacion.ConsultarAlertasCumplimientoRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "alertas", ContratosGrpcPrueba.Crear(
                "Regulacion.AlertaCumplimientoDatos",
                ("alerta_cumplimiento_id", Id),
                ("codigo_regla", "REG-01"),
                ("estado", "ABIERTA")));
            return resp;
        }

        private static IMessage Dinero(long centavos) =>
            ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", centavos));
    }
}

internal static class ExtensionesPruebasCumplimiento
{
    public static Task RegistrarContencionAsyncProxy(this PantallaIncidentesSeguridadViewModel vm) =>
        vm.RegistrarContencionCommand.ExecuteAsync(null);
}
