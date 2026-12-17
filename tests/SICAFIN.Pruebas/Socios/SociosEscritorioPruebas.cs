using System.Net.Http;
using System.Text;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using Google.Protobuf;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tarjetas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;
using CatalogoPermisos = SICAFIN.Contratos.Comun.CatalogoPermisos;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Escritorio")]
public sealed class SociosEscritorioPruebas
{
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

    [Fact]
    public Task PadronSocios_AutocargaPaginaAbreFichaYPermiteBuscarUnaPersonaSinSocio() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            using var transporte = new TransporteSocios();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.RegistrarPersona, CatalogoPermisos.LiquidarHaberesPagar);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaSociosViewModel(canal));

            var cargado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            modelo.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(modelo.PadronConsultado) && modelo.PadronConsultado)
                {
                    cargado.TrySetResult();
                }
            };
            modelo.NotificarApertura();
            await cargado.Task.WaitAsync(ct);
            Assert.Equal(21, modelo.TotalPadron);
            Assert.True(modelo.MostrarPadron);

            await modelo.PaginaSiguientePadronCommand.ExecuteAsync(null);
            Assert.Equal(2, modelo.PaginaActual);
            var fila = Assert.Single(modelo.FilasPadron);
            Assert.Equal("S-021", fila.Numero);
            await modelo.AbrirFichaPadronCommand.ExecuteAsync(fila);
            Assert.True(modelo.MostrarFichaSocio);
            Assert.False(modelo.MostrarPadron);
            Assert.Equal("01/01/2026", modelo.FechaIngresoFicha);
            Assert.Equal(transporte.SocioId, modelo.BajaSocioId);

            await modelo.VolverAlPadronCommand.ExecuteAsync(null);
            Assert.True(modelo.MostrarPadron);
            Assert.Null(modelo.Persona);
            Assert.Equal(1, modelo.PaginaActual);

            modelo.TipoIdentificacion = modelo.TiposIdentificacion[0];
            modelo.Identificacion = "0102030429";
            await modelo.AbrirFichaPorDocumentoCommand.ExecuteAsync(null);
            Assert.True(modelo.MostrarFichaSocio);
            Assert.Equal("Persona registrada", modelo.EstadoFicha);
            Assert.Equal("—", modelo.NumeroFicha);
            Assert.Empty(modelo.BajaSocioId);

            canal.Operativo.UltimoSocioId = transporte.SocioId;
            canal.Operativo.UltimaLiquidacionId = transporte.LiquidacionId;
            modelo.PagoMedio = modelo.MediosPagoLiquidacion[0];
            modelo.PagoTurnoId = Guid.CreateVersion7().ToString("D");
            Assert.True(modelo.PuedePagarLiquidacion);
            await modelo.PagarLiquidacionCommand.ExecuteAsync(null);
            Assert.Equal(0, transporte.PagosDeLiquidacion);
            Assert.NotNull(modelo.MensajeErrorActual);
        });

    [Theory]
    [InlineData(1, "Admitir socio", 560)]
    [InlineData(1, "Admitir socio", 1200)]
    [InlineData(2, "Registrar baja de socio", 720)]
    [InlineData(3, "Calcular liquidación", 720)]
    [InlineData(3, "Pagar liquidación", 720)]
    public Task CicloSocio_MantieneSuAccionPrincipalVisibleYAlineada(int indice, string texto, int ancho) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSocios();
            var sesion = new ConstructorSesionEscritorio()
                .ConServidor(transporte)
                .ConCapacidades(
                    CatalogoPermisos.RegistrarPersona,
                    CatalogoPermisos.AdmitirSocio,
                    CatalogoPermisos.DarDeBajaSocio,
                    CatalogoPermisos.LiquidarHaberesCalcular,
                    CatalogoPermisos.LiquidarHaberesPagar);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaSociosViewModel(canal));
            modelo.TipoIdentificacion = modelo.TiposIdentificacion[0];
            modelo.Identificacion = "0102030418";
            await modelo.BuscarCommand.ExecuteAsync(null);
            Assert.True(modelo.MostrarFichaSocio);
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

                Assert.Contains(vista.GetVisualDescendants().OfType<Border>(),
                    resumen => resumen.IsEffectivelyVisible && resumen.Classes.Contains("resumen-operacion"));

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

            await using (var streamEv = new MemoryStream(Encoding.UTF8.GetBytes("evidencia-vinculo-pdf")))
            {
                await pantalla.CargarEvidenciaAdmisionAsync("evidencia.pdf", streamEv, CancellationToken.None);
            }

            await pantalla.AdmitirSocioCommand.ExecuteAsync(null);
            Assert.Contains("Socio admitido", pantalla.Mensaje);
            Assert.Equal(transporte.SocioId, pantalla.BajaSocioId);
            Assert.Equal(transporte.SocioId, pantalla.LiquidacionSocioId);

            pantalla.BajaCausa = pantalla.CausasBaja[0];
            pantalla.BajaFechaSolicitud = "2026-12-07";
            pantalla.BajaMotivoSalida = "Retiro voluntario del socio";
            await using (var streamBaja = new MemoryStream(Encoding.UTF8.GetBytes("respaldo-baja-pdf")))
            {
                await pantalla.CargarRespaldoBajaAsync("respaldo.pdf", streamBaja, CancellationToken.None);
            }

            await pantalla.DarDeBajaSocioCommand.ExecuteAsync(null);
            Assert.Contains("Baja registrada", pantalla.Mensaje);

            await pantalla.LiquidarHaberesCommand.ExecuteAsync(null);
            Assert.Contains("firma", pantalla.ResumenLiquidacion);
            Assert.Equal(transporte.FirmaCompensacionId, canal.Operativo.UltimaSolicitudAprobacionId);
            Assert.Empty(pantalla.PagoLiquidacionId);
            Assert.Null(canal.Operativo.UltimaLiquidacionId);
            Assert.Empty(pantalla.PagoSolicitudAprobacionId);

            await pantalla.LiquidarHaberesCommand.ExecuteAsync(null);
            Assert.Equal(transporte.FirmaCompensacionId, transporte.FirmaRecibida);
            Assert.Contains("Liquidación calculada", pantalla.Mensaje);
            Assert.Equal(transporte.LiquidacionId, pantalla.PagoLiquidacionId);

            pantalla.PagoMedio = pantalla.MediosPagoLiquidacion[0];
            pantalla.PagoTurnoId = Guid.CreateVersion7().ToString("D");
            await pantalla.PagarLiquidacionCommand.ExecuteAsync(null);
            Assert.Contains("doble firma", pantalla.ResumenPagoLiquidacion);
            Assert.Equal(transporte.SolicitudAprobacionId, pantalla.PagoSolicitudAprobacionId);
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
            await apertura.AbrirFormularioAperturaCommand.ExecuteAsync(null);
            Assert.NotNull(apertura.OfertaSeleccionada);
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

    [Fact]
    public Task PantallaSocios_Padron_UsaControlesFluentYExponeKpis() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new TransporteSocios();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.RegistrarPersona);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaSociosViewModel(canal));
            var vista = new PantallaSocios { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1280, Height = 860 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                Assert.NotNull(vista.FindControl<FAProgressRing>("ProgresoOperacion"));
                Assert.NotNull(vista.FindControl<FAProgressRing>("ProgresoPadron"));
                Assert.NotEmpty(vista.GetLogicalDescendants().OfType<FAInfoBar>());

                var tarjetas = vista.GetLogicalDescendants().OfType<TarjetaKpi>().ToArray();
                Assert.Equal(4, tarjetas.Length);
                Assert.Contains(tarjetas, tarjeta => tarjeta.Etiqueta == "Total de socios"
                                                     && tarjeta.Icono == IconoSicafin.Personas);
                Assert.Contains(tarjetas, tarjeta => tarjeta.Etiqueta == "Activos"
                                                     && tarjeta.Icono == IconoSicafin.Exito);
                Assert.Contains(tarjetas, tarjeta => tarjeta.Etiqueta == "Retirados y excluidos");
                Assert.Contains(tarjetas, tarjeta => tarjeta.Etiqueta == "Fallecidos");
                Assert.All(tarjetas, tarjeta => Assert.False(string.IsNullOrEmpty(tarjeta.Valor)));
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task PantallaSocios_ErrorPadron_SeMuestraComoFAInfoBarError() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new TransporteSocios();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.RegistrarPersona);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaSociosViewModel(canal));
            var vista = new PantallaSocios { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1280, Height = 860 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var propiedad = typeof(PantallaSociosViewModel).GetProperty(nameof(PantallaSociosViewModel.ErrorPadron))!;
                propiedad.GetSetMethod(nonPublic: true)!.Invoke(modelo, ["No se pudo consultar el padrón."]);
                Dispatcher.UIThread.RunJobs();

                var aviso = Assert.Single(vista.GetLogicalDescendants().OfType<FAInfoBar>(),
                    control => control.Severity == FAInfoBarSeverity.Error);
                Assert.True(aviso.IsOpen);
                Assert.Contains(vista.GetLogicalDescendants().OfType<Button>(),
                    boton => Equals(boton.Content, "Reintentar") && ReferenceEquals(boton.Command, modelo.ConsultarPadronCommand));
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task PantallaConsentimiento_UsaControlesFluentYExhibeInsignias() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new TransporteSocios();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaConsentimientoViewModel(canal));
            var vista = new PantallaConsentimiento { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1200, Height = 800 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Single(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                Assert.Single(vista.GetLogicalDescendants().OfType<FAInfoBar>());
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public void FilaConsentimiento_ExponeTipoSemanticoDeEstado()
    {
        Assert.Equal("aprobada", new FilaConsentimiento("id", "Finalidad", true, "2026-01-01", "a.pdf", true, true).TipoEstado);
        Assert.Equal("inactiva", new FilaConsentimiento("id", "Finalidad", true, "2026-01-01", "a.pdf", true, false).TipoEstado);
        Assert.Equal("rechazada", new FilaConsentimiento("id", "Finalidad", false, "2026-01-01", "a.pdf", false, false).TipoEstado);
    }

    [Fact]
    public Task PantallaEmpleadosProveedores_UsaControlesFluentYConservaBuscador() =>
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

                Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                Assert.Single(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                Assert.Single(vista.GetLogicalDescendants().OfType<FAInfoBar>());
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task EditorPersona_UsaFAInfoBarInformativo() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new TransporteSocios();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.RegistrarPersona);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaSociosViewModel(canal));
            var vista = new PantallaSocios { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1100, Height = 860 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                modelo.NuevaPersonaCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                var editor = Assert.Single(vista.GetVisualDescendants().OfType<UserControl>(),
                    control => control.GetType().Name == "EditorPersona");
                var aviso = Assert.Single(editor.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.Equal(FAInfoBarSeverity.Informational, aviso.Severity);
                Assert.True(aviso.IsOpen);
                Assert.Contains("No la admite como socia", aviso.Message);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    private sealed class TransporteSocios : HttpMessageHandler
    {
        public string PersonaId { get; } = Guid.CreateVersion7().ToString("D");
        public string SocioId { get; } = Guid.CreateVersion7().ToString("D");
        public string FirmaCompensacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string? FirmaRecibida { get; private set; }
        public string LiquidacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string SolicitudAprobacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaAhorroId { get; } = Guid.CreateVersion7().ToString("D");
        public string RolId { get; } = Guid.CreateVersion7().ToString("D");
        public long UltimoDepositoInicialCentavos { get; private set; }
        public int ConsultasBloqueos { get; private set; }
        public int PagosDeLiquidacion { get; private set; }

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
                var sol = ContratosGrpcPrueba.LeerSolicitud("Socios.LiquidarHaberesSolicitud", payload);
                FirmaRecibida = ContratosGrpcPrueba.Campo<string>(sol, "solicitud_compensacion_id");
                if (string.IsNullOrEmpty(FirmaRecibida) && ContratosGrpcPrueba.Campo<bool>(sol, "admite_firma_compensacion"))
                {
                    return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                        "Socios.LiquidarHaberesRespuesta",
                        ("exito", true),
                        ("liquidacion", ContratosGrpcPrueba.Crear(
                            "Socios.LiquidacionHaberesResumen",
                            ("solicitud_compensacion_pendiente_id", FirmaCompensacionId),
                            ("estado", "PENDIENTE_FIRMA")))));
                }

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
                PagosDeLiquidacion++;
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.PagarLiquidacionHaberesRespuesta",
                    ("exito", true),
                    ("pago", ContratosGrpcPrueba.Crear(
                        "Socios.PagoLiquidacionHaberesResumen",
                        ("pendiente_doble_firma", true),
                        ("solicitud_aprobacion_id", SolicitudAprobacionId),
                        ("liquidacion_id", LiquidacionId)))));
            }

            if (ruta.EndsWith("/ListarOfertasAhorro", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.OfertaAhorro());
            }

            if (ruta.EndsWith("/AbrirCuentaDeAhorro", StringComparison.Ordinal))
            {
                var sol = ContratosGrpcPrueba.LeerSolicitud("Socios.AbrirCuentaDeAhorroSolicitud", payload);
                Assert.True(Guid.TryParse(ContratosGrpcPrueba.Campo<string>(sol, "producto_id"), out _));
                Assert.True(Guid.TryParse(ContratosGrpcPrueba.Campo<string>(sol, "version_esperada_id"), out _));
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

            if (ruta.EndsWith("/ListarPadronSocios", StringComparison.Ordinal))
            {
                var consulta = SICAFIN.Contratos.Socios.ListarPadronSociosSolicitud.Parser.ParseFrom(payload[5..]);
                var respuesta = new SICAFIN.Contratos.Socios.ListarPadronSociosRespuesta
                {
                    Exito = true,
                    TotalRegistros = 21,
                    TotalPadron = 21,
                    TotalActivos = 21,
                };
                respuesta.Socios.Add(new SICAFIN.Contratos.Socios.PadronSocioResumen
                {
                    SocioId = SocioId,
                    PersonaId = PersonaId,
                    NumeroSocio = consulta.Pagina == 2 ? "S-021" : "S-001",
                    TipoIdentificacion = "C",
                    Identificacion = "0102030418",
                    NombreCompleto = "Ana Pérez",
                    Estado = "ACTIVO",
                    FechaIngreso = "2026-01-01",
                });
                return ContratosGrpcPrueba.Enmarcar(respuesta);
            }

            if (ruta.EndsWith("/BuscarPersona", StringComparison.Ordinal))
            {
                var consulta = SICAFIN.Contratos.Socios.BuscarPersonaSolicitud.Parser.ParseFrom(payload[5..]);
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.BuscarPersonaRespuesta",
                    ("exito", true),
                    ("encontrada", true),
                    ("persona", ContratosGrpcPrueba.Crear(
                        "Socios.PersonaResumen",
                        ("persona_id", PersonaId),
                        ("identificacion", consulta.Identificacion),
                        ("tipo_identificacion", "C"),
                        ("socio_id", consulta.Identificacion == "0102030418" ? SocioId : string.Empty),
                        ("numero_socio", consulta.Identificacion == "0102030418" ? "S-001" : string.Empty),
                        ("estado_socio", consulta.Identificacion == "0102030418" ? "ACTIVO" : string.Empty),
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
