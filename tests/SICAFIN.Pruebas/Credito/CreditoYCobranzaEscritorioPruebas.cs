using System.Net.Http;
using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.Socios;

namespace SICAFIN.Pruebas.Credito;

[Trait("Categoria", "Escritorio")]
public sealed class CreditoYCobranzaEscritorioPruebas
{
    [Fact]
    public async Task Comite_BuscadorGaranteSeleccionaSocioYResuelveTextoLibreNoSocio()
    {
        using var transporte = new SociosEscritorioPruebas.TransporteSocios();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.ConcederCredito);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaComiteYDesembolsoViewModel(canal));
        Assert.True(modelo.PuedeEditar);
        var opcion = new OpcionBusquedaSocio(
            transporte.PersonaId, transporte.SocioId, "S-001", "C", "0102030418", "Ana Pérez", "ACTIVO");

        await modelo.BuscadorGarante.SeleccionarAsync(opcion);

        Assert.Equal(transporte.SocioId, modelo.SocioGarantePropuestoId);
        Assert.Equal(opcion.Identificacion, modelo.IdentificacionGaranteBusqueda);
        Assert.Equal(opcion.Identificacion, modelo.BuscadorGarante.Texto);
        Assert.NotNull(modelo.GaranteEncontrado);
        Assert.True(modelo.GaranteEncontrado.EsSocio);
        Assert.Contains("Ana Pérez", modelo.ResumenGaranteBuscado);

        modelo.BuscadorGarante.Texto = "010203041";
        Assert.Empty(modelo.SocioGarantePropuestoId);
        Assert.Null(modelo.GaranteEncontrado);
        Assert.Empty(modelo.ResumenGaranteBuscado);

        await modelo.BuscadorGarante.BuscarTextoAsync("1710034065");

        Assert.Empty(modelo.SocioGarantePropuestoId);
        Assert.NotNull(modelo.GaranteEncontrado);
        Assert.False(modelo.GaranteEncontrado.EsSocio);
        Assert.Equal("1710034065", modelo.IdentificacionGaranteBusqueda);
        Assert.Empty(modelo.ResumenGaranteBuscado);
        Assert.Equal(TipoNotificacion.Advertencia, modelo.TipoMensajeActual);
        Assert.Contains("aún no está admitida como socio", modelo.Mensaje);
    }

    [Fact]
    public async Task Comite_SeleccionDePersonaSinSocioAdvierteYLimpiaElGarante()
    {
        using var transporte = new SociosEscritorioPruebas.TransporteSocios();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.ConcederCredito);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaComiteYDesembolsoViewModel(canal));
        var opcion = new OpcionBusquedaSocio(
            transporte.PersonaId, transporte.SocioId, "S-001", "C", "0102030418", "Ana Pérez", "ACTIVO");
        await modelo.BuscadorGarante.SeleccionarAsync(opcion);

        await modelo.BuscadorGarante.SeleccionarAsync(opcion with { SocioId = string.Empty });

        Assert.Empty(modelo.SocioGarantePropuestoId);
        Assert.Null(modelo.GaranteEncontrado);
        Assert.Empty(modelo.BuscadorGarante.Texto);
        Assert.Empty(modelo.IdentificacionGaranteBusqueda);
        Assert.Equal(TipoNotificacion.Advertencia, modelo.TipoMensajeActual);
        Assert.Contains("aún no está admitida como socio", modelo.Mensaje);
    }

    [Fact]
    public Task SeparacionRoles_OficialCreditoCajeroAuditorYSupervisorRespetanPermisos() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using (var compOficial = new Composicion(new TransporteAcceso(
                "OFICIAL_CREDITO",
                "d5.recibir_solicitud_de_credito", "d5.completar_expediente_de_credito",
                "d5.analizar_capacidad_de_pago", "d5.resolver_solicitud_en_comite",
                "d5.conceder_credito", "d5.desembolsar_credito",
                "d6.registrar_garantia", "d6.gestionar_cobranza", "d6.precancelar_credito")))
            {
                await AutenticarAsync(compOficial);
                var pantallas = compOficial.ModeloPrincipal.Pantallas;
                var solicitud = Assert.Single(pantallas.OfType<PantallaSolicitudCreditoViewModel>());
                Assert.True(solicitud.PuedeRecibirSolicitud);
                Assert.True(solicitud.PuedeCompletarExpediente);
                Assert.True(solicitud.PuedeAnalizarCapacidad);

                var comite = Assert.Single(pantallas.OfType<PantallaComiteYDesembolsoViewModel>());
                Assert.True(comite.PuedeComite);
                Assert.True(comite.PuedeConceder);
                Assert.True(comite.PuedeDesembolsar);

                Assert.Single(pantallas.OfType<PantallaGarantiasYGarantesViewModel>());

                var cobranza = Assert.Single(pantallas.OfType<PantallaCobranzaYPrecancelacionViewModel>());
                Assert.True(cobranza.PuedeConsultarMora);
                Assert.True(cobranza.PuedeGestionarCobranza);
                Assert.True(cobranza.PuedeSimularPrecancelacion);
                Assert.True(cobranza.PuedePrecancelar);
                Assert.True(cobranza.PuedeVerCobranza);
                Assert.True(cobranza.PuedeVerPrecancelacion);
            }

            using (var compCajero = new Composicion(new TransporteAcceso(
                "CAJERO",
                "d6.precancelar_credito")))
            {
                await AutenticarAsync(compCajero);
                var pantallas = compCajero.ModeloPrincipal.Pantallas;
                Assert.DoesNotContain(pantallas, p => p is PantallaSolicitudCreditoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaComiteYDesembolsoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaGarantiasYGarantesViewModel);

                var cobranza = Assert.Single(pantallas.OfType<PantallaCobranzaYPrecancelacionViewModel>());
                Assert.False(cobranza.PuedeConsultarMora);
                Assert.False(cobranza.PuedeGestionarCobranza);
                Assert.False(cobranza.PuedeVerCobranza);
                Assert.True(cobranza.PuedeSimularPrecancelacion);
                Assert.True(cobranza.PuedePrecancelar);
                Assert.True(cobranza.PuedeVerPrecancelacion);
                Assert.Equal(1, cobranza.IndicePestana);
            }

            using (var compAuditor = new Composicion(new TransporteAcceso(
                "AUDITOR",
                "d5.recibir_solicitud_de_credito", "d5.conceder_credito", "d5.desembolsar_credito",
                "d6.registrar_garantia", "d6.gestionar_cobranza", "d6.precancelar_credito")))
            {
                await AutenticarAsync(compAuditor);
                var pantallas = compAuditor.ModeloPrincipal.Pantallas;
                Assert.DoesNotContain(pantallas, p => p is PantallaSolicitudCreditoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaComiteYDesembolsoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaGarantiasYGarantesViewModel);

                var cobranza = Assert.Single(pantallas.OfType<PantallaCobranzaYPrecancelacionViewModel>());
                Assert.True(cobranza.PuedeConsultarMora);
                Assert.False(cobranza.PuedeGestionarCobranza);
                Assert.True(cobranza.PuedeVerCobranza);
                Assert.True(cobranza.PuedeSimularPrecancelacion);
                Assert.False(cobranza.PuedePrecancelar);
                Assert.True(cobranza.PuedeVerPrecancelacion);
            }

            using (var compSupervisor = new Composicion(new TransporteAcceso(
                "SUPERVISOR",
                "d2.aprobar_operacion_con_doble_firma")))
            {
                await AutenticarAsync(compSupervisor);
                var pantallas = compSupervisor.ModeloPrincipal.Pantallas;
                Assert.DoesNotContain(pantallas, p => p is PantallaSolicitudCreditoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaComiteYDesembolsoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaGarantiasYGarantesViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaCobranzaYPrecancelacionViewModel);
            }
        });

    [Fact]
    public Task RecorridoCompleto_DiecinueveOperacionesCreditoYCobranza() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteCreditoCompleto();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-fase3");
            var oficialId = Guid.CreateVersion7();
            canal.Operativo.UltimoSocioId = transporte.SocioId;
            canal.Operativo.TurnoActivoId = transporte.TurnoId;

            // --- Pantalla 1: Solicitud, expediente, análisis 5C y desistimiento (5 RPCs D5) ---
            using var solicitudVm = new PantallaSolicitudCreditoViewModel(canal);
            solicitudVm.CambiarUsuario(oficialId);
            solicitudVm.BuscadorSocio.Texto = "otro socio";
            solicitudVm.SocioId = transporte.SocioId;
            solicitudVm.BuscadorSocio.Texto = "otra búsqueda";
            Assert.Equal(string.Empty, solicitudVm.SocioId);
            solicitudVm.SocioId = transporte.SocioId;
            solicitudVm.ProductoId = transporte.ProductoId;
            solicitudVm.MontoTexto = "2500.00";
            solicitudVm.PlazoMesesTexto = "12";
            solicitudVm.Destino = "Capital de trabajo comercial";
            solicitudVm.CapacidadPagoTexto = "320.00";
            solicitudVm.CantidadGarantesTexto = "1";
            await solicitudVm.PresentarSolicitudCommand.ExecuteAsync(null);
            Assert.Equal(transporte.SolicitudId, canal.Operativo.UltimaSolicitudCreditoId);
            Assert.Contains(FormatosOperativos.ReferenciaCortaUuid(transporte.SolicitudId), solicitudVm.ResumenSolicitudRecibida);
            Assert.DoesNotContain(transporte.SolicitudId, solicitudVm.ResumenSolicitudRecibida);

            await solicitudVm.ConsultarExpedienteCommand.ExecuteAsync(null);
            var req = Assert.Single(solicitudVm.PaginadorFaltantes.Elementos);
            solicitudVm.RequisitoSeleccionado = req;
            Assert.Equal(req.RequisitoDocumentalId, solicitudVm.RequisitoDocumentalId);

            solicitudVm.TipoDocumento = solicitudVm.TiposDocumento[0];
            solicitudVm.ClasificacionDocumento = solicitudVm.ClasificacionesDocumento[0];
            solicitudVm.PoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            await using (var pdf = new MemoryStream(Encoding.UTF8.GetBytes("solicitud-firmada")))
            {
                await solicitudVm.CargarDocumentoExpedienteAsync("solicitud.pdf", pdf, TestContext.Current.CancellationToken);
            }
            Assert.Equal("solicitud.pdf", solicitudVm.NombreArchivoAdjunto);
            await solicitudVm.AdjuntarDocumentoCommand.ExecuteAsync(null);

            // Verificar que cambiar de sesión durante lectura de archivo descarta el adjunto previo.
            var lecturaIniciada = new TaskCompletionSource();
            var liberarLectura = new TaskCompletionSource();
            await using (var flujoLento = new StreamBloqueado(lecturaIniciada, liberarLectura.Task))
            {
                var tareaCarga = solicitudVm.CargarDocumentoExpedienteAsync("otro.pdf", flujoLento, TestContext.Current.CancellationToken);
                await lecturaIniciada.Task;
                solicitudVm.CambiarUsuario(Guid.CreateVersion7());
                liberarLectura.SetResult();
                await tareaCarga;
            }
            Assert.Equal(string.Empty, solicitudVm.NombreArchivoAdjunto);
            solicitudVm.CambiarUsuario(oficialId);

            var lecturaSeparada = new TaskCompletionSource();
            var liberarSeparada = new TaskCompletionSource();
            await using (var flujoSeparado = new StreamBloqueado(lecturaSeparada, liberarSeparada.Task))
            {
                var cargaSeparada = solicitudVm.CargarDocumentoExpedienteAsync("separado.pdf", flujoSeparado, TestContext.Current.CancellationToken);
                await lecturaSeparada.Task;
                solicitudVm.DesconectarSelectorArchivo();
                liberarSeparada.SetResult();
                await cargaSeparada;
            }
            Assert.Equal(string.Empty, solicitudVm.NombreArchivoAdjunto);

            solicitudVm.SolicitudAnalisisId = transporte.SolicitudId;
            solicitudVm.IngresosTexto = "1200.00";
            solicitudVm.GastosTexto = "550.00";
            solicitudVm.DeudasMensualesTexto = "100.00";
            solicitudVm.PuntajeCaracterTexto = "88";
            solicitudVm.PuntajeCapacidadTexto = "85";
            solicitudVm.PuntajeCapitalTexto = "80";
            solicitudVm.PuntajeColateralTexto = "90";
            solicitudVm.PuntajeCondicionesTexto = "84";
            solicitudVm.IncluirConsultaBuro = true;
            solicitudVm.BuroNombre = "EQUIFAX";
            solicitudVm.BuroFechaUtc = "2026-12-01T10:00:00Z";
            solicitudVm.BuroPuntajeTexto = "810";
            solicitudVm.BuroDeudaSistemaTexto = "100.00";
            solicitudVm.BuroMaxDiasMoraTexto = "0";
            await solicitudVm.AnalizarCapacidadCommand.ExecuteAsync(null);
            Assert.Contains("Aprobar", solicitudVm.ResumenAnalisis);

            solicitudVm.MotivoDesistimiento = "Socio solicita posponer trámite";
            await solicitudVm.DesistirSolicitudCommand.ExecuteAsync(null);

            // --- Pantalla 2: Comité, concesión, desembolso y anulación (5 RPCs D5) ---
            using var comiteVm = new PantallaComiteYDesembolsoViewModel(canal);
            comiteVm.CambiarUsuario(oficialId);
            comiteVm.PrecargarDesdeSesionCommand.Execute(null);
            Assert.Equal(transporte.SolicitudId, comiteVm.SolicitudComiteId);

            await comiteVm.PresentarAComiteCommand.ExecuteAsync(null);
            Assert.Contains("Comité de crédito", comiteVm.ResumenPresentacionComite);
            comiteVm.SolicitudComiteId = Guid.CreateVersion7().ToString("D");
            Assert.Equal(string.Empty, comiteVm.ResumenPresentacionComite);
            comiteVm.SolicitudComiteId = transporte.SolicitudId;
            await comiteVm.PresentarAComiteCommand.ExecuteAsync(null);

            comiteVm.SesionComiteId = Guid.CreateVersion7().ToString("D");
            comiteVm.NumeroResolucionComite = "RES-2026-041";
            comiteVm.TextoResolucionComite = "Se aprueba crédito productivo.";
            comiteVm.DignatarioVotoId = Guid.CreateVersion7().ToString("D");
            comiteVm.DecisionVotoActual = comiteVm.DecisionesVoto[0];
            comiteVm.AgregarVotoComiteCommand.Execute(null);
            await comiteVm.ResolverEnComiteCommand.ExecuteAsync(null);
            Assert.True(comiteVm.MostrarConfirmacion);
            Assert.DoesNotContain("ResolverSolicitudEnComite", transporte.Metodos);
            await comiteVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("RES-2026-041", comiteVm.ResumenResolucionComite);

            comiteVm.MetodoAmortizacion = comiteVm.MetodosAmortizacion[0];
            comiteVm.NumeroPagare = "PAG-2026-0099";
            comiteVm.CustodioPagare = "Gerencia General";
            comiteVm.ParroquiaDestinoId = "170150";
            comiteVm.SocioGarantePropuestoId = Guid.CreateVersion7().ToString("D");
            comiteVm.PctBloqueoGaranteTexto = "10.00";
            comiteVm.AgregarGarantePropuestoCommand.Execute(null);
            await comiteVm.ConcederCreditoCommand.ExecuteAsync(null);
            Assert.Equal(transporte.CreditoId, canal.Operativo.UltimoCreditoId);
            Assert.Equal(10, comiteVm.PaginadorTablaAmortizacion.Elementos.Count);
            Assert.Equal(2, comiteVm.PaginadorTablaAmortizacion.TotalPaginas);

            comiteVm.CanalDesembolso = comiteVm.CanalesDesembolso[0];
            comiteVm.CuentaAhorroDesembolsoId = transporte.CuentaAhorroId;
            comiteVm.BeneficiarioFinalLicitud = "Socio Titular";
            comiteVm.OrigenFondosLicitud = "Crédito productivo";
            comiteVm.DestinoFondosLicitud = "Inventario";
            comiteVm.DesembolsarCreditoCommand.Execute(null);
            Assert.True(comiteVm.MostrarConfirmacion);
            await comiteVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Equal(transporte.SolicitudAprobacionId, canal.Operativo.UltimaSolicitudAprobacionId);

            comiteVm.DesembolsarCreditoCommand.Execute(null);
            await comiteVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("COMP-DES-01", comiteVm.ResumenDesembolso);

            comiteVm.MotivoAnulacion = "Error en datos de entrega";
            comiteVm.AnularCreditoConcedidoCommand.Execute(null);
            Assert.True(comiteVm.MostrarConfirmacion);
            await comiteVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Anulado", comiteVm.ResumenAnulacion);

            // --- Pantalla 3: Garantías reales, revalúo, garantes y liberación (4 RPCs D6) ---
            using var garantiasVm = new PantallaGarantiasYGarantesViewModel(canal);
            garantiasVm.CambiarUsuario(oficialId);
            garantiasVm.PrecargarDesdeSesionCommand.Execute(null);
            garantiasVm.NumeroRegistro = "REG-HIP-101";
            garantiasVm.PersonaPropietariaId = transporte.SocioId;
            garantiasVm.DescripcionGarantia = "Terreno urbano 240 m2";
            garantiasVm.ValorAvaluoTexto = "18000.00";
            garantiasVm.ValorRealizacionTexto = "15000.00";
            garantiasVm.ValorCubiertoTexto = "2500.00";
            garantiasVm.FechaAvaluo = "2026-11-20";
            garantiasVm.Perito = "Ing. Perito Prueba";
            await garantiasVm.RegistrarGarantiaRealCommand.ExecuteAsync(null);
            Assert.Equal(transporte.GarantiaId, canal.Operativo.UltimaGarantiaId);
            var garantiaFila = Assert.Single(garantiasVm.PaginadorGarantias.Elementos);
            garantiasVm.AbrirRevaluarGarantiaCommand.Execute(garantiaFila);
            Assert.IsType<FormularioRevaluarGarantiaReal>(garantiasVm.ModeloFormularioFlotante);
            Assert.Equal(garantiaFila.GarantiaId, garantiasVm.GarantiaRevaluoId);
            Assert.False(garantiasVm.FormularioFlotanteEsLateral);

            garantiasVm.NuevoValorAvaluoTexto = "19500.00";
            garantiasVm.NuevoValorRealizacionTexto = "16200.00";
            garantiasVm.NuevaFechaAvaluo = "2026-12-01";
            garantiasVm.NuevoPerito = "Ing. Perito Actualizado";
            await garantiasVm.RevaluarGarantiaRealCommand.ExecuteAsync(null);
            Assert.Contains(transporte.GarantiaId[^8..].ToUpperInvariant(), garantiasVm.ResumenRevaluo);
            Assert.DoesNotContain(transporte.GarantiaId, garantiasVm.ResumenRevaluo);

            garantiasVm.SocioGaranteId = Guid.CreateVersion7().ToString("D");
            garantiasVm.PctBloqueoTexto = "125.00"; // > 100 % rechazado en cliente
            await garantiasVm.RegistrarGaranteCreditoCommand.ExecuteAsync(null);
            Assert.DoesNotContain("RegistrarGaranteCredito", transporte.Metodos);

            garantiasVm.PctBloqueoTexto = "15.50";
            await garantiasVm.RegistrarGaranteCreditoCommand.ExecuteAsync(null);
            Assert.Single(garantiasVm.PaginadorGarantes.Elementos);
            Assert.Equal(155_000L, transporte.UltimoPctBloqueoEnviado);

            garantiasVm.AbrirLiberarGarantiasCommand.Execute(null);
            Assert.IsType<FormularioLiberarGarantias>(garantiasVm.ModeloFormularioFlotante);
            Assert.Empty(garantiasVm.CreditoLiberacionId);
            var opcionLiberar = new SICAFIN.Escritorio.Controles.OpcionBusquedaCredito(
                transporte.CreditoId, "OP-001", "Socio", "****1234", "Cancelado", "$ 0,00", "OP-001 · Socio · $ 0,00");
            await garantiasVm.BuscadorCreditoLiberacion.SeleccionarAsync(opcionLiberar);
            garantiasVm.LiberarGarantiasCreditoCommand.Execute(null);
            Assert.True(garantiasVm.MostrarConfirmacion);
            await garantiasVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Garantías reales liberadas: 1", garantiasVm.ResumenLiberacion);

            // --- Pantalla 4: Mora, cobranza, diferimiento y precancelación (5 RPCs D6) ---
            using var cobranzaVm = new PantallaCobranzaYPrecancelacionViewModel(canal);
            cobranzaVm.CambiarUsuario(oficialId);
            await cobranzaVm.ConsultarMoraCommand.ExecuteAsync(null);
            Assert.Equal(8, cobranzaVm.PaginadorMora.Elementos.Count);
            Assert.Equal(2, cobranzaVm.PaginadorMora.TotalPaginas);

            var moraFila = cobranzaVm.PaginadorMora.Elementos[0];
            cobranzaVm.CreditoMoraSeleccionado = moraFila;
            Assert.Equal(moraFila.CreditoId, cobranzaVm.CreditoGestionId);
            Assert.Equal(moraFila.CreditoId, cobranzaVm.CreditoDiferimientoId);
            Assert.Equal(moraFila.CreditoId, cobranzaVm.CreditoPrecancelacion);
            Assert.Equal(moraFila.NumeroOperacion, cobranzaVm.NumeroOperacionPrecancelacion);

            cobranzaVm.CompromisoPago = "2026-12-15";
            await cobranzaVm.RegistrarGestionCobranzaCommand.ExecuteAsync(null);
            Assert.Equal(0L, transporte.UltimoCargoCobranzaEnviado);

            cobranzaVm.MedidaDiferimientoId = Guid.CreateVersion7().ToString("D");
            cobranzaVm.ResolucionDiferimientoId = Guid.CreateVersion7().ToString("D");
            cobranzaVm.DiasDiferimientoTexto = "30";
            cobranzaVm.EvaluacionAfectacionRealizada = true;
            cobranzaVm.TablaInformadaAlDeudor = true;
            cobranzaVm.AceptacionEscritaDeudor = false; // falta consentimiento escrito
            await cobranzaVm.DiferirCreditoCommand.ExecuteAsync(null);
            Assert.DoesNotContain("DiferirCredito", transporte.Metodos);

            cobranzaVm.AceptacionEscritaDeudor = true;
            await cobranzaVm.DiferirCreditoCommand.ExecuteAsync(null);
            Assert.Contains("Cuotas diferidas: 2", cobranzaVm.ResumenDiferimiento);

            cobranzaVm.PrecancelacionTotal = false;
            cobranzaVm.MontoAbonoCapitalTexto = "300.00";
            await cobranzaVm.SimularPrecancelacionCommand.ExecuteAsync(null);
            Assert.True(cobranzaVm.TieneSimulacionVigente);

            // Cambiar parámetros invalida la simulación previa y bloquea el envío directo.
            cobranzaVm.MontoAbonoCapitalTexto = "450.00";
            Assert.False(cobranzaVm.TieneSimulacionVigente);
            Assert.Empty(cobranzaVm.ResumenSimulacion);
            cobranzaVm.PrecancelarCreditoCommand.Execute(null);
            Assert.False(cobranzaVm.MostrarConfirmacion);
            Assert.DoesNotContain("PrecancelarCredito", transporte.Metodos);

            await cobranzaVm.SimularPrecancelacionCommand.ExecuteAsync(null);
            Assert.True(cobranzaVm.TieneSimulacionVigente);

            // Una confirmación ya abierta tampoco permite escribir sobre el crédito anterior.
            var operacionSimulada = cobranzaVm.NumeroOperacionPrecancelacion;
            var creditoSimulado = cobranzaVm.CreditoPrecancelacion;
            cobranzaVm.PrecancelarCreditoCommand.Execute(null);
            Assert.True(cobranzaVm.MostrarConfirmacion);
            Assert.DoesNotContain(transporte.CreditoId, cobranzaVm.ResumenConfirmacion);
            cobranzaVm.NumeroOperacionPrecancelacion = "OP-OTRA";
            Assert.False(cobranzaVm.MostrarConfirmacion);
            await cobranzaVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.DoesNotContain("PrecancelarCredito", transporte.Metodos);

            cobranzaVm.NumeroOperacionPrecancelacion = operacionSimulada;
            cobranzaVm.CreditoPrecancelacion = creditoSimulado;
            await cobranzaVm.SimularPrecancelacionCommand.ExecuteAsync(null);

            cobranzaVm.TurnoPrecancelacionId = transporte.TurnoId;
            cobranzaVm.BeneficiarioFinalLicitud = "Socio Titular";
            cobranzaVm.OrigenFondosLicitud = "Ingresos propios";
            cobranzaVm.DestinoFondosLicitud = "Cancelación anticipada";
            cobranzaVm.PrecancelarCreditoCommand.Execute(null);
            Assert.True(cobranzaVm.MostrarConfirmacion);
            await cobranzaVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Precancelación pendiente de doble firma", cobranzaVm.ResumenPrecancelacion);

            cobranzaVm.PrecancelarCreditoCommand.Execute(null);
            Assert.True(cobranzaVm.MostrarConfirmacion);
            await cobranzaVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("COMP-PREC-01", cobranzaVm.ResumenPrecancelacion);

            string[] rpcEsperados =
            [
                "PresentarSolicitudCredito",
                "ConsultarExpediente",
                "AdjuntarDocumento",
                "AnalizarCapacidadPago",
                "DesistirSolicitudCredito",
                "PresentarSolicitudAComite",
                "ResolverSolicitudEnComite",
                "ConcederCredito",
                "DesembolsarCredito",
                "AnularCreditoConcedido",
                "RegistrarGarantiaReal",
                "RevaluarGarantiaReal",
                "RegistrarGaranteCredito",
                "LiberarGarantiasCredito",
                "ListarCreditosEnMora",
                "RegistrarGestionCobranza",
                "DiferirCredito",
                "SimularPrecancelacion",
                "PrecancelarCredito",
            ];
            foreach (var rpc in rpcEsperados)
            {
                Assert.Contains(rpc, transporte.Metodos);
            }
        });

    [Theory]
    [InlineData(true, 560, 2)]
    [InlineData(true, 400, 1)]
    [InlineData(false, 560, 2)]
    [InlineData(false, 400, 1)]
    public Task PanelesCredito_AdaptanLaGrillaYVinculanLaFecha(bool garantia, int ancho, int columnas) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal =>
            {
                if (garantia)
                {
                    var modelo = new PantallaGarantiasYGarantesViewModel(canal);
                    return (modelo, new PanelRegistrarGarantiaReal { DataContext = new FormularioRegistrarGarantiaReal(modelo) });
                }

                var cobranza = new PantallaCobranzaYPrecancelacionViewModel(canal);
                return (cobranza, new PanelRegistrarGestionCobranza { DataContext = new FormularioRegistrarGestionCobranza(cobranza) });
            },
            vista =>
            {
                var grupos = vista.GetVisualDescendants().OfType<GrillaCamposAdaptativa>().ToArray();
                Assert.Equal(2, grupos.Length);
                Assert.All(grupos, grupo => Assert.Equal(columnas, grupo.ColumnDefinitions.Count));
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<SICAFIN.Escritorio.Controles.Formularios.CampoFecha>(
                    vista, garantia ? "Fecha de avalúo (DD/MM/AAAA) *" : "Fecha compromiso de pago (DD/MM/AAAA)");
            }, ancho, 690);

    [Fact]
    public Task ModalConfirmacionCredito_BloqueaCarcasaYCierraAlCancelar() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var comp = new Composicion(new TransporteAcceso(
                "OFICIAL_CREDITO",
                "d5.desembolsar_credito"));
            await AutenticarAsync(comp);

            var comiteVm = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaComiteYDesembolsoViewModel>());
            comp.ModeloPrincipal.AbrirPantallaCommand.Execute(comiteVm);
            comiteVm.CreditoDesembolsoId = Guid.CreateVersion7().ToString("D");
            comiteVm.CanalDesembolso = comiteVm.CanalesDesembolso[0];

            var ventana = comp.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var modal = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("ModalConfirmarOperacionCredito"));
                var barraSuperior = Assert.IsType<BarraSuperior>(ventana.FindControl<BarraSuperior>("BarraSuperiorPrincipal"));
                var barraLateral = Assert.Single(ventana.GetVisualDescendants().OfType<Control>(), c => c.Name == "BarraLateralPrincipal");

                Assert.False(modal.IsVisible);
                Assert.True(barraSuperior.IsEffectivelyEnabled);
                Assert.True(barraLateral.IsEffectivelyEnabled);

                comiteVm.DesembolsarCreditoCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                Assert.True(modal.IsVisible);
                Assert.False(barraSuperior.IsEffectivelyEnabled);
                Assert.False(barraLateral.IsEffectivelyEnabled);

                var resumen = Assert.Single(modal.GetVisualDescendants().OfType<Border>(),
                    control => control.Name == "ResumenOperacionCredito");
                Assert.Contains(resumen.GetVisualDescendants().OfType<SelectableTextBlock>(),
                    texto => texto.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(texto.Text));

                modal.RaiseEvent(new Avalonia.Input.KeyEventArgs
                {
                    RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent,
                    Key = Avalonia.Input.Key.Escape,
                });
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
        acceso.NombreUsuario = "oficial.prueba";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(comp.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    [Fact]
    public Task AperturaCargaMoraYAccionesVinculanElCreditoDeCadaFila() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteCreditoCompleto();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-cobranza-fase6");
            using var modelo = new PantallaCobranzaYPrecancelacionViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());

            var cargado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            modelo.PropertyChanged += (_, cambio) =>
            {
                if (cambio.PropertyName == nameof(modelo.TotalCreditosEnMora))
                {
                    cargado.TrySetResult();
                }
            };
            modelo.NotificarApertura();
            await cargado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Contains("ListarCreditosEnMora", transporte.Metodos);
            Assert.Equal(8, modelo.PaginadorMora.Elementos.Count);
            var paraGestion = modelo.PaginadorMora.Elementos[0];
            var paraDiferir = modelo.PaginadorMora.Elementos[1];

            modelo.AbrirGestionDeFilaCommand.Execute(paraGestion);
            Assert.IsType<FormularioRegistrarGestionCobranza>(modelo.ModeloFormularioFlotante);
            Assert.Equal(paraGestion.CreditoId, modelo.CreditoGestionId);
            modelo.CerrarFormularioFlotanteCommand.Execute(null);

            modelo.AbrirDiferimientoExtraordinarioCommand.Execute(paraDiferir);
            Assert.IsType<FormularioDiferimientoExtraordinario>(modelo.ModeloFormularioFlotante);
            Assert.Equal(paraDiferir.CreditoId, modelo.CreditoDiferimientoId);
            Assert.Contains(paraDiferir.NumeroOperacion, modelo.ResumenCreditoDiferimiento, StringComparison.Ordinal);
            Assert.DoesNotContain(paraDiferir.CreditoId, modelo.ResumenCreditoDiferimiento, StringComparison.OrdinalIgnoreCase);
            modelo.CerrarFormularioFlotanteCommand.Execute(null);

            modelo.AbrirPrecancelacionDeFilaCommand.Execute(paraDiferir);
            Assert.Equal(1, modelo.IndicePestana);
            Assert.Equal(paraDiferir.CreditoId, modelo.CreditoPrecancelacion);

            await modelo.PaginaSiguienteCommand.ExecuteAsync(null);
            Assert.Equal(2, modelo.PaginaActual);
            Assert.Equal(2, modelo.PaginadorMora.Elementos.Count);
            Assert.Empty(modelo.CreditoPrecancelacion);
            modelo.AbrirGestionDeFilaCommand.Execute(paraGestion);
            Assert.Null(modelo.ModeloFormularioFlotante);

            modelo.BusquedaMora = "SOC-003";
            await modelo.ConsultarMoraCommand.ExecuteAsync(null);
            Assert.Equal(1, modelo.PaginaActual);
            Assert.Equal("SOC-003", Assert.Single(modelo.PaginadorMora.Elementos).NumeroSocio);
            modelo.BusquedaMora = "SOC-999";
            await modelo.ConsultarMoraCommand.ExecuteAsync(null);
            Assert.True(modelo.MostrarMoraVacia);
            Assert.Empty(modelo.PaginadorMora.Elementos);
        });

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
                ("nombre_usuario", "oficial.prueba"),
                ("token_sesion", "token-prueba"));
            ContratosGrpcPrueba.AgregarTextos(resp, "roles", rol);
            ContratosGrpcPrueba.AgregarTextos(resp, "permisos", permisos);
            ContratosGrpcPrueba.AplicarCapacidades(resp);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(resp));
        }
    }

    private sealed class StreamBloqueado(TaskCompletionSource lecturaIniciada, Task liberar) : Stream
    {
        private bool _emitido;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_emitido)
            {
                return 0;
            }

            _emitido = true;
            lecturaIniciada.TrySetResult();
            await liberar.WaitAsync(cancellationToken);
            var payload = "archivo-sesion-anterior"u8;
            payload.CopyTo(buffer.Span);
            return payload.Length;
        }
    }

    private sealed class TransporteCreditoCompleto : HttpMessageHandler
    {
        private bool _desembolsoAutorizado;
        private bool _precancelacionAutorizada;
        public List<string> Metodos { get; } = [];
        public string SocioId { get; } = Guid.CreateVersion7().ToString("D");
        public string ProductoId { get; } = Guid.CreateVersion7().ToString("D");
        public string SolicitudId { get; } = Guid.CreateVersion7().ToString("D");
        public string ExpedienteId { get; } = Guid.CreateVersion7().ToString("D");
        public string CreditoId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaAhorroId { get; } = Guid.CreateVersion7().ToString("D");
        public string TurnoId { get; } = Guid.CreateVersion7().ToString("D");
        public string SolicitudAprobacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string GarantiaId { get; } = Guid.CreateVersion7().ToString("D");
        public long UltimoPctBloqueoEnviado { get; private set; }
        public long UltimoCargoCobranzaEnviado { get; private set; } = -1;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var metodo = request.RequestUri!.Segments[^1];
            Metodos.Add(metodo);
            var cuerpo = await request.Content!.ReadAsByteArrayAsync(ct);

            IMessage respuesta = metodo switch
            {
                "PresentarSolicitudCredito" => CrearPresentarSolicitud(),
                "ConsultarExpediente" => CrearExpediente(),
                "AdjuntarDocumento" => ContratosGrpcPrueba.Crear(
                    "Credito.AdjuntarDocumentoRespuesta",
                    ("exito", true),
                    ("documento", ContratosGrpcPrueba.Crear(
                        "Credito.DocumentoAdjuntadoContrato",
                        ("documento_credito_id", Guid.CreateVersion7().ToString("D")),
                        ("expediente_credito_id", ExpedienteId),
                        ("solicitud_id", SolicitudId),
                        ("estado_expediente", "ESTADO_EXPEDIENTE_CREDITO_COMPLETO")))),
                "AnalizarCapacidadPago" => ContratosGrpcPrueba.Crear(
                    "Credito.AnalizarCapacidadPagoRespuesta",
                    ("exito", true),
                    ("analisis", ContratosGrpcPrueba.Crear(
                        "Credito.AnalisisCapacidadPagoContrato",
                        ("solicitud_id", SolicitudId),
                        ("recomendacion", "RECOMENDACION_ANALISIS_APROBAR"),
                        ("estado_solicitud", "ESTADO_SOLICITUD_CREDITO_EN_ANALISIS"),
                        ("capacidad_pago_centavos", 55000L),
                        ("cuota_propuesta_centavos", 22000L),
                        ("ratio_endeudamiento_millonesimas", 400000L),
                        ("sobreendeudado", false),
                        ("socio_vinculado", false)))),
                "DesistirSolicitudCredito" => ContratosGrpcPrueba.Crear(
                    "Credito.DesistirSolicitudCreditoRespuesta",
                    ("exito", true),
                    ("solicitud", ContratosGrpcPrueba.Crear(
                        "Credito.SolicitudDesistidaContrato",
                        ("solicitud_id", SolicitudId),
                        ("estado_solicitud", "ESTADO_SOLICITUD_CREDITO_DESISTIDA")))),
                "PresentarSolicitudAComite" => ContratosGrpcPrueba.Crear(
                    "Credito.PresentarSolicitudAComiteRespuesta",
                    ("exito", true),
                    ("presentacion", ContratosGrpcPrueba.Crear(
                        "Credito.PresentacionComiteContrato",
                        ("solicitud_id", SolicitudId),
                        ("tipo_organo", "COMITE_CREDITO"),
                        ("firmas_requeridas", 3),
                        ("monto_centavos", 250000L),
                        ("riesgo_evaluado", "NORMAL"),
                        ("recomendacion_analisis", "RECOMENDACION_ANALISIS_APROBAR"),
                        ("expediente_completo", true)))),
                "ResolverSolicitudEnComite" => ContratosGrpcPrueba.Crear(
                    "Credito.ResolverSolicitudEnComiteRespuesta",
                    ("exito", true),
                    ("resolucion", ContratosGrpcPrueba.Crear(
                        "Credito.ResolucionSolicitudComiteContrato",
                        ("solicitud_id", SolicitudId),
                        ("sesion_id", Guid.CreateVersion7().ToString("D")),
                        ("numero_resolucion", "RES-2026-041"),
                        ("estado_solicitud", "ESTADO_SOLICITUD_CREDITO_APROBADA"),
                        ("votos_favor", 3),
                        ("votos_contra", 0),
                        ("abstenciones", 0)))),
                "ConcederCredito" => CrearCreditoConcedido(),
                "DesembolsarCredito" => CrearDesembolso(),
                "AnularCreditoConcedido" => ContratosGrpcPrueba.Crear(
                    "Credito.AnularCreditoConcedidoRespuesta",
                    ("exito", true),
                    ("credito", ContratosGrpcPrueba.Crear(
                        "Credito.CreditoAnuladoContrato",
                        ("credito_id", CreditoId),
                        ("numero_operacion", "OP-2026-0001"),
                        ("estado_credito", "ANULADO"),
                        ("bloqueos_liberados", 1),
                        ("monto_bloqueos_liberados_centavos", 25000L)))),
                "RegistrarGarantiaReal" => ContratosGrpcPrueba.Crear(
                    "Cobranza.RegistrarGarantiaRealRespuesta",
                    ("exito", true),
                    ("garantia", ContratosGrpcPrueba.Crear(
                        "Cobranza.GarantiaRealRegistradaContrato",
                        ("credito_id", CreditoId),
                        ("garantia_id", GarantiaId),
                        ("tipo", "A12"),
                        ("numero_registro", "REG-HIP-101"),
                        ("valor_avaluo", Dinero(1800000L)),
                        ("valor_realizacion", Dinero(1500000L)),
                        ("valor_cubierto", Dinero(250000L)),
                        ("fecha_avaluo", "2026-11-20"),
                        ("perito", "Ing. Perito Prueba"),
                        ("desde", "2026-12-01")))),
                "RevaluarGarantiaReal" => ContratosGrpcPrueba.Crear(
                    "Cobranza.RevaluarGarantiaRealRespuesta",
                    ("exito", true),
                    ("garantia", ContratosGrpcPrueba.Crear(
                        "Cobranza.GarantiaRealRevaluadaContrato",
                        ("garantia_id", GarantiaId),
                        ("tipo", "A12"),
                        ("numero_registro", "REG-HIP-101"),
                        ("valor_avaluo", Dinero(1950000L)),
                        ("valor_realizacion", Dinero(1620000L)),
                        ("fecha_avaluo", "2026-12-01"),
                        ("perito", "Ing. Perito Actualizado")))),
                "RegistrarGaranteCredito" => CrearGarante(cuerpo),
                "LiberarGarantiasCredito" => ContratosGrpcPrueba.Crear(
                    "Cobranza.LiberarGarantiasCreditoRespuesta",
                    ("exito", true),
                    ("liberacion", ContratosGrpcPrueba.Crear(
                        "Cobranza.GarantiasCreditoLiberadasContrato",
                        ("credito_id", CreditoId),
                        ("garantias_reales_liberadas", 1),
                        ("bloqueos_garantes_liberados", 1),
                        ("monto_bloqueos_liberados", Dinero(38750L)),
                        ("fecha_liberacion", "2026-12-01")))),
                "ListarCreditosEnMora" => CrearMora(cuerpo),
                "RegistrarGestionCobranza" => CrearGestionCobranza(cuerpo),
                "DiferirCredito" => ContratosGrpcPrueba.Crear(
                    "Cobranza.DiferirCreditoRespuesta",
                    ("exito", true),
                    ("diferimiento", ContratosGrpcPrueba.Crear(
                        "Cobranza.DiferimientoCreditoAplicadoContrato",
                        ("credito_id", CreditoId),
                        ("periodo_gracia", "TOTAL"),
                        ("numero_periodos_gracia", 1),
                        ("dias_diferimiento", 30),
                        ("cuotas_diferidas", 2),
                        ("nueva_fecha_vencimiento", "2027-02-01")))),
                "SimularPrecancelacion" => ContratosGrpcPrueba.Crear(
                    "Cobranza.SimularPrecancelacionRespuesta",
                    ("exito", true),
                    ("simulacion", ContratosGrpcPrueba.Crear(
                        "Cobranza.SimulacionPrecancelacionContrato",
                        ("credito_id", CreditoId),
                        ("numero_operacion", "OP-2026-0001"),
                        ("fecha_corte", "2026-12-01"),
                        ("total", false),
                        ("recalculo", "REDUCE_PLAZO"),
                        ("capital_pendiente_anterior", Dinero(200000L)),
                        ("capital_abonado", Dinero(45000L)),
                        ("capital_pendiente_resultante", Dinero(155000L)),
                        ("interes_devengado_al_corte", Dinero(1200L)),
                        ("mora_pendiente", Dinero(0L)),
                        ("penalidad", Dinero(0L)),
                        ("total_a_pagar", Dinero(46200L)),
                        ("cuotas_pendientes_anteriores", 10),
                        ("cuotas_pendientes_resultantes", 8),
                        ("nueva_fecha_vencimiento", "2027-08-01")))),
                "PrecancelarCredito" => CrearPrecancelacion(),
                _ => throw new InvalidOperationException($"Método inesperado: {metodo}"),
            };

            return ContratosGrpcPrueba.Enmarcar(respuesta);
        }

        private IMessage CrearPresentarSolicitud()
        {
            var sol = ContratosGrpcPrueba.Crear(
                "Credito.SolicitudCreditoRecibidaContrato",
                ("solicitud_id", SolicitudId),
                ("socio_id", SocioId),
                ("estado_solicitud", "ESTADO_SOLICITUD_CREDITO_INGRESADA"),
                ("estado_expediente", "ESTADO_EXPEDIENTE_CREDITO_INCOMPLETO"));
            ContratosGrpcPrueba.Agregar(sol, "documentos_por_entregar", ContratosGrpcPrueba.Crear(
                "Credito.RequisitoDocumentalContrato",
                ("requisito_documental_id", Guid.CreateVersion7().ToString("D")),
                ("documento", "Solicitud firmada"),
                ("obligatorio", true),
                ("aplica_garante", false)));
            return ContratosGrpcPrueba.Crear(
                "Credito.PresentarSolicitudCreditoRespuesta",
                ("exito", true),
                ("solicitud", sol));
        }

        private IMessage CrearExpediente()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "Credito.ConsultarExpedienteRespuesta",
                ("exito", true),
                ("expediente_credito_id", ExpedienteId),
                ("solicitud_id", SolicitudId),
                ("estado", "ESTADO_EXPEDIENTE_CREDITO_INCOMPLETO"));
            ContratosGrpcPrueba.Agregar(resp, "documentos_faltantes", ContratosGrpcPrueba.Crear(
                "Credito.RequisitoDocumentalContrato",
                ("requisito_documental_id", Guid.CreateVersion7().ToString("D")),
                ("documento", "Solicitud firmada"),
                ("obligatorio", true),
                ("aplica_garante", false)));
            ContratosGrpcPrueba.Agregar(resp, "documentos_adjuntos", ContratosGrpcPrueba.Crear(
                "Credito.DocumentoExpedienteContrato",
                ("documento_credito_id", Guid.CreateVersion7().ToString("D")),
                ("requisito_documental_id", Guid.CreateVersion7().ToString("D")),
                ("tipo_documento", "TIPO_DOCUMENTO_CREDITO_SOLICITUD"),
                ("nombre_archivo", "cedula.pdf"),
                ("fecha", "2026-12-01"),
                ("tamano_bytes", 1024L)));
            return resp;
        }

        private IMessage CrearCreditoConcedido()
        {
            var credito = ContratosGrpcPrueba.Crear(
                "Credito.CreditoConcedidoContrato",
                ("credito_id", CreditoId),
                ("solicitud_id", SolicitudId),
                ("socio_id", SocioId),
                ("numero_operacion", "OP-2026-0001"),
                ("monto_centavos", 250000L),
                ("retencion_encaje_centavos", 12500L),
                ("flujo_neto_entregado_centavos", 237500L),
                ("tasa_nominal_anual_millonesimas", 145000L),
                ("numero_cuotas", 12),
                ("estado", "CONCEDIDO"));
            for (var i = 1; i <= 12; i++)
            {
                ContratosGrpcPrueba.Agregar(credito, "tabla_amortizacion", ContratosGrpcPrueba.Crear(
                    "Credito.CuotaCreditoContrato",
                    ("cuota_id", Guid.CreateVersion7().ToString("D")),
                    ("numero", i),
                    ("vencimiento", $"2027-{i:D2}-01"),
                    ("dias_periodo", 30),
                    ("capital_centavos", 20000L),
                    ("interes_centavos", 2500L),
                    ("total_cuota_centavos", 22500L),
                    ("saldo_capital_despues_centavos", Math.Max(0L, 250000L - (i * 20000L))),
                    ("estado", "PENDIENTE")));
            }

            return ContratosGrpcPrueba.Crear("Credito.ConcederCreditoRespuesta", ("exito", true), ("credito", credito));
        }

        private IMessage CrearDesembolso()
        {
            if (!_desembolsoAutorizado)
            {
                _desembolsoAutorizado = true;
                return ContratosGrpcPrueba.Crear(
                    "Credito.DesembolsarCreditoRespuesta",
                    ("exito", true),
                    ("desembolso", ContratosGrpcPrueba.Crear(
                        "Credito.DesembolsoCreditoContrato",
                        ("pendiente_doble_firma", true),
                        ("solicitud_aprobacion_id", SolicitudAprobacionId))));
            }

            return ContratosGrpcPrueba.Crear(
                "Credito.DesembolsarCreditoRespuesta",
                ("exito", true),
                ("desembolso", ContratosGrpcPrueba.Crear(
                    "Credito.DesembolsoCreditoContrato",
                    ("pendiente_doble_firma", false),
                    ("comprobante", "COMP-DES-01"),
                    ("numero_asiento", "ASI-0041"),
                    ("valor_neto_centavos", 237500L),
                    ("canal_desembolso", "CANAL_DESEMBOLSO_CUENTA_AHORRO"),
                    ("estado_credito", "DESEMBOLSADO"))));
        }

        private IMessage CrearGarante(byte[] cuerpo)
        {
            var req = ContratosGrpcPrueba.LeerSolicitud("Cobranza.RegistrarGaranteCreditoSolicitud", cuerpo);
            var tasa = ContratosGrpcPrueba.Campo<IMessage>(req, "pct_bloqueo");
            UltimoPctBloqueoEnviado = ContratosGrpcPrueba.Campo<long>(tasa, "millonesimas");
            return ContratosGrpcPrueba.Crear(
                "Cobranza.RegistrarGaranteCreditoRespuesta",
                ("exito", true),
                ("garante", ContratosGrpcPrueba.Crear(
                    "Cobranza.GaranteCreditoRegistradoContrato",
                    ("credito_id", CreditoId),
                    ("garante_id", Guid.CreateVersion7().ToString("D")),
                    ("socio_garante_id", Guid.CreateVersion7().ToString("D")),
                    ("pct_bloqueo", ContratosGrpcPrueba.Crear("Comun.Tasa", ("millonesimas", UltimoPctBloqueoEnviado))),
                    ("bloqueo_id", Guid.CreateVersion7().ToString("D")),
                    ("cuenta_ahorro_id", CuentaAhorroId),
                    ("monto_bloqueado", Dinero(38750L)),
                    ("saldo_bloqueado_cuenta", Dinero(38750L)),
                    ("estado_bloqueo", "ACTIVO"))));
        }

        private IMessage CrearMora(byte[] cuerpo)
        {
            var peticion = ContratosGrpcPrueba.LeerSolicitud("Cobranza.ListarCreditosEnMoraSolicitud", cuerpo);
            var pagina = ContratosGrpcPrueba.Campo<int>(peticion, "pagina");
            var tamano = ContratosGrpcPrueba.Campo<int>(peticion, "tamano_pagina");
            var busqueda = ContratosGrpcPrueba.Campo<string>(peticion, "busqueda");
            Assert.Equal(8, tamano);
            var indices = Enumerable.Range(1, 10).Where(i => string.IsNullOrEmpty(busqueda)
                || $"SOC-{i:D3}".Contains(busqueda, StringComparison.OrdinalIgnoreCase)).ToArray();
            var resp = ContratosGrpcPrueba.Crear(
                "Cobranza.ListarCreditosEnMoraRespuesta",
                ("exito", true),
                ("fecha_corte", "2026-12-01"),
                ("dias_mora_judicial_vigente", 90),
                ("pagina", pagina),
                ("total_registros", (long)indices.Length));
            foreach (var i in indices.Skip((pagina - 1) * tamano).Take(tamano))
            {
                ContratosGrpcPrueba.Agregar(resp, "creditos", ContratosGrpcPrueba.Crear(
                    "Cobranza.CreditoEnMoraContrato",
                    ("credito_id", i == 1 ? CreditoId : Guid.CreateVersion7().ToString("D")),
                    ("numero_operacion", i == 1 ? "OP-2026-0001" : $"OP-2026-00{i:D2}"),
                    ("socio_id", SocioId),
                    ("numero_socio", $"SOC-{i:D3}"),
                    ("nombre_socio", $"Socio Mora {i}"),
                    ("saldo_capital", Dinero(200000L)),
                    ("capital_vencido", Dinero(25000L)),
                    ("dias_mora", 15 + i),
                    ("cuotas_vencidas", 1),
                    ("estado_cartera", "VENCIDO"),
                    ("etapa_sugerida", "PREVENTIVA"),
                    ("elegible_etapa_judicial", false),
                    ("fecha_vencimiento_mas_antigua", "2026-11-10")));
            }

            return resp;
        }

        private IMessage CrearGestionCobranza(byte[] cuerpo)
        {
            var req = ContratosGrpcPrueba.LeerSolicitud("Cobranza.RegistrarGestionCobranzaSolicitud", cuerpo);
            var cargo = ContratosGrpcPrueba.Campo<IMessage>(req, "cargo_notificacion");
            UltimoCargoCobranzaEnviado = ContratosGrpcPrueba.Campo<long>(cargo, "centavos");
            return ContratosGrpcPrueba.Crear(
                "Cobranza.RegistrarGestionCobranzaRespuesta",
                ("exito", true),
                ("gestion", ContratosGrpcPrueba.Crear(
                    "Cobranza.GestionCobranzaRegistradaContrato",
                    ("gestion_id", Guid.CreateVersion7().ToString("D")),
                    ("credito_id", CreditoId),
                    ("etapa", "PREVENTIVA"),
                    ("fecha", "2026-12-01"),
                    ("medio", "RECORDATORIO_PREVIO"),
                    ("resultado", "CONTACTADO"),
                    ("cargo_cobrado", Dinero(0L)))));
        }

        private IMessage CrearPrecancelacion()
        {
            if (!_precancelacionAutorizada)
            {
                _precancelacionAutorizada = true;
                return ContratosGrpcPrueba.Crear(
                    "Cobranza.PrecancelarCreditoRespuesta",
                    ("exito", true),
                    ("precancelacion", ContratosGrpcPrueba.Crear(
                        "Cobranza.PrecancelacionCreditoContrato",
                        ("pendiente_doble_firma", true),
                        ("solicitud_aprobacion_id", SolicitudAprobacionId),
                        ("credito_id", CreditoId),
                        ("numero_operacion", "OP-2026-0001"))));
            }

            return ContratosGrpcPrueba.Crear(
                "Cobranza.PrecancelarCreditoRespuesta",
                ("exito", true),
                ("precancelacion", ContratosGrpcPrueba.Crear(
                    "Cobranza.PrecancelacionCreditoContrato",
                    ("pendiente_doble_firma", false),
                    ("comprobante", "COMP-PREC-01"),
                    ("numero_asiento", "ASI-0042"),
                    ("credito_id", CreditoId),
                    ("numero_operacion", "OP-2026-0001"),
                    ("total_pagado", Dinero(46200L)),
                    ("estado_credito_resultante", "VIGENTE"),
                    ("garantias_reales_liberadas", 0),
                    ("bloqueos_ahorro_liberados", 0),
                    ("monto_bloqueos_liberados", Dinero(0L)))));
        }

        private static IMessage Dinero(long centavos) =>
            ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", centavos));
    }
}
