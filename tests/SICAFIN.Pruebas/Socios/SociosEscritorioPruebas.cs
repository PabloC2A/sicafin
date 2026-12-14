using System.Net.Http;
using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Escritorio")]
public sealed class SociosEscritorioPruebas
{
    [Theory]
    [InlineData("SOC-0007", "Socio n.º SOC-0007")]
    [InlineData("", null)]
    public Task LaFichaPresentaElDocumentoYElNumeroDeSocioDevueltosPorLaConsulta(
        string numeroSocio, string? textoSocio) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSocios { NumeroSocioConsulta = numeroSocio };
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var modelo = new PantallaSociosViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.EstablecerAutorizacion(
                puedePersona: true, puedeAdmitir: false, puedeDarBaja: false, puedeLiquidar: false,
                puedePagarLiquidacion: false);
            var vista = new PantallaSocios { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                modelo.TipoIdentificacion = modelo.TiposIdentificacion[0];
                modelo.Identificacion = "1710034065";
                var buscador = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                await Assert.IsAssignableFrom<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>(buscador.ComandoBuscar)
                    .ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                var textos = vista.GetVisualDescendants().OfType<TextBlock>()
                    .Where(texto => texto.IsEffectivelyVisible)
                    .Select(texto => texto.Text)
                    .ToArray();
                Assert.Contains("Ana Pérez", textos);
                Assert.Contains("Identificación: 1710034065", textos);
                if (textoSocio is null)
                {
                    Assert.DoesNotContain(textos, texto => texto?.StartsWith("Socio n.º", StringComparison.Ordinal) == true);
                }
                else
                {
                    Assert.Contains(textoSocio, textos);
                }
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task BuscadorDeEmpleadosYProveedoresNoRestringeElRotuloACedulaORuc() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new TransporteSocios();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaEmpleadosProveedoresViewModel(canal);
            var vista = new PantallaEmpleadosProveedores { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var buscador = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                Assert.Equal("Número de identificación", buscador.MarcadorPosicion);
                Assert.Contains(modelo.TiposIdentificacion, tipo => tipo.Etiqueta == "Pasaporte");
                Assert.Contains(modelo.TiposIdentificacion, tipo => tipo.Etiqueta == "Refugiado");
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(1, "Admitir socio", 560)]
    [InlineData(1, "Admitir socio", 1200)]
    [InlineData(2, "Registrar baja de socio", 720)]
    [InlineData(3, "Calcular liquidación", 720)]
    [InlineData(3, "Pagar liquidación", 720)]
    public Task CicloSocio_MantieneSuAccionPrincipalVisibleYAlineada(int indice, string texto, int ancho) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new TransporteSocios();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaSociosViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.EstablecerAutorizacion(
                puedePersona: true, puedeAdmitir: true, puedeDarBaja: true, puedeLiquidar: true,
                puedePagarLiquidacion: true);
            modelo.IndicePestana = indice;
            var vista = new PantallaSocios { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = ancho, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    control => control.IsEffectivelyVisible && Equals(control.Content, texto));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
                System.Windows.Input.ICommand comando = texto switch
                {
                    "Admitir socio" => modelo.AdmitirSocioCommand,
                    "Registrar baja de socio" => modelo.DarDeBajaSocioCommand,
                    "Calcular liquidación" => modelo.LiquidarHaberesCommand,
                    _ => modelo.PagarLiquidacionCommand,
                };
                Assert.Same(comando, boton.Command);
                var nombreResultado = texto switch
                {
                    "Admitir socio" => "ResultadoAdmision",
                    "Registrar baja de socio" => "ResultadoBaja",
                    "Calcular liquidación" => "ResultadoLiquidacion",
                    _ => "ResultadoPagoLiquidacion",
                };
                var resultado = Assert.IsType<Border>(vista.FindControl<Border>(nombreResultado));
                Assert.False(resultado.IsVisible);
                Assert.DoesNotContain(boton, resultado.GetVisualDescendants());

                if (indice is 1 or 2)
                {
                    System.Windows.Input.ICommand[] comandosAdjuntos = indice == 1
                        ? [modelo.ElegirSolicitudAdmisionCommand, modelo.ElegirEvidenciaAdmisionCommand]
                        : [modelo.ElegirRespaldoBajaCommand];
                    foreach (var comandoAdjunto in comandosAdjuntos)
                    {
                        var adjuntar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                            control => control.IsEffectivelyVisible && ReferenceEquals(control.Command, comandoAdjunto));
                        Assert.Equal(new Avalonia.Thickness(0), adjuntar.BorderThickness);
                        Assert.False(string.IsNullOrWhiteSpace(Avalonia.Automation.AutomationProperties.GetName(adjuntar)));
                        Assert.Equal(Avalonia.Automation.AutomationProperties.GetName(adjuntar), ToolTip.GetTip(adjuntar));
                    }
                }

                if (indice == 1)
                {
                    var adjuntos = Assert.Single(vista.GetVisualDescendants().OfType<Grid>(),
                        control => control.Name == "AdjuntosAdmision" && control.IsEffectivelyVisible);
                    var columnasEsperadas = ancho == 1200 ? 2 : 1;
                    Assert.Equal(columnasEsperadas, adjuntos.ColumnDefinitions.Count);
                    Assert.Equal(columnasEsperadas == 2 ? 1 : 0, Grid.GetColumn(adjuntos.Children[1]));
                    Assert.Equal(columnasEsperadas == 2 ? 0 : 1, Grid.GetRow(adjuntos.Children[1]));
                }
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task CicloSocio_AdmiteDaBajaLiquidaYPagaConDobleFirmaYAutorizacionSeparada() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSocios();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");

            using var pantalla = new PantallaSociosViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.EstablecerAutorizacion(
                puedePersona: true, puedeAdmitir: true, puedeDarBaja: true, puedeLiquidar: true, puedePagarLiquidacion: false);
            Assert.False(pantalla.PuedePagarLiquidacion);

            pantalla.EstablecerAutorizacion(
                puedePersona: false, puedeAdmitir: false, puedeDarBaja: false, puedeLiquidar: false, puedePagarLiquidacion: true);
            Assert.Equal(3, pantalla.IndicePestana);

            pantalla.EstablecerAutorizacion(
                puedePersona: true, puedeAdmitir: true, puedeDarBaja: true, puedeLiquidar: true, puedePagarLiquidacion: true);
            pantalla.AdmisionPersonaId = Guid.CreateVersion7().ToString("D");
            pantalla.AdmisionVinculoId = Guid.CreateVersion7().ToString("D");
            pantalla.AdmisionPoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            pantalla.AdmisionFechaSolicitud = "2026-12-07";
            await using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("solicitud-admision-pdf")))
            {
                await pantalla.CargarSolicitudAdmisionAsync("solicitud.pdf", stream, CancellationToken.None);
            }

            await pantalla.AdmitirSocioCommand.ExecuteAsync(null);
            Assert.Contains("Socio admitido", pantalla.Mensaje);
            Assert.Equal(transporte.SocioId, pantalla.BajaSocioId);
            Assert.Equal(transporte.SocioId, pantalla.LiquidacionSocioId);

            pantalla.BajaCausa = pantalla.CausasBaja[0];
            pantalla.BajaFechaSolicitud = "2026-12-07";
            pantalla.BajaMotivoSalida = "Retiro voluntario del socio";
            await pantalla.DarDeBajaSocioCommand.ExecuteAsync(null);
            Assert.Contains("Baja registrada", pantalla.Mensaje);

            await pantalla.LiquidarHaberesCommand.ExecuteAsync(null);
            Assert.Contains("Liquidación calculada", pantalla.Mensaje);
            Assert.Equal(transporte.LiquidacionId, pantalla.PagoLiquidacionId);

            pantalla.PagoMedio = pantalla.MediosPagoLiquidacion[0];
            pantalla.PagoTurnoId = Guid.CreateVersion7().ToString("D");
            await pantalla.PagarLiquidacionCommand.ExecuteAsync(null);
            Assert.Contains("doble firma", pantalla.ResumenPagoLiquidacion);
            Assert.Equal(transporte.SolicitudAprobacionId, pantalla.PagoSolicitudAprobacionId);
        });

    [Fact]
    public Task Apertura_DestacaElSaldoYEstadoSinCambiarLaCuentaSeleccionada() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new TransporteSocios();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaAperturaAhorroViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var cuenta = new FilaCuentaAhorroAbierta(
                transporte.CuentaAhorroId, "AHO-QA-001", transporte.SocioId, "ACTIVA", "$ 25,50", "2026-11-29");
            modelo.PaginadorCuentas.RefrescarFuente([cuenta]);
            var vista = new PantallaAperturaAhorro { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1000, Height = 720 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(),
                    control => control.IsEffectivelyVisible);
                var importe = Assert.Single(tabla.GetVisualDescendants().OfType<TextBlock>(),
                    control => control.Text == cuenta.SaldoDisponible);
                Assert.Equal(Avalonia.Media.TextAlignment.Right, importe.TextAlignment);
                var estado = Assert.Single(tabla.GetVisualDescendants().OfType<InsigniaEstado>());
                Assert.Equal(cuenta.Estado, estado.Texto);
                Assert.Equal(cuenta.Estado, estado.Tipo);
                Assert.Contains(tabla.GetVisualDescendants().OfType<TextBlock>(), control => control.Text == "29/11/2026");
                Assert.NotNull(tabla.Pie);
                var lista = Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>());
                lista.SelectedItem = cuenta;
                Assert.Same(cuenta, modelo.CuentaSeleccionada);
                Assert.Equal(cuenta.CuentaAhorroId, canal.Operativo.UltimaCuentaAhorroId);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task Bloqueos_MuestraMontosAlineadosYConservaSeleccionYAcciones() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new TransporteSocios();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaBloqueosCuentaViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var fila = new FilaBloqueoTabla(
                Guid.CreateVersion7().ToString("D"), "Judicial", "Parcial", "$ 40,00", "$ 20,00",
                "ACTIVO", "QA-123", "Verifique el oficio original");
            modelo.PaginadorBloqueos.RefrescarFuente([fila]);
            var vista = new PantallaBloqueosCuenta { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1100, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>());
                var montos = tabla.GetVisualDescendants().OfType<TextBlock>()
                    .Where(control => control.Text == fila.MontoOrdenado || control.Text == fila.ValorRetenido);
                Assert.Collection(montos,
                    ordenado => Assert.Equal(Avalonia.Media.TextAlignment.Right, ordenado.TextAlignment),
                    retenido => Assert.Equal(Avalonia.Media.TextAlignment.Right, retenido.TextAlignment));
                Assert.Equal(fila.Estado, Assert.Single(tabla.GetVisualDescendants().OfType<InsigniaEstado>()).Texto);
                Assert.NotNull(tabla.Pie);
                Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>()).SelectedItem = fila;
                Assert.Equal(fila.BloqueoId, modelo.BloqueoId);
                var acciones = vista.GetVisualDescendants().OfType<Button>().ToArray();
                Assert.Contains(acciones, boton => ReferenceEquals(boton.Command, modelo.RatificarUafeCommand));
                Assert.Contains(acciones, boton => ReferenceEquals(boton.Command, modelo.LevantarOrdenCommand));
                Assert.Contains(acciones, boton => ReferenceEquals(boton.Command, modelo.TrasladarFondosBceCommand));
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task AperturaBloqueosYEmpleados_OperanSobreContratosSociosYSesion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSocios();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");

            using var apertura = new PantallaAperturaAhorroViewModel(canal);
            apertura.CambiarUsuario(Guid.CreateVersion7());
            apertura.SocioId = transporte.SocioId;
            apertura.DepositoInicialTexto = "25.50";
            apertura.TurnoId = Guid.CreateVersion7().ToString("D");
            await apertura.AbrirCuentaCommand.ExecuteAsync(null);
            var cuenta = Assert.Single(apertura.PaginadorCuentas.Elementos);
            Assert.Equal("AHO-0001", cuenta.NumeroCuenta);
            Assert.Equal(2550L, transporte.UltimoDepositoInicialCentavos);

            using var bloqueos = new PantallaBloqueosCuentaViewModel(canal);
            bloqueos.CambiarUsuario(Guid.CreateVersion7());
            bloqueos.BusquedaCuenta = "AHO-0001";
            await bloqueos.BuscarBloqueosCommand.ExecuteAsync(null);
            Assert.Equal(8, bloqueos.PaginadorBloqueos.Elementos.Count);
            Assert.Equal(2, bloqueos.PaginadorBloqueos.TotalPaginas);
            bloqueos.BloqueoSeleccionado = bloqueos.PaginadorBloqueos.Elementos[0];

            bloqueos.PoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            bloqueos.TipoMedida = bloqueos.TiposMedida[0];
            bloqueos.MontoTexto = "10.00";
            bloqueos.OrdenNumero = "ORD-2026-01";
            bloqueos.OrdenAutoridad = "Juzgado Civil";
            await using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("oficio-judicial-pdf")))
            {
                await bloqueos.CargarOficioAsync("oficio.pdf", stream, CancellationToken.None);
            }

            await bloqueos.AplicarOrdenCommand.ExecuteAsync(null);
            Assert.Equal(2, transporte.ConsultasBloqueos);

            bloqueos.NumeroActuacion = "ACT-2026-01";
            await bloqueos.LevantarOrdenCommand.ExecuteAsync(null);
            await bloqueos.RatificarUafeCommand.ExecuteAsync(null);
            await bloqueos.TrasladarFondosBceCommand.ExecuteAsync(null);
            Assert.Equal(5, transporte.ConsultasBloqueos);

            bloqueos.CambiarUsuario(Guid.CreateVersion7());
            Assert.Empty(bloqueos.PaginadorBloqueos.Elementos);

            using var emp = new PantallaEmpleadosProveedoresViewModel(canal);
            emp.CambiarUsuario(Guid.CreateVersion7());
            emp.TipoIdentificacionBusqueda = emp.TiposIdentificacion[0];
            emp.IdentificacionBusqueda = "1710034065";
            await emp.BuscarPersonaCommand.ExecuteAsync(null);
            Assert.Equal(transporte.PersonaId, emp.PersonaId);

            emp.TipoRolRegistro = emp.TiposRol[0];
            emp.Cargo = "Cajero auxiliar";
            emp.SueldoMensualTexto = "520.00";
            await emp.RegistrarRolCommand.ExecuteAsync(null);
            Assert.Equal(transporte.RolId, emp.RolIdTerminacion);
            await emp.TerminarRolCommand.ExecuteAsync(null);
            Assert.Contains("actualizado", emp.Mensaje);
        });

    private sealed class TransporteSocios : HttpMessageHandler
    {
        public string NumeroSocioConsulta { get; init; } = string.Empty;

        public string PersonaId { get; } = Guid.CreateVersion7().ToString("D");
        public string SocioId { get; } = Guid.CreateVersion7().ToString("D");
        public string LiquidacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string SolicitudAprobacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaAhorroId { get; } = Guid.CreateVersion7().ToString("D");
        public string RolId { get; } = Guid.CreateVersion7().ToString("D");
        public long UltimoDepositoInicialCentavos { get; private set; }
        public int ConsultasBloqueos { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var payload = await request.Content!.ReadAsByteArrayAsync(ct);
            var ruta = request.RequestUri!.AbsolutePath;
            if (ruta.EndsWith("/AdmitirSocio", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.AdmitirSocioRespuesta",
                    ("exito", true),
                    ("socio", ContratosGrpcPrueba.Crear(
                        "Socios.SocioResumen",
                        ("socio_id", SocioId),
                        ("persona_id", PersonaId),
                        ("numero_socio", "SOC-001"),
                        ("estado", "ACTIVO")))));
            }

            if (ruta.EndsWith("/DarDeBajaSocio", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.DarDeBajaSocioRespuesta",
                    ("exito", true),
                    ("baja", ContratosGrpcPrueba.Crear(
                        "Socios.SocioBajaResumen",
                        ("socio_id", SocioId),
                        ("numero_socio", "SOC-001"),
                        ("estado_anterior", "ACTIVO"),
                        ("estado_nuevo", "INACTIVO"),
                        ("liquidacion_pendiente", true)))));
            }

            if (ruta.EndsWith("/LiquidarHaberes", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.LiquidarHaberesRespuesta",
                    ("exito", true),
                    ("liquidacion", ContratosGrpcPrueba.Crear(
                        "Socios.LiquidacionHaberesResumen",
                        ("liquidacion_id", LiquidacionId),
                        ("socio_id", SocioId),
                        ("haberes_brutos_centavos", 50000L),
                        ("valor_neto_centavos", 50000L),
                        ("fecha_limite", "2027-01-06"),
                        ("estado", "PENDIENTE")))));
            }

            if (ruta.EndsWith("/PagarLiquidacionHaberes", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.PagarLiquidacionHaberesRespuesta",
                    ("exito", true),
                    ("pago", ContratosGrpcPrueba.Crear(
                        "Socios.PagoLiquidacionHaberesResumen",
                        ("pendiente_doble_firma", true),
                        ("solicitud_aprobacion_id", SolicitudAprobacionId),
                        ("liquidacion_id", LiquidacionId)))));
            }

            if (ruta.EndsWith("/AbrirCuentaDeAhorro", StringComparison.Ordinal))
            {
                var sol = ContratosGrpcPrueba.LeerSolicitud("Socios.AbrirCuentaDeAhorroSolicitud", payload);
                UltimoDepositoInicialCentavos = ContratosGrpcPrueba.Campo<long>(sol, "deposito_inicial_centavos");
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.AbrirCuentaDeAhorroRespuesta",
                    ("exito", true),
                    ("cuenta", ContratosGrpcPrueba.Crear(
                        "Socios.CuentaAhorroResumen",
                        ("cuenta_ahorro_id", CuentaAhorroId),
                        ("socio_id", SocioId),
                        ("numero_cuenta", "AHO-0001"),
                        ("estado", "ACTIVA"),
                        ("saldo_disponible_centavos", UltimoDepositoInicialCentavos),
                        ("fecha_apertura", "2026-12-07")))));
            }

            if (ruta.EndsWith("/ConsultarBloqueosCuenta", StringComparison.Ordinal))
            {
                ConsultasBloqueos++;
                var resp = ContratosGrpcPrueba.Crear(
                    "Socios.ConsultarBloqueosCuentaRespuesta",
                    ("exito", true),
                    ("cuenta_ahorro_id", CuentaAhorroId),
                    ("numero_cuenta", "AHO-0001"),
                    ("estado_cuenta", "ACTIVA"),
                    ("saldo_contable_centavos", 2550L),
                    ("saldo_bloqueado_centavos", 1000L),
                    ("saldo_disponible_centavos", 1550L));
                for (var i = 0; i < 9; i++)
                {
                    ContratosGrpcPrueba.Agregar(
                        resp,
                        "bloqueos",
                        ContratosGrpcPrueba.Crear(
                            "Socios.BloqueoAhorroResumen",
                            ("bloqueo_id", Guid.CreateVersion7().ToString("D")),
                            ("tipo", "JUDICIAL"),
                            ("modalidad", "RETENCION_MONTO"),
                            ("monto_ordenado_centavos", 1000L),
                            ("valor_retenido_centavos", 1000L),
                            ("estado", "VIGENTE"),
                            ("orden_numero", $"ORD-{i}")));
                }

                return ContratosGrpcPrueba.Enmarcar(resp);
            }

            if (ruta.EndsWith("/AplicarOrdenJudicial", StringComparison.Ordinal)
                || ruta.EndsWith("/LevantarOrdenJudicial", StringComparison.Ordinal)
                || ruta.EndsWith("/RatificarOrdenUafe", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.OrdenJudicialRespuesta",
                    ("exito", true),
                    ("bloqueo", ContratosGrpcPrueba.Crear(
                        "Socios.BloqueoAhorroResumen",
                        ("bloqueo_id", Guid.CreateVersion7().ToString("D")),
                        ("estado", "ACTUALIZADO"),
                        ("orden_numero", "ORD-2026-01"),
                        ("saldo_disponible_centavos", 2550L)))));
            }

            if (ruta.EndsWith("/TrasladarFondosOrdenJudicial", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.TrasladarFondosOrdenJudicialRespuesta",
                    ("exito", true),
                    ("traslado", ContratosGrpcPrueba.Crear(
                        "Socios.TrasladoFondosJudicialResumen",
                        ("monto_trasladado_centavos", 1000L),
                        ("comprobante", "COMP-BCE-1"),
                        ("numero_asiento", "ASI-BCE-1")))));
            }

            if (ruta.EndsWith("/BuscarPersona", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.BuscarPersonaRespuesta",
                    ("exito", true),
                    ("encontrada", true),
                    ("persona", ContratosGrpcPrueba.Crear(
                        "Socios.PersonaResumen",
                        ("persona_id", PersonaId),
                        ("identificacion", "1710034065"),
                        ("numero_socio", NumeroSocioConsulta),
                        ("nombres", "Ana"),
                        ("apellidos", "Pérez")))));
            }

            return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                "Socios.RolEmpleadoOProveedorRespuesta",
                ("exito", true),
                ("tipo_rol", "EMPLEADO"),
                ("empleado", ContratosGrpcPrueba.Crear("Socios.EmpleadoResumen", ("empleado_id", RolId)))));
        }
    }
}
