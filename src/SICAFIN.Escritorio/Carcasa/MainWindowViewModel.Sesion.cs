using System.Diagnostics;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    /// <summary>Indica si el usuario ya completó el inicio de sesión vigente.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarSesionSinModulos), nameof(InicialUsuario), nameof(EtiquetaUsuario), nameof(SubtituloUsuario))]
    [NotifyPropertyChangedFor(nameof(PantallasBarraLateral), nameof(TienePantallasBarraLateral))]
    [NotifyPropertyChangedFor(nameof(AccesosRapidosBarraLateral), nameof(TieneAccesosRapidosBarraLateral), nameof(ElementosMenuLateral), nameof(TieneElementosMenuLateral))]
    [NotifyPropertyChangedFor(nameof(PuedeVerificarCaptura), nameof(RequiereCuentaDeCaptura), nameof(MostrarBannerEstado))]
    public partial bool EstaAutenticado { get; set; }

    /// <summary>Indica si la sesión se abrió y todavía no hay pantallas disponibles para sus permisos.</summary>
    public bool MostrarSesionSinModulos => EstaAutenticado && Pantallas.Count == 0;

    /// <summary>Nombre del usuario autenticado actualmente, o <c>null</c> sin sesión.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InicialUsuario), nameof(EtiquetaUsuario), nameof(SubtituloUsuario))]
    public partial string? UsuarioAutenticado { get; set; }

    /// <summary>Inicial mostrada en el avatar del usuario autenticado o marca de respaldo.</summary>
    public string InicialUsuario => !string.IsNullOrWhiteSpace(UsuarioAutenticado)
        ? UsuarioAutenticado.Trim()[0].ToString().ToUpperInvariant()
        : "S";

    /// <summary>Nombre visible del usuario en la carcasa principal.</summary>
    public string EtiquetaUsuario => EstaAutenticado && !string.IsNullOrWhiteSpace(UsuarioAutenticado)
        ? UsuarioAutenticado
        : "Sin sesión activa";

    /// <summary>Subtítulo contextual del estado de sesión en el pie lateral.</summary>
    public string SubtituloUsuario => EstaAutenticado ? "Sesión vigente" : "Acceso al sistema";

    /// <summary>
    /// Retorna inmediatamente al inicio de sesión cuando el servicio responde <c>E-SEG-SESION</c> o
    /// <c>E-SEG-SESION-VENCIDA</c> (SCRUM-31 CA-3).
    /// </summary>
    public void ManejarErrorSesion(string? codigoError)
    {
        if (!string.Equals(codigoError, "E-SEG-SESION", StringComparison.Ordinal)
            && !string.Equals(codigoError, "E-SEG-SESION-VENCIDA", StringComparison.Ordinal))
        {
            return;
        }

        VolverAlAcceso("Su sesión expiró o dejó de ser válida; inicie sesión nuevamente.");
    }

    [RelayCommand]
    private void ReautenticarCaptura()
    {
        if (RequiereCuentaDeCaptura)
        {
            VolverAlAcceso("Inicie sesión con la cuenta que inició la operación pendiente.");
        }
    }

    [RelayCommand]
    private async Task VerificarCapturaAsync()
    {
        if (EstaAutenticado && BuscarPantallaPendiente() is { Ocupado: false } pantalla)
        {
            await pantalla.VerificarCommand.ExecuteAsync(null);
            if (EstaAutenticado)
            {
                MensajeEstado = pantalla.Mensaje;
            }
        }
    }

    private PantallaEscrituraViewModel? BuscarPantallaPendiente()
    {
        var pendiente = _canal?.ComandoPendienteId;
        return _pantallasDeCaptura.FirstOrDefault(pantalla => pantalla.PuedeVerificar(pendiente));
    }

    /// <summary>Cierra la sesión vigente en el servidor y regresa a la pantalla de acceso.</summary>
    [RelayCommand]
    private async Task CerrarSesionAsync(CancellationToken ct = default)
    {
        if (!EstaAutenticado)
        {
            return;
        }

        if (_canal is not null)
        {
            try
            {
                var cliente = _canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
                using var llamada = cliente.CerrarSesionAsync(
                    new CerrarSesionSolicitud(),
                    deadline: _canal.CalcularPlazoUtc(TimeSpan.FromSeconds(5)),
                    cancellationToken: ct);
                await llamada.ResponseAsync;
            }
            catch (Exception ex) when (ex is RpcException or OperationCanceledException or ObjectDisposedException)
            {
                Trace.TraceWarning("No se pudo confirmar el cierre de sesión en el servidor; se cierra localmente: {0}", ex.Message);
            }
        }

        VolverAlAcceso(
            null,
            (TipoNotificacion.Exito, "Sesión cerrada", "Sesión cerrada correctamente."));
    }

    private void VolverAlAcceso(
        string? mensaje,
        (TipoNotificacion Tipo, string Titulo, string Mensaje)? notificacion = null)
    {
        _canal?.EstablecerSesion(null);
        EjecutarEnHiloUi(() =>
        {
            foreach (var pantalla in _pantallasDeCaptura)
            {
                pantalla.CambiarUsuario(null);
            }

            SeccionAbierta = null;
            MostrarModalApariencia = false;
            EstaAutenticado = false;
            UsuarioAutenticado = null;
            LimpiarNotificacion();
            Pantallas = _pantallaLogin is not null ? [_pantallaLogin] : [];
            PantallaActiva = _pantallaLogin;
            MensajeEstado = mensaje;
            if (notificacion is { } aviso)
            {
                MostrarNotificacion(aviso.Tipo, aviso.Mensaje, aviso.Titulo);
            }
        });
    }

    private void AlIniciarSesion(ResultadoInicioSesionCliente sesion)
    {
        if (Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        _canal?.EstablecerSesion(sesion.TokenSesion);
        var permisosUsuario = new HashSet<string>(sesion.Permisos, StringComparer.Ordinal);
        var esAdministrador = sesion.Roles.Contains("ADMINISTRADOR_SISTEMA", StringComparer.Ordinal);
        var esAuditor = sesion.Roles.Contains("AUDITOR", StringComparer.Ordinal);
        var esRepresentante = sesion.Roles.Contains("REPRESENTANTE_LEGAL", StringComparer.Ordinal);
        var esSecretario = sesion.Roles.Contains("SECRETARIO", StringComparer.Ordinal);
        var esCajero = sesion.Roles.Contains("CAJERO", StringComparer.Ordinal);
        var esSupervisor = sesion.Roles.Contains("SUPERVISOR", StringComparer.Ordinal);
        var esOficialCredito = sesion.Roles.Contains("OFICIAL_CREDITO", StringComparer.Ordinal);
        var esContador = sesion.Roles.Contains("CONTADOR", StringComparer.Ordinal);
        var esOficialCumplimiento = sesion.Roles.Contains("OFICIAL_CUMPLIMIENTO", StringComparer.Ordinal);
        var esAuditorExclusivo = esAuditor && sesion.Roles.Count == 1;

        var puedePersona = !esAuditor && esSecretario && permisosUsuario.Contains("d3.registrar_persona");
        var puedeAdmitir = !esAuditor && esSecretario && permisosUsuario.Contains("d3.admitir_socio");
        var puedeDarBaja = !esAuditor && esSecretario && permisosUsuario.Contains("d3.dar_de_baja_socio");
        var puedeLiquidar = !esAuditor && esSecretario && permisosUsuario.Contains("d3.liquidar_haberes");
        var puedePagarLiquidacion = !esAuditor && (esSecretario || esCajero) && permisosUsuario.Contains("d3.liquidar_haberes");

        var puedeAbrirTurno = !esAuditor && esCajero && permisosUsuario.Contains("d1.abrir_turno");
        var puedeCerrarTurno = !esAuditor && esCajero && permisosUsuario.Contains("d1.cerrar_turno_con_arqueo");

        var puedeDepositar = !esAuditor && esCajero && permisosUsuario.Contains("d1.depositar_ahorro");
        var puedeRetirar = !esAuditor && esCajero && permisosUsuario.Contains("d1.retirar_ahorro");
        var puedeTransferir = !esAuditor && esCajero && permisosUsuario.Contains("d1.transferir_entre_cuentas");

        var puedeCobrarCuota = !esAuditor && esCajero && permisosUsuario.Contains("d1.cobrar_cuota_de_credito");
        var puedeCobrarCargo = !esAuditor && esCajero && permisosUsuario.Contains("d1.cobrar_cargo_del_socio");

        var puedeDobleFirma = !esAuditor && esSupervisor && permisosUsuario.Contains("d2.aprobar_operacion_con_doble_firma");
        var puedeArqueoSorpresivo = !esAuditor && esSupervisor && permisosUsuario.Contains("d2.hacer_arqueo_sorpresivo");
        var puedeRevertir = !esAuditor && permisosUsuario.Contains("d2.revertir_transaccion");
        var puedeAnularDesembolso = !esAuditor && permisosUsuario.Contains("d2.anular_desembolso");

        var puedeRecibirSolicitud = !esAuditor && esOficialCredito && permisosUsuario.Contains("d5.recibir_solicitud_de_credito");
        var puedeCompletarExpediente = !esAuditor && esOficialCredito && permisosUsuario.Contains("d5.completar_expediente_de_credito");
        var puedeAnalizarCapacidad = !esAuditor && esOficialCredito && permisosUsuario.Contains("d5.analizar_capacidad_de_pago");
        var puedeResolverComite = !esAuditor && esOficialCredito && permisosUsuario.Contains("d5.resolver_solicitud_en_comite");
        var puedeConcederCredito = !esAuditor && esOficialCredito && permisosUsuario.Contains("d5.conceder_credito");
        var puedeDesembolsarCredito = !esAuditor && esOficialCredito && permisosUsuario.Contains("d5.desembolsar_credito");
        var puedeRegistrarGarantia = !esAuditor && esOficialCredito && permisosUsuario.Contains("d6.registrar_garantia");
        var puedeGestionarCobranza = !esAuditor && esOficialCredito && permisosUsuario.Contains("d6.gestionar_cobranza");
        var puedeConsultarMora = esAuditor || puedeGestionarCobranza;
        var puedePrecancelar = !esAuditor && (esOficialCredito || esCajero) && permisosUsuario.Contains("d6.precancelar_credito");
        var puedeSimularPrecancelacion = esAuditor || puedePrecancelar;

        var puedeAsientoManual = !esAuditor && esContador && permisosUsuario.Contains("d8.registrar_asiento_manual");
        var puedeCorregirAsiento = !esAuditor && esContador && permisosUsuario.Contains("d8.corregir_asiento");
        var puedeCuadrarAuxiliares = !esAuditor && esContador && permisosUsuario.Contains("d8.cuadrar_auxiliares_con_la_contabilidad");
        var puedeCerrarPeriodo = !esAuditor && esContador && permisosUsuario.Contains("d8.cerrar_periodo_contable");
        var puedeCerrarEjercicio = !esAuditor && esContador && permisosUsuario.Contains("d8.cerrar_ejercicio_y_abrir_el_siguiente");
        var puedeLiquidarNomina = !esAuditor && esContador && permisosUsuario.Contains("d8.liquidar_rol_de_pagos");
        var puedePresupuesto = !esAuditor && esContador && permisosUsuario.Contains("d8.elaborar_presupuesto_y_seguir_su_ejecucion");
        var puedeNotaContable = !esAuditor && esContador && permisosUsuario.Contains("d8.registrar_nota_de_debito_o_de_credito");

        var puedeConciliacionBanco = !esAuditor && esContador && permisosUsuario.Contains("d9.conciliar_cuenta_bancaria");
        var puedeInversion = !esAuditor && esContador && permisosUsuario.Contains("d9.registrar_inversion");
        var puedeOrdenPago = !esAuditor && esCajero && permisosUsuario.Contains("d9.registrar_orden_de_pago");
        var puedeOrdenIngreso = !esAuditor && esCajero && permisosUsuario.Contains("d9.registrar_orden_de_ingreso");

        var puedeCalificarCartera = !esAuditor && esContador && permisosUsuario.Contains("d7.calificar_y_provisionar_cartera");
        var puedeCalificarOtros = !esAuditor && esContador && permisosUsuario.Contains("d7.calificar_otros_activos_de_riesgo");
        var puedeInformeCartera = !esAuditor && esContador && permisosUsuario.Contains("d7.elaborar_informe_de_calificacion");
        var puedeCastigarCredito = !esAuditor && esContador && permisosUsuario.Contains("d7.castigar_credito");

        var puedeReportesBasicos = permisosUsuario.Contains("d10.consultar_reportes_contables_basicos");
        var puedeOtrosReportes = permisosUsuario.Contains("d10.consultar_otros_reportes_contables");
        var puedeEmitirEstados = !esAuditor && permisosUsuario.Contains("d10.emitir_estados_financieros");
        var puedeReportesStreaming = puedeReportesBasicos
            || puedeOtrosReportes
            || puedeEmitirEstados
            || (!esAuditor && esContador && permisosUsuario.Contains("d8.mantener_plan_de_cuentas_y_matriz_contable"));
        var puedeConfigurarEstructuras = !esAuditor && permisosUsuario.Contains("d10.configurar_estructuras_de_reporte");
        var puedePrepararEstructuras = !esAuditor && permisosUsuario.Contains("d10.generar_estructura_y_registrar_su_envio_manual");
        var puedeListarEstructuras = esAuditor || esContador || puedeConfigurarEstructuras || puedePrepararEstructuras;

        var pantallasAutorizadas = _todasLasPantallas
            .Where(p => p switch
            {
                PantallaAdministracionViewModel => false,
                PantallaCrearRolViewModel or PantallaUsuariosViewModel =>
                    esAdministrador || (!esAuditor && p.Permisos.Any(permisosUsuario.Contains)),
                PantallaSuplenciaViewModel => esRepresentante || esAdministrador,
                PantallaCajasViewModel or PantallaTiposTransaccionViewModel =>
                    esAdministrador && !esAuditor && p.Permisos.Any(permisosUsuario.Contains),
                PantallaSociosViewModel =>
                    puedePersona || puedeAdmitir || puedeDarBaja || puedeLiquidar || puedePagarLiquidacion,
                PantallaTurnosCajaViewModel => puedeAbrirTurno || puedeCerrarTurno,
                PantallaOperacionesAhorroViewModel => puedeDepositar || puedeRetirar || puedeTransferir,
                PantallaCobrosVentanillaViewModel => puedeCobrarCuota || puedeCobrarCargo,
                PantallaSupervisionCajaViewModel =>
                    puedeDobleFirma || puedeArqueoSorpresivo || puedeRevertir || puedeAnularDesembolso,
                PantallaSolicitudCreditoViewModel =>
                    puedeRecibirSolicitud || puedeCompletarExpediente || puedeAnalizarCapacidad,
                PantallaComiteYDesembolsoViewModel =>
                    puedeResolverComite || puedeConcederCredito || puedeDesembolsarCredito,
                PantallaGarantiasYGarantesViewModel => puedeRegistrarGarantia,
                PantallaCobranzaYPrecancelacionViewModel =>
                    puedeConsultarMora || puedeGestionarCobranza || puedeSimularPrecancelacion || puedePrecancelar,
                PantallaContabilidadViewModel =>
                    !esAuditor && esContador && p.Permisos.Any(permisosUsuario.Contains),
                PantallaAsientosContablesViewModel => puedeAsientoManual || puedeCorregirAsiento,
                PantallaCuadreAuxiliaresViewModel => puedeCuadrarAuxiliares,
                PantallaCierresContablesViewModel => puedeCerrarPeriodo || puedeCerrarEjercicio,
                PantallaNominaViewModel => puedeLiquidarNomina,
                PantallaPresupuestoViewModel => puedePresupuesto,
                PantallaNotasDebitoCreditoViewModel => puedeNotaContable,
                PantallaEntidadesYCuentasViewModel or PantallaConciliacionBancariaViewModel => puedeConciliacionBanco,
                PantallaInversionesViewModel => puedeInversion,
                PantallaOrdenesTesoreriaViewModel => puedeOrdenPago || puedeOrdenIngreso,
                PantallaCalificacionYProvisionesViewModel =>
                    puedeCalificarCartera || puedeCalificarOtros || puedeInformeCartera,
                PantallaCastigoCreditoViewModel => puedeCastigarCredito,
                PantallaReportesContablesViewModel =>
                    puedeReportesBasicos || puedeOtrosReportes || puedeReportesStreaming,
                PantallaEstadosFinancierosViewModel => puedeEmitirEstados,
                PantallaEstructurasReporteViewModel =>
                    puedeListarEstructuras || puedeConfigurarEstructuras || puedePrepararEstructuras,
                PantallaAperturaAhorroViewModel or PantallaEmpleadosProveedoresViewModel =>
                    !esAuditor && esSecretario && p.Permisos.Any(permisosUsuario.Contains),
                PantallaBloqueosCuentaViewModel =>
                    !esAuditor && esRepresentante && p.Permisos.Any(permisosUsuario.Contains),
                PantallaMovimientosBovedaViewModel =>
                    !esAuditor && esCajero && p.Permisos.Any(permisosUsuario.Contains),
                PantallaRegistroOrganoViewModel or PantallaRegistroSesionViewModel or PantallaAdoptarResolucionViewModel
                    or PantallaDignatariosYRequisitosViewModel or PantallaMultasSociosViewModel =>
                    !esAuditor && esSecretario && p.Permisos.Any(permisosUsuario.Contains),
                PantallaDebidaDiligenciaYLicitudViewModel =>
                    !esAuditor && esOficialCumplimiento && p.Permisos.Any(permisosUsuario.Contains),
                PantallaAlertasLavadoViewModel or PantallaReportesRosViewModel
                    or PantallaReportesResuViewModel or PantallaOficialYPlanPrevencionViewModel =>
                    ((!esAuditor && esOficialCumplimiento) || esAuditor) && p.Permisos.Any(permisosUsuario.Contains),
                PantallaDerechosTitularViewModel or PantallaDivisionTerritorialViewModel =>
                    !esAuditor && esAdministrador && p.Permisos.Any(permisosUsuario.Contains),
                PantallaIncidentesSeguridadViewModel =>
                    ((!esAuditor && esAdministrador) || esAuditor) && p.Permisos.Any(permisosUsuario.Contains),
                PantallaAuditoriasYHallazgosViewModel => esAuditorExclusivo,
                PantallaPlanesAccionAuditoriaViewModel or PantallaIntegridadAuditoriaViewModel
                    or PantallaRevisionCarteraAuditoriaViewModel =>
                    esAuditorExclusivo && p.Permisos.Any(permisosUsuario.Contains),
                PantallaProductosCreditoViewModel or PantallaManualCreditoViewModel
                    or PantallaPoliticasRiesgoViewModel or PantallaNormasYAlertasViewModel =>
                    !esAuditor && esRepresentante && p.Permisos.Any(permisosUsuario.Contains),
                PantallaCanalesPagoViewModel or PantallaParametrosYFeriadosViewModel =>
                    ((!esAuditor && esRepresentante) || esAuditor) && p.Permisos.Any(permisosUsuario.Contains),
                PantallaOperacionTecnicaViewModel =>
                    !esAuditor && esAdministrador && p.Permisos.Any(permisosUsuario.Contains),
                _ => (p is not PantallaEscrituraViewModel { RolRequerido: { } rol }
                      || sesion.Roles.Contains(rol, StringComparer.Ordinal))
                    && (p.Permisos.Count == 0 || p.Permisos.Any(permisosUsuario.Contains)),
            })
            .ToArray();

        EjecutarEnHiloUi(() =>
        {
            foreach (var pantalla in _pantallasDeCaptura)
            {
                pantalla.CambiarUsuario(sesion.UsuarioId);
                switch (pantalla)
                {
                    case PantallaSuplenciaViewModel suplencia:
                        suplencia.EstablecerAutorizacion(esRepresentante, esAdministrador);
                        break;
                    case PantallaUsuariosViewModel usuarios:
                        usuarios.EstablecerAutorizacionAcceso(esAdministrador && !esAuditor
                            && permisosUsuario.Contains(PantallaUsuariosViewModel.PermisoGestionarAcceso));
                        break;
                    case PantallaSociosViewModel socios:
                        socios.EstablecerAutorizacion(puedePersona, puedeAdmitir, puedeDarBaja, puedeLiquidar, puedePagarLiquidacion);
                        break;
                    case PantallaTurnosCajaViewModel turnos:
                        turnos.EstablecerAutorizacion(puedeAbrirTurno, puedeCerrarTurno);
                        break;
                    case PantallaOperacionesAhorroViewModel operaciones:
                        operaciones.EstablecerAutorizacion(puedeDepositar, puedeRetirar, puedeTransferir);
                        break;
                    case PantallaCobrosVentanillaViewModel cobros:
                        cobros.EstablecerAutorizacion(puedeCobrarCuota, puedeCobrarCargo);
                        break;
                    case PantallaSupervisionCajaViewModel supervision:
                        supervision.EstablecerAutorizacion(puedeDobleFirma, puedeArqueoSorpresivo, puedeRevertir, puedeAnularDesembolso);
                        break;
                    case PantallaSolicitudCreditoViewModel solicitudCredito:
                        solicitudCredito.EstablecerAutorizacion(puedeRecibirSolicitud, puedeCompletarExpediente, puedeAnalizarCapacidad);
                        break;
                    case PantallaComiteYDesembolsoViewModel comiteYDesembolso:
                        comiteYDesembolso.EstablecerAutorizacion(puedeResolverComite, puedeConcederCredito, puedeDesembolsarCredito);
                        break;
                    case PantallaCobranzaYPrecancelacionViewModel cobranzaYPrecancelacion:
                        cobranzaYPrecancelacion.EstablecerAutorizacion(
                            puedeConsultarMora,
                            puedeGestionarCobranza,
                            puedeSimularPrecancelacion,
                            puedePrecancelar);
                        break;
                    case PantallaAsientosContablesViewModel asientos:
                        asientos.EstablecerAutorizacion(puedeAsientoManual, puedeCorregirAsiento);
                        break;
                    case PantallaCierresContablesViewModel cierres:
                        cierres.EstablecerAutorizacion(puedeCerrarPeriodo, puedeCerrarEjercicio);
                        break;
                    case PantallaOrdenesTesoreriaViewModel ordenes:
                        ordenes.EstablecerAutorizacion(puedeOrdenPago, puedeOrdenIngreso);
                        break;
                    case PantallaCalificacionYProvisionesViewModel calificacion:
                        calificacion.EstablecerAutorizacion(puedeCalificarCartera, puedeCalificarOtros, puedeInformeCartera);
                        break;
                    case PantallaReportesContablesViewModel reportesContables:
                        reportesContables.EstablecerAutorizacion(puedeReportesBasicos, puedeOtrosReportes, puedeReportesStreaming);
                        break;
                    case PantallaEstructurasReporteViewModel estructuras:
                        estructuras.EstablecerAutorizacion(puedeListarEstructuras, puedeConfigurarEstructuras, puedePrepararEstructuras);
                        break;
                    case PantallaAlertasLavadoViewModel or PantallaReportesRosViewModel or PantallaReportesResuViewModel
                        or PantallaOficialYPlanPrevencionViewModel or PantallaIncidentesSeguridadViewModel
                        or PantallaCanalesPagoViewModel or PantallaParametrosYFeriadosViewModel:
                        ((PantallaOperativaViewModel)pantalla).EstablecerModoLectura(esAuditor);
                        break;
                    case PantallaOperacionTecnicaViewModel tecnica:
                        tecnica.EstablecerAutorizacion(
                            !esAuditor && esAdministrador && permisosUsuario.Contains("d15.sellar_bitacora"),
                            !esAuditor && esAdministrador && permisosUsuario.Contains("d15.marcar_cuentas_inactivas"),
                            !esAuditor && esAdministrador && permisosUsuario.Contains("d15.reclasificar_grupo_de_la_caja"),
                            !esAuditor && esAdministrador && permisosUsuario.Contains("d15.evaluar_reglas_de_cumplimiento"),
                            !esAuditor && esAdministrador && permisosUsuario.Contains("d15.devengar_interes_diario"),
                            !esAuditor && esAdministrador && permisosUsuario.Contains("d15.capitalizar_intereses"),
                            !esAuditor && esAdministrador && permisosUsuario.Contains("d15.generar_mora_y_debitar_cuotas_vencidas"),
                            !esAuditor && esAdministrador && permisosUsuario.Contains("d16.actualizar_version_y_migrar_la_base"));
                        break;
                }
            }

            EstaAutenticado = true;
            UsuarioAutenticado = sesion.NombreUsuario;
            MensajeEstado = _canal?.ObtenerEstadoActual().MensajeEstado;
            Pantallas = pantallasAutorizadas;
            PantallaActiva = pantallasAutorizadas.FirstOrDefault();
        });
    }

    private void ActualizarEstadoCanal()
    {
        if (_canal is null || Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        var estado = _canal.ObtenerEstadoActual();
        if (Dispatcher.UIThread.CheckAccess())
        {
            AplicarEstado(estado);
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (Volatile.Read(ref _liberado) == 0 && _canal is not null)
            {
                AplicarEstado(_canal.ObtenerEstadoActual());
            }
        });
    }

    private void AplicarEstado(EstadoCanalServicio estado)
    {
        if (estado.MensajeEstado is not null || string.Equals(MensajeEstado, _mensajeEstadoCanal, StringComparison.Ordinal))
        {
            MensajeEstado = estado.MensajeEstado;
        }

        _mensajeEstadoCanal = estado.MensajeEstado;
        CapturaHabilitada = estado.PuedeIniciarNuevaCaptura;
    }
}
