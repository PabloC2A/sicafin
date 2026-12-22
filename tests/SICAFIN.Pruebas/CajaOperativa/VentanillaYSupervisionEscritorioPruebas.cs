using System.Net.Http;
using System.Text;
using Google.Protobuf;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Escritorio")]
public sealed class VentanillaYSupervisionEscritorioPruebas
{
    [Fact]
    public Task CambiarUsuarioLimpiaElBuscadorDeSociosParaCargos() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaCobrosVentanillaViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.BuscadorSocioCargos.Texto = "Socio de la sesión anterior";
        Assert.NotEmpty(modelo.BusquedaSocioCargos);

        modelo.CambiarUsuario(Guid.CreateVersion7());

        Assert.Empty(modelo.BuscadorSocioCargos.Texto);
        Assert.Empty(modelo.BusquedaSocioCargos);
        return Task.CompletedTask;
    });

    [Fact]
    public Task SeparacionRoles_CajeroSupervisorRepresentanteYAuditorRespetanPermisos() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using (var compCajero = new Composicion(new TransporteAcceso(
                "CAJERO",
                "d1.abrir_turno", "d1.cerrar_turno_con_arqueo", "d1.depositar_ahorro",
                "d1.retirar_ahorro", "d1.transferir_entre_cuentas", "d1.cobrar_cuota_de_credito",
                "d1.cobrar_cargo_del_socio", "d1.mover_efectivo_con_la_boveda", "d3.liquidar_haberes")))
            {
                await AutenticarAsync(compCajero);
                var pantallas = compCajero.ModeloPrincipal.Pantallas;
                Assert.Contains(pantallas, p => p is PantallaTurnosCajaViewModel);
                Assert.Contains(pantallas, p => p is PantallaOperacionesAhorroViewModel);
                Assert.False(Assert.Single(pantallas.OfType<PantallaAperturaAhorroViewModel>()).PuedeEditar);
                Assert.Contains(pantallas, p => p is PantallaCobrosVentanillaViewModel);
                Assert.Contains(pantallas, p => p is PantallaMovimientosBovedaViewModel);
                var socios = Assert.Single(pantallas.OfType<PantallaSociosViewModel>());
                Assert.False(socios.PuedeGestionarPersona);
                Assert.False(socios.PuedeLiquidarHaberes);
                Assert.True(socios.PuedePagarLiquidacion);
                Assert.DoesNotContain(pantallas, p => p is PantallaSupervisionCajaViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaBloqueosCuentaViewModel);
            }

            using (var compSupervisor = new Composicion(new TransporteAcceso(
                "SUPERVISOR",
                "d2.aprobar_operacion_con_doble_firma", "d2.hacer_arqueo_sorpresivo",
                "d2.revertir_transaccion", "d2.anular_desembolso")))
            {
                await AutenticarAsync(compSupervisor);
                var pantallas = compSupervisor.ModeloPrincipal.Pantallas;
                var supervision = Assert.Single(pantallas.OfType<PantallaSupervisionCajaViewModel>());
                Assert.True(supervision.PuedeDobleFirma);
                Assert.True(supervision.PuedeArqueoSorpresivo);
                Assert.True(supervision.PuedeRevertir);
                Assert.True(supervision.PuedeAnularDesembolso);
                Assert.DoesNotContain(pantallas, p => p is PantallaTurnosCajaViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaOperacionesAhorroViewModel);
            }

            using (var compRep = new Composicion(new TransporteAcceso(
                "REPRESENTANTE_LEGAL",
                "d3.aplicar_orden_judicial_a_una_cuenta")))
            {
                await AutenticarAsync(compRep);
                Assert.Contains(compRep.ModeloPrincipal.Pantallas, p => p is PantallaBloqueosCuentaViewModel);
                Assert.DoesNotContain(compRep.ModeloPrincipal.Pantallas, p => p is PantallaTurnosCajaViewModel);
            }

            using (var compAuditor = new Composicion(new TransporteAcceso(
                "AUDITOR",
                "d1.abrir_turno", "d2.aprobar_operacion_con_doble_firma",
                "d2.revertir_transaccion", "d3.registrar_persona", "d3.aplicar_orden_judicial_a_una_cuenta")))
            {
                await AutenticarAsync(compAuditor);
                var pantallas = compAuditor.ModeloPrincipal.Pantallas;
                Assert.DoesNotContain(pantallas, p => p is PantallaTurnosCajaViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaSupervisionCajaViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaSociosViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaBloqueosCuentaViewModel);
            }
        });

    [Fact]
    public Task RecorridoCompleto_SocioHastaVentanillaDobleFirmaYSupervision() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFlujoCompleto();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-flujo-completo");
            var actorId = Guid.CreateVersion7();

            // 1. Secretario admite socio y abre cuenta de ahorro
            using var socios = new PantallaAdmisionSocioViewModel(canal);
            socios.CambiarUsuario(actorId);
            socios.AdmisionPersonaId = Guid.CreateVersion7().ToString("D");
            socios.AdmisionVinculoId = Guid.CreateVersion7().ToString("D");
            socios.AdmisionPoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            await using (var s = new MemoryStream(Encoding.UTF8.GetBytes("solicitud-pdf")))
            {
                await socios.CargarSolicitudAdmisionAsync("solicitud.pdf", s, TestContext.Current.CancellationToken);
            }

            await using (var ev = new MemoryStream(Encoding.UTF8.GetBytes("evidencia-pdf")))
            {
                await socios.CargarEvidenciaAdmisionAsync("evidencia.pdf", ev, TestContext.Current.CancellationToken);
            }

            await socios.AdmitirSocioCommand.ExecuteAsync(null);
            Assert.Equal(transporte.SocioId, canal.Operativo.UltimoSocioId);

            using var apertura = new PantallaAperturaAhorroViewModel(canal);
            new ConstructorSesionEscritorio()
                .ConUsuario(actorId, "Secretaría")
                .ConCapacidades(CatalogoPermisos.AbrirCuentaDeAhorro)
                .PrepararPantalla(apertura);
            await apertura.AbrirFormularioAperturaCommand.ExecuteAsync(null);
            await apertura.AbrirCuentaCommand.ExecuteAsync(null);
            Assert.Equal(transporte.CuentaAhorroId, canal.Operativo.UltimaCuentaAhorroId);

            // 2. Cajero abre turno, deposita y solicita retiro que requiere doble firma
            using var turnos = new PantallaTurnosCajaViewModel(canal);
            turnos.CambiarUsuario(actorId);
            await turnos.CargarCajasCommand.ExecuteAsync(null);
            Assert.Single(turnos.CajasDisponibles);
            turnos.SaldoInicialTexto = "100.00";
            await turnos.AbrirTurnoCommand.ExecuteAsync(null);
            Assert.Equal(transporte.TurnoId, canal.Operativo.TurnoActivoId);

            using var ops = new PantallaOperacionesAhorroViewModel(canal);
            ops.CambiarUsuario(actorId);
            ops.PrecargarDesdeSesionCommand.Execute(null);
            await ops.ConsultarCuentaDepositoCommand.ExecuteAsync(null);
            ops.MontoDepositoTexto = "50.00";
            await ops.DepositarCommand.ExecuteAsync(null);
            await ops.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Depósito confirmado", ops.Mensaje);

            await ops.ConsultarCuentaRetiroCommand.ExecuteAsync(null);
            ops.MontoRetiroTexto = "400.00";
            await ops.RetirarCommand.ExecuteAsync(null);
            await ops.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("doble firma", ops.ResumenResultadoRetiro);
            Assert.Equal(transporte.SolicitudAprobacionId, canal.Operativo.UltimaSolicitudAprobacionId);

            // 3. Supervisor consulta y aprueba la solicitud de doble firma
            using var sup = new PantallaSupervisionCajaViewModel(canal);
            sup.CambiarUsuario(Guid.CreateVersion7());
            sup.PrecargarDesdeSesionCommand.Execute(null);
            var solicitudOriginal = sup.SolicitudId;
            sup.SolicitudId = solicitudOriginal.ToUpperInvariant();
            await sup.ConsultarSolicitudCommand.ExecuteAsync(null);
            Assert.Contains("Pendiente", sup.ResumenSolicitud);

            sup.SolicitudId = Guid.CreateVersion7().ToString("D");
            sup.ConfirmarAprobacionCommand.Execute(null);
            Assert.Empty(sup.ResumenSolicitud);
            Assert.False(sup.MostrarFormularioFlotante);

            sup.SolicitudId = solicitudOriginal;
            await sup.ConsultarSolicitudCommand.ExecuteAsync(null);
            sup.ConfirmarAprobacionCommand.Execute(null);
            Assert.IsType<FormularioResolverDobleFirma>(sup.ModeloFormularioFlotante);
            await sup.AprobarSolicitudCommand.ExecuteAsync(null);
            Assert.False(sup.MostrarFormularioFlotante);
            Assert.Contains("Aprobada", sup.ResumenResolucion);

            // 4. Cajero ejecuta retiro aprobado, transferencia, cobros y movimiento con bóveda
            await ops.RetirarCommand.ExecuteAsync(null);
            await ops.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Retiro confirmado", ops.Mensaje);

            ops.CuentaDestino = "AHO-0002";
            await ops.ConsultarOrigenTransferenciaCommand.ExecuteAsync(null);
            await ops.ConsultarDestinoTransferenciaCommand.ExecuteAsync(null);
            ops.MontoTransferenciaTexto = "25.00";
            await ops.TransferirCommand.ExecuteAsync(null);
            await ops.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Transferencia confirmada", ops.Mensaje);

            using var cobros = new PantallaCobrosVentanillaViewModel(canal);
            cobros.CambiarUsuario(actorId);
            cobros.PrecargarTurnoCommand.Execute(null);
            cobros.BusquedaCredito = "CRE-001";
            await cobros.BuscarCreditoCommand.ExecuteAsync(null);
            Assert.Equal(8, cobros.PaginadorCuotas.Elementos.Count);
            Assert.Equal(2, cobros.PaginadorCuotas.TotalPaginas);
            cobros.MontoCuotaTexto = "35.00";
            await cobros.CobrarCuotaCommand.ExecuteAsync(null);
            Assert.Contains("Cobro de cuota confirmado", cobros.Mensaje);

            cobros.BusquedaSocioCargos = "SOC-001";
            await cobros.BuscarCargosSocioCommand.ExecuteAsync(null);
            cobros.CargoSeleccionado = Assert.Single(cobros.PaginadorCargos.Elementos);
            transporte.DemorarSiguienteConsultaCargo();
            cobros.BusquedaSocioCargos = "SOC-002";
            var consultaAtrasada = cobros.BuscarCargosSocioCommand.ExecuteAsync(null);
            await transporte.ConsultaCargoIniciada.Task;
            Assert.True(cobros.PuedeBuscarSocioCargos);
            cobros.BuscadorSocioCargos.Texto = "SOC-003";
            transporte.LiberarConsultaCargo();
            await consultaAtrasada;
            Assert.Empty(cobros.PaginadorCargos.Elementos);
            Assert.Empty(cobros.ResumenSocioCargos);
            cobros.BusquedaSocioCargos = "SOC-001";
            await cobros.BuscarCargosSocioCommand.ExecuteAsync(null);
            cobros.CargoSeleccionado = Assert.Single(cobros.PaginadorCargos.Elementos);
            Assert.NotEmpty(cobros.CargoSocioId);
            cobros.BuscadorSocioCargos.Texto = "SOC-002";
            Assert.Null(cobros.CargoSeleccionado);
            Assert.Empty(cobros.CargoSocioId);
            Assert.Empty(cobros.PaginadorCargos.Elementos);
            Assert.Empty(cobros.ResumenSocioCargos);
            cobros.BusquedaSocioCargos = "SOC-001";
            await cobros.BuscarCargosSocioCommand.ExecuteAsync(null);
            cobros.CargoSeleccionado = Assert.Single(cobros.PaginadorCargos.Elementos);
            await cobros.CobrarCargoCommand.ExecuteAsync(null);
            Assert.Contains("Cargo cobrado", cobros.Mensaje);

            using var boveda = new PantallaMovimientosBovedaViewModel(canal);
            boveda.CambiarUsuario(actorId);
            boveda.PrecargarDesdeSesionCommand.Execute(null);
            boveda.Sentido = boveda.Sentidos[0];
            boveda.MontoTexto = "200.00";
            await boveda.RegistrarMovimientoCommand.ExecuteAsync(null);
            Assert.Contains("Dotación de efectivo", boveda.ResumenMovimiento);

            // 5. Supervisor realiza arqueo sorpresivo, reverso y anulación de desembolso
            sup.Denominaciones[0].CantidadTexto = "3";
            await sup.PrevisualizarSorpresivoCommand.ExecuteAsync(null);
            sup.TestigoSorpresivoId = Guid.CreateVersion7().ToString("D");
            sup.PoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            await using (var s = new MemoryStream(Encoding.UTF8.GetBytes("acta-sorpresiva")))
            {
                await sup.CargarActaSorpresivaAsync("acta-sorpresiva.pdf", s, TestContext.Current.CancellationToken);
            }

            await sup.CerrarArqueoSorpresivoCommand.ExecuteAsync(null);
            Assert.Contains("Turno abierto", sup.ResumenArqueoSorpresivo);

            sup.TransaccionOriginalId = transporte.TransaccionId;
            sup.MotivoReverso = "Error operativo verificado";
            await sup.RevertirTransaccionCommand.ExecuteAsync(null);
            Assert.Contains("revertida", sup.Mensaje);

            var creditoParaAnular = new SICAFIN.Escritorio.Controles.OpcionBusquedaCredito(
                Guid.CreateVersion7().ToString("D"), "OP-CAJA", "Titular", "****1234", "Vigente", "$ 0,00", "OP-CAJA · Titular · $ 0,00");
            await sup.BuscadorCreditoAnulacion.SeleccionarAsync(creditoParaAnular);
            Assert.Equal(creditoParaAnular.CreditoId, sup.CreditoAnularId);
            Assert.Equal(creditoParaAnular.Etiqueta, sup.ResumenCreditoAnular);
            sup.MotivoAnulacion = "Solicitud desistida antes de cobro";
            await sup.AnularDesembolsoCommand.ExecuteAsync(null);
            Assert.Contains("anulado", sup.Mensaje);

            // 6. Cajero previsualiza arqueo y cierra turno definitivamente
            turnos.Denominaciones[0].CantidadTexto = "1";
            await turnos.CalcularArqueoCommand.ExecuteAsync(null);
            turnos.PoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            await using (var s = new MemoryStream(Encoding.UTF8.GetBytes("acta-cierre")))
            {
                await turnos.CargarActaAsync("acta-cierre.pdf", s, TestContext.Current.CancellationToken);
            }

            await turnos.CerrarTurnoConArqueoCommand.ExecuteAsync(null);
            Assert.Contains("Turno cerrado", turnos.Mensaje);
            Assert.Null(canal.Operativo.TurnoActivoId);
        });

    [Theory]
    [InlineData("1.5")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("")]
    public Task Arqueos_RechazanCantidadesInvalidasSinEnviarAlServidor(string cantidad) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFlujoCompleto();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-flujo-completo");
            var actor = Guid.CreateVersion7();
            using var turnos = new PantallaTurnosCajaViewModel(canal);
            turnos.CambiarUsuario(actor);
            turnos.TurnoCierreId = transporte.TurnoId;
            turnos.PoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            await using var acta = new MemoryStream(Encoding.UTF8.GetBytes("acta-prueba"));
            await turnos.CargarActaAsync("acta.pdf", acta, TestContext.Current.CancellationToken);
            turnos.Denominaciones[0].CantidadTexto = cantidad;

            using var supervision = new PantallaSupervisionCajaViewModel(canal);
            supervision.CambiarUsuario(actor);
            supervision.TurnoSorpresivoId = transporte.TurnoId;
            supervision.TestigoSorpresivoId = Guid.CreateVersion7().ToString("D");
            supervision.PoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            await using var actaSorpresiva = new MemoryStream(Encoding.UTF8.GetBytes("acta-prueba"));
            await supervision.CargarActaSorpresivaAsync("acta.pdf", actaSorpresiva, TestContext.Current.CancellationToken);
            supervision.Denominaciones[0].CantidadTexto = cantidad;

            await turnos.CalcularArqueoCommand.ExecuteAsync(null);
            await turnos.CerrarTurnoConArqueoCommand.ExecuteAsync(null);
            await supervision.PrevisualizarSorpresivoCommand.ExecuteAsync(null);
            await supervision.CerrarArqueoSorpresivoCommand.ExecuteAsync(null);

            Assert.Empty(transporte.Metodos);
            Assert.Contains(turnos.Denominaciones[0].Etiqueta, turnos.Mensaje);
            Assert.Contains(supervision.Denominaciones[0].Etiqueta, supervision.Mensaje);
        });

    [Fact]
    public Task OperacionesDeAhorro_NoEnvianUnaCuentaDistintaDeLaConsultada() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFlujoCompleto();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-flujo-completo");
            using var operaciones = new PantallaOperacionesAhorroViewModel(canal);
            operaciones.CambiarUsuario(Guid.CreateVersion7());

            operaciones.CuentaDeposito = "AHO-0001";
            await operaciones.ConsultarCuentaDepositoCommand.ExecuteAsync(null);
            Assert.NotEmpty(operaciones.ResumenCuentaDeposito);
            operaciones.CuentaDeposito = "AHO-0003";
            operaciones.MontoDepositoTexto = "25.00";
            await operaciones.DepositarCommand.ExecuteAsync(null);
            Assert.DoesNotContain("DepositarAhorro", transporte.Metodos);
            Assert.Empty(operaciones.ResumenCuentaDeposito);

            operaciones.CuentaRetiro = "AHO-0001";
            await operaciones.ConsultarCuentaRetiroCommand.ExecuteAsync(null);
            Assert.NotEmpty(operaciones.ResumenCuentaRetiro);
            operaciones.CuentaRetiro = "AHO-0003";
            operaciones.MontoRetiroTexto = "25.00";
            await operaciones.RetirarCommand.ExecuteAsync(null);
            Assert.DoesNotContain("RetirarAhorro", transporte.Metodos);
            Assert.Empty(operaciones.ResumenCuentaRetiro);

            operaciones.CuentaOrigen = "AHO-0001";
            operaciones.CuentaDestino = "AHO-0002";
            await operaciones.ConsultarOrigenTransferenciaCommand.ExecuteAsync(null);
            await operaciones.ConsultarDestinoTransferenciaCommand.ExecuteAsync(null);
            Assert.NotEmpty(operaciones.ResumenCuentaDestino);
            operaciones.CuentaDestino = "AHO-0003";
            operaciones.MontoTransferenciaTexto = "25.00";
            await operaciones.TransferirCommand.ExecuteAsync(null);
            Assert.DoesNotContain("TransferirEntreCuentas", transporte.Metodos);
            Assert.Empty(operaciones.ResumenCuentaDestino);
        });

    private static async Task AutenticarAsync(Composicion comp)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(comp.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "operador.prueba";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(comp.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    private sealed class TransporteAcceso(string rol, params string[] permisos) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/IniciarSesion", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var resp = ContratosGrpcPrueba.Crear(
                "ControlAcceso.IniciarSesionRespuesta",
                ("exito", true),
                ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                ("usuario_id", Guid.CreateVersion7().ToString("D")),
                ("nombre_usuario", "operador.prueba"),
                ("token_sesion", "token-prueba"));
            ContratosGrpcPrueba.AgregarTextos(resp, "roles", rol);
            ContratosGrpcPrueba.AgregarTextos(resp, "permisos", permisos);
            ContratosGrpcPrueba.AplicarCapacidades(resp);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(resp));
        }
    }

    private sealed class TransporteFlujoCompleto : HttpMessageHandler
    {
        private TaskCompletionSource? _consultaCargoIniciada;
        private TaskCompletionSource? _liberarConsultaCargo;
        public TaskCompletionSource ConsultaCargoIniciada => _consultaCargoIniciada?.Task.IsCompleted == true
            ? _consultaCargoIniciada
            : _consultaCargoIniciada ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void DemorarSiguienteConsultaCargo()
        {
            _consultaCargoIniciada = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _liberarConsultaCargo = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        public void LiberarConsultaCargo() => _liberarConsultaCargo?.TrySetResult();
        private bool _retiroAutorizado;
        public List<string> Metodos { get; } = [];
        public string SocioId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaAhorroId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaDestinoId { get; } = Guid.CreateVersion7().ToString("D");
        public string CajaId { get; } = Guid.CreateVersion7().ToString("D");
        public string TurnoId { get; } = Guid.CreateVersion7().ToString("D");
        public string SolicitudAprobacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string TransaccionId { get; } = Guid.CreateVersion7().ToString("D");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var metodo = request.RequestUri!.Segments[^1];
            Metodos.Add(metodo);
            if (metodo == "ConsultarCargosSocio" && _liberarConsultaCargo is { } liberacion)
            {
                _consultaCargoIniciada!.TrySetResult();
                await liberacion.Task;
                _liberarConsultaCargo = null;
            }
            var esDestino = false;
            if (metodo == "ConsultarCuentaTransferencia")
            {
                var payload = await request.Content!.ReadAsByteArrayAsync(ct);
                var consulta = ContratosGrpcPrueba.LeerSolicitud("CajaOperativa.ConsultarCuentaTransferenciaSolicitud", payload);
                esDestino = ContratosGrpcPrueba.Campo<string>(consulta, "numero_cuenta") == "AHO-0002";
            }

            IMessage resp = metodo switch
            {
                "AdmitirSocio" => ContratosGrpcPrueba.Crear(
                    "Socios.AdmitirSocioRespuesta",
                    ("exito", true),
                    ("socio", ContratosGrpcPrueba.Crear("Socios.SocioResumen", ("socio_id", SocioId), ("numero_socio", "SOC-001"), ("estado", "ACTIVO")))),
                "ListarOfertasAhorro" => ContratosGrpcPrueba.OfertaAhorro(),
                "AbrirCuentaDeAhorro" => ContratosGrpcPrueba.Crear(
                    "Socios.AbrirCuentaDeAhorroRespuesta",
                    ("exito", true),
                    ("cuenta", ContratosGrpcPrueba.Crear(
                        "Socios.CuentaAhorroResumen",
                        ("cuenta_ahorro_id", CuentaAhorroId),
                        ("socio_id", SocioId),
                        ("numero_cuenta", "AHO-0001"),
                        ("estado", "ACTIVA"),
                        ("saldo_disponible_centavos", 0L),
                        ("fecha_apertura", "2026-12-07")))),
                "ListarCajasYTiposTransaccion" => CrearCajas(),
                "AbrirTurno" => ContratosGrpcPrueba.Crear(
                    "CajaOperativa.AbrirTurnoRespuesta",
                    ("exito", true),
                    ("turno_id", TurnoId),
                    ("caja_id", CajaId),
                    ("fecha", "2026-12-07"),
                    ("estado", "ABIERTO"),
                    ("saldo_sistema", Dinero(10000L))),
                "ConsultarCuentaDeposito" => ContratosGrpcPrueba.Crear(
                    "CajaOperativa.ConsultarCuentaDepositoRespuesta",
                    ("exito", true),
                    ("cuenta_ahorro_id", CuentaAhorroId),
                    ("numero_cuenta", "AHO-0001"),
                    ("nombre_titular", "Socio Prueba"),
                    ("identificacion_titular", "1710034065"),
                    ("estado_cuenta", "ACTIVA"),
                    ("saldo_disponible", Dinero(10000L))),
                "DepositarAhorro" => ContratosGrpcPrueba.Crear(
                    "CajaOperativa.DepositarAhorroRespuesta",
                    ("exito", true),
                    ("comprobante", "DEP-001"),
                    ("numero_asiento", "ASI-001"),
                    ("cuenta_ahorro_id", CuentaAhorroId),
                    ("numero_cuenta", "AHO-0001"),
                    ("saldo_resultante", Dinero(15000L))),
                "ConsultarCuentaRetiro" or "ConsultarCuentaTransferencia" => ContratosGrpcPrueba.Crear(
                    "CajaOperativa.ConsultarCuentaRetiroRespuesta",
                    ("exito", true),
                    ("cuenta_ahorro_id", esDestino ? CuentaDestinoId : CuentaAhorroId),
                    ("numero_cuenta", esDestino ? "AHO-0002" : "AHO-0001"),
                    ("nombre_titular", "Socio Prueba"),
                    ("estado_cuenta", "ACTIVA"),
                    ("saldo_contable", Dinero(15000L)),
                    ("saldo_bloqueado", Dinero(0L)),
                    ("monto_maximo_retirable", Dinero(15000L))),
                "RetirarAhorro" => ResponderRetiro(),
                "ConsultarSolicitud" => ContratosGrpcPrueba.Crear(
                    "Aprobaciones.ConsultarSolicitudAprobacionRespuesta",
                    ("solicitud", ContratosGrpcPrueba.Crear(
                        "Aprobaciones.SolicitudAprobacionContrato",
                        ("solicitud_id", SolicitudAprobacionId),
                        ("operacion", "D1.RetirarAhorro"),
                        ("estado", "PENDIENTE"),
                        ("monto_centavos", 40000L),
                        ("solicitante", "cajero.1"),
                        ("fecha_solicitud_utc", "2026-12-07T15:00:00Z")))),
                "ResolverSolicitud" => ResponderResolver(),
                "TransferirEntreCuentas" => ContratosGrpcPrueba.Crear(
                    "CajaOperativa.TransferirEntreCuentasRespuesta",
                    ("exito", true),
                    ("comprobante", "TRF-001"),
                    ("numero_asiento", "ASI-TRF-1"),
                    ("saldo_origen_resultante", Dinero(12500L)),
                    ("saldo_destino_resultante", Dinero(2500L))),
                "ConsultarCreditoCobro" => CrearCreditoCobro(),
                "CobrarCuotaCredito" => ContratosGrpcPrueba.Crear(
                    "CajaOperativa.CobrarCuotaCreditoRespuesta",
                    ("exito", true),
                    ("comprobante", "COB-001"),
                    ("numero_asiento", "ASI-COB-1"),
                    ("capital_imputado", Dinero(3000L)),
                    ("interes_imputado", Dinero(500L)),
                    ("mora_imputada", Dinero(0L))),
                "ConsultarCargosSocio" => CrearCargosSocio(),
                "CobrarCargoSocio" => ContratosGrpcPrueba.Crear(
                    "CajaOperativa.CobrarCargoSocioRespuesta",
                    ("exito", true),
                    ("comprobante", "CAR-001"),
                    ("numero_asiento", "ASI-CAR-1"),
                    ("saldo_pendiente_resultante", Dinero(0L)),
                    ("estado_cargo_resultante", "PAGADO")),
                "MoverEfectivoConLaBoveda" => ContratosGrpcPrueba.Crear(
                    "CajaOperativa.MoverEfectivoConLaBovedaRespuesta",
                    ("exito", true),
                    ("sentido", "DOTACION"),
                    ("comprobante", "BOV-001"),
                    ("numero_asiento", "ASI-BOV-1"),
                    ("saldo_turno_resultante", Dinero(30000L)),
                    ("limite_efectivo_caja", Dinero(500000L))),
                "ArquearSorpresivo" => ContratosGrpcPrueba.Crear(
                    "Aprobaciones.ArquearSorpresivoRespuesta",
                    ("exito", true),
                    ("caja_id", CajaId),
                    ("turno_id", TurnoId),
                    ("total_sistema", Dinero(30000L)),
                    ("total_fisico", Dinero(30000L)),
                    ("diferencia", Dinero(0L)),
                    ("resultado", "CUADRADO")),
                "CerrarArqueoSorpresivo" => ContratosGrpcPrueba.Crear(
                    "Aprobaciones.CerrarArqueoSorpresivoRespuesta",
                    ("exito", true),
                    ("arqueo_id", Guid.CreateVersion7().ToString("D")),
                    ("estado_turno", "ABIERTO"),
                    ("resultado", "CUADRADO"),
                    ("diferencia", Dinero(0L))),
                "RevertirTransaccion" => ContratosGrpcPrueba.Crear(
                    "Aprobaciones.RevertirTransaccionRespuesta",
                    ("exito", true),
                    ("comprobante_reverso", "REV-001"),
                    ("numero_asiento_reverso", "ASI-REV-1"),
                    ("tipo_compensacion", "EFECTIVO"),
                    ("valor", Dinero(2500L))),
                "AnularDesembolso" => ContratosGrpcPrueba.Crear(
                    "Aprobaciones.AnularDesembolsoRespuesta",
                    ("exito", true),
                    ("comprobante_anulacion", "ANU-001"),
                    ("numero_asiento", "ASI-ANU-1"),
                    ("valor_neto_debitado", Dinero(10000L)),
                    ("estado_credito_resultante", "ANULADO")),
                "ArquearTurno" => ContratosGrpcPrueba.Crear(
                    "CajaOperativa.ArquearTurnoRespuesta",
                    ("exito", true),
                    ("turno_id", TurnoId),
                    ("total_sistema", Dinero(10000L)),
                    ("total_fisico", Dinero(10000L)),
                    ("diferencia", Dinero(0L)),
                    ("resultado", "CUADRADO")),
                "CerrarTurnoConArqueo" => ContratosGrpcPrueba.Crear(
                    "CajaOperativa.CerrarTurnoConArqueoRespuesta",
                    ("exito", true),
                    ("estado_turno", "CERRADO"),
                    ("resultado", "CUADRADO"),
                    ("diferencia", Dinero(0L))),
                _ => throw new InvalidOperationException($"Operación no esperada: {metodo}"),
            };

            return ContratosGrpcPrueba.Enmarcar(resp);
        }

        private IMessage CrearCajas()
        {
            var resp = ContratosGrpcPrueba.Crear("ControlAcceso.ListarCajasYTiposTransaccionRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(
                resp,
                "cajas",
                ContratosGrpcPrueba.Crear("ControlAcceso.CajaDatosContrato", ("caja_id", CajaId), ("limite_efectivo", Dinero(500000L))));
            return resp;
        }

        private IMessage ResponderRetiro()
        {
            if (!_retiroAutorizado)
            {
                return ContratosGrpcPrueba.Crear(
                    "CajaOperativa.RetirarAhorroRespuesta",
                    ("exito", true),
                    ("pendiente_doble_firma", true),
                    ("solicitud_aprobacion_id", SolicitudAprobacionId));
            }

            return ContratosGrpcPrueba.Crear(
                "CajaOperativa.RetirarAhorroRespuesta",
                ("exito", true),
                ("comprobante", "RET-001"),
                ("numero_asiento", "ASI-RET-1"),
                ("saldo_resultante", Dinero(10000L)));
        }

        private IMessage ResponderResolver()
        {
            _retiroAutorizado = true;
            return ContratosGrpcPrueba.Crear(
                "Aprobaciones.ResolverSolicitudAprobacionRespuesta",
                ("solicitud_id", SolicitudAprobacionId),
                ("estado", "APROBADA"),
                ("fecha_resolucion_utc", "2026-12-07T15:05:00Z"));
        }

        private static IMessage CrearCreditoCobro()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "CajaOperativa.ConsultarCreditoCobroRespuesta",
                ("exito", true),
                ("nombre_titular", "Socio Prueba"),
                ("numero_operacion", "CRE-001"),
                ("estado_credito", "DESEMBOLSADO"),
                ("estado_cartera", "VIGENTE"),
                ("total_a_pagar", Dinero(3500L)));
            for (var i = 1; i <= 9; i++)
            {
                ContratosGrpcPrueba.Agregar(
                    resp,
                    "cuotas",
                    ContratosGrpcPrueba.Crear(
                        "CajaOperativa.CuotaPendienteCobroContrato",
                        ("cuota_id", Guid.CreateVersion7().ToString("D")),
                        ("numero", i),
                        ("vencimiento", $"2026-12-{Math.Min(i + 10, 28):D2}"),
                        ("capital", Dinero(3000L)),
                        ("interes", Dinero(500L)),
                        ("mora_pendiente", Dinero(0L)),
                        ("saldo_pendiente_total", Dinero(3500L)),
                        ("estado", "PENDIENTE")));
            }

            return resp;
        }

        private IMessage CrearCargosSocio()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "CajaOperativa.ConsultarCargosSocioRespuesta",
                ("exito", true),
                ("socio_id", SocioId),
                ("numero_socio", "SOC-001"),
                ("nombre_titular", "Socio Prueba"),
                ("estado_socio", "ACTIVO"));
            ContratosGrpcPrueba.Agregar(
                resp,
                "cargos",
                ContratosGrpcPrueba.Crear(
                    "CajaOperativa.CargoPendienteSocioContrato",
                    ("cargo_socio_id", Guid.CreateVersion7().ToString("D")),
                    ("codigo_concepto", "MULTA_ASAMBLEA"),
                    ("fecha", "2026-12-01"),
                    ("valor", Dinero(1000L)),
                    ("pagado", Dinero(0L)),
                    ("saldo_pendiente", Dinero(1000L)),
                    ("estado", "PENDIENTE")));
            return resp;
        }

        private static IMessage Dinero(long centavos) =>
            ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", centavos));
    }
}
