using System.ComponentModel;
using System.Net.Http;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using Google.Protobuf;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tarjetas;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;
using CatalogoPermisos = SICAFIN.Contratos.Comun.CatalogoPermisos;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Escritorio")]
public sealed class SociosEscritorioPruebas
{
    [Fact]
    public Task BajaContextual_AlNavegarCierraDrawerYDejaDePropagarSusAvisos() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSocios();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.RegistrarPersona, CatalogoPermisos.DarDeBajaSocio);
            using var canal = sesion.ConstruirCanal();
            using var padron = sesion.PrepararPantalla(new PantallaSociosViewModel(canal));
            using var baja = sesion.PrepararPantalla(new PantallaBajaSocioViewModel(canal));
            using var ficha = sesion.PrepararPantalla(new PantallaFichaSocioViewModel(canal));
            using var principal = new MainWindowViewModel(new CatalogoPantallas([padron, baja, ficha]), canal);
            principal.EstaAutenticado = true;
            principal.PantallaActiva = padron;
            await padron.ConsultarPadronCommand.ExecuteAsync(null);

            var fila = Assert.Single(padron.FilasPadron);
            await padron.AbrirBajaPadronCommand.ExecuteAsync(fila);
            Assert.Same(padron, principal.PantallaActiva);
            Assert.Same(baja, principal.FormularioFlotanteActivo);
            Assert.True(baja.MostrarFormularioFlotante);

            baja.PublicarAviso(TipoNotificacion.Error, "Debe indicar un motivo.");
            Assert.Equal("Debe indicar un motivo.", baja.MensajeErrorActual);
            Assert.Equal("Debe indicar un motivo.", principal.MensajeNotificacion);
            principal.LimpiarNotificacion();

            principal.PantallaActiva = ficha;
            Assert.False(baja.MostrarFormularioFlotante);
            Assert.NotSame(baja, principal.FormularioFlotanteActivo);

            baja.PublicarAviso(TipoNotificacion.Informacion, "Aviso de la pantalla anterior.");
            Assert.Empty(principal.MensajeNotificacion);
        });

    [Fact]
    public async Task BajaContextual_SeleccionNoValida_PublicaAdvertenciaSinAbrirDrawer()
    {
        using var transporte = new TransporteSocios();
        var sesion = new ConstructorSesionEscritorio()
            .ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.RegistrarPersona, CatalogoPermisos.DarDeBajaSocio);
        using var canal = sesion.ConstruirCanal();
        using var baja = sesion.PrepararPantalla(new PantallaBajaSocioViewModel(canal));
        AvisoPantalla? aviso = null;
        baja.AvisoEmitido += (_, notificacion) => aviso = notificacion;

        await baja.AbrirBajaContextualAsync(new OpcionBusquedaSocio(
            "persona-1", string.Empty, string.Empty, "C", "123", "Socio inactivo", "INACTIVO"));

        Assert.False(baja.MostrarFormularioFlotante);
        Assert.Equal(TipoNotificacion.Advertencia, aviso?.Tipo);
        Assert.Contains("socio activo", aviso?.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public Task EmpleadosYProveedoresComparteElBuscadorYCentraLaSeleccion() =>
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

                var buscador = Assert.Single(vista.GetVisualDescendants().OfType<BuscadorSocioPredictivo>());
                var caja = Assert.Single(buscador.GetVisualDescendants().OfType<TextBox>());
                Assert.Equal(new CornerRadius(10), caja.CornerRadius);
                Assert.Contains(caja.GetVisualDescendants().OfType<PathIcon>(),
                    icono => icono.Name == "LupaBusquedaSocio" && icono.IsEffectivelyVisible);

                modelo.TipoRolRegistro = modelo.TiposRol[0];
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();
                var combo = Assert.Single(vista.GetVisualDescendants().OfType<ComboBox>(),
                    control => ReferenceEquals(control.SelectedItem, modelo.TipoRolRegistro));
                var texto = Assert.Single(combo.GetVisualDescendants().OfType<TextBlock>(), bloque => bloque.Text == "Empleado");
                var posicion = texto.TranslatePoint(default, combo);
                Assert.NotNull(posicion);
                var centroTexto = posicion.Value.Y + (texto.DesiredSize.Height / 2);
                Assert.InRange(centroTexto, (combo.Bounds.Height / 2) - 2, (combo.Bounds.Height / 2) + 2);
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
            Assert.Equal(8, transporte.UltimoTamanoPaginaPadron);
            Assert.Equal(3, modelo.TotalPaginas);
            Assert.True(modelo.MostrarPadron);

            await modelo.PaginaSiguientePadronCommand.ExecuteAsync(null);
            Assert.Equal(2, modelo.PaginaActual);
            var fila = Assert.Single(modelo.FilasPadron);
            Assert.Equal("S-021", fila.Numero);
            using var ficha = sesion.PrepararPantalla(new PantallaFichaSocioViewModel(canal));
            ((IPantallaConIntencionSocios)modelo).SolicitarNavegacionSocios = (destino, opcion) =>
            {
                Assert.Equal(DestinoSocios.Ficha, destino);
                Assert.NotNull(opcion);
                return ((IPantallaConIntencionSocios)ficha).AplicarIntencionSociosAsync(new IntencionSocios(destino, opcion));
            };
            await modelo.AbrirFichaPadronCommand.ExecuteAsync(fila);
            Assert.True(ficha.HayPersona);
            Assert.True(modelo.MostrarPadron);
            Assert.Equal("01/01/2026", ficha.FechaIngresoFicha);

            await ficha.Buscador.BuscarTextoAsync("0102030429");
            Assert.True(ficha.HayPersona);
            Assert.Equal("Persona registrada", ficha.EstadoFicha);
            Assert.Equal("—", ficha.NumeroFicha);

            using var liquidacion = sesion.PrepararPantalla(new PantallaLiquidacionHaberesViewModel(canal));
            canal.Operativo.UltimoSocioId = transporte.SocioId;
            canal.Operativo.UltimaLiquidacionId = transporte.LiquidacionId;
            liquidacion.PagoMedio = liquidacion.MediosPagoLiquidacion[0];
            liquidacion.PagoTurnoId = Guid.CreateVersion7().ToString("D");
            Assert.True(liquidacion.PuedePagarLiquidacion);
            await liquidacion.PagarLiquidacionCommand.ExecuteAsync(null);
            Assert.Equal(0, transporte.PagosDeLiquidacion);
            Assert.NotNull(liquidacion.MensajeErrorActual);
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
            var sesion = new ConstructorSesionEscritorio()
                .ConServidor(transporte)
                .ConCapacidades(
                    CatalogoPermisos.RegistrarPersona,
                    CatalogoPermisos.AdmitirSocio,
                    CatalogoPermisos.DarDeBajaSocio,
                    CatalogoPermisos.LiquidarHaberesCalcular,
                    CatalogoPermisos.LiquidarHaberesPagar);
            using var canal = sesion.ConstruirCanal();
            using var admision = sesion.PrepararPantalla(new PantallaAdmisionSocioViewModel(canal));
            using var baja = sesion.PrepararPantalla(new PantallaBajaSocioViewModel(canal));
            using var liquidacion = sesion.PrepararPantalla(new PantallaLiquidacionHaberesViewModel(canal));
            UserControl vista = indice switch
            {
                1 => new PantallaAdmisionSocio { DataContext = admision },
                2 => new PantallaBajaSocio { DataContext = baja },
                _ => new PantallaLiquidacionHaberes { DataContext = liquidacion },
            };
            var ventana = new Window { Content = vista, Width = ancho, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    control => control.IsEffectivelyVisible && Equals(control.Content, texto));
                if (indice != 2)
                {
                    Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
                }
                System.Windows.Input.ICommand comando = texto switch
                {
                    "Admitir socio" => admision.AdmitirSocioCommand,
                    "Registrar baja de socio" => baja.DarDeBajaSocioCommand,
                    "Calcular liquidación" => liquidacion.LiquidarHaberesCommand,
                    _ => liquidacion.PagarLiquidacionCommand,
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

                if (indice == 2)
                {
                    Assert.Single(vista.GetLogicalDescendants().OfType<DialogoFormulario>());
                }
                else
                {
                    Assert.Single(vista.GetLogicalDescendants().OfType<BuscadorSocioPredictivo>());
                }

                if (indice is 1 or 2)
                {
                    System.Windows.Input.ICommand[] comandosAdjuntos = indice == 1
                        ? [admision.ElegirSolicitudAdmisionCommand, admision.ElegirEvidenciaAdmisionCommand]
                        : [baja.ElegirRespaldoBajaCommand];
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

            var sesion = new ConstructorSesionEscritorio().ConCapacidades(CatalogoPermisos.AdmitirSocio,
                CatalogoPermisos.DarDeBajaSocio, CatalogoPermisos.LiquidarHaberesCalcular, CatalogoPermisos.LiquidarHaberesPagar);
            using var admision = sesion.PrepararPantalla(new PantallaAdmisionSocioViewModel(canal));
            using var baja = sesion.PrepararPantalla(new PantallaBajaSocioViewModel(canal));
            using var liquidacion = sesion.PrepararPantalla(new PantallaLiquidacionHaberesViewModel(canal));
            liquidacion.AplicarSesion(new ConstructorSesionEscritorio().ConCapacidades(CatalogoPermisos.LiquidarHaberesCalcular).ConstruirContextoSesion());
            Assert.False(liquidacion.PuedePagarLiquidacion);
            liquidacion.AplicarSesion(new ConstructorSesionEscritorio().ConCapacidades(CatalogoPermisos.LiquidarHaberesPagar).ConstruirContextoSesion());
            Assert.False(liquidacion.PuedeLiquidarHaberes);
            Assert.True(liquidacion.PuedePagarLiquidacion);
            liquidacion.AplicarSesion(sesion.ConstruirContextoSesion());
            admision.AdmisionPersonaId = Guid.CreateVersion7().ToString("D");
            admision.AdmisionVinculoId = Guid.CreateVersion7().ToString("D");
            admision.AdmisionPoliticaRetencionId = Guid.CreateVersion7().ToString("D");
            admision.AdmisionFechaSolicitud = "2026-12-07";
            await using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("solicitud-admision-pdf")))
            {
                await admision.CargarSolicitudAdmisionAsync("solicitud.pdf", stream, TestContext.Current.CancellationToken);
            }

            await using (var streamEv = new MemoryStream(Encoding.UTF8.GetBytes("evidencia-vinculo-pdf")))
            {
                await admision.CargarEvidenciaAdmisionAsync("evidencia.pdf", streamEv, TestContext.Current.CancellationToken);
            }

            await admision.AdmitirSocioCommand.ExecuteAsync(null);
            Assert.Contains("Socio admitido", admision.Mensaje);
            Assert.Equal(transporte.SocioId, canal.Operativo.UltimoSocioId);

            await baja.Buscador.SeleccionarAsync(new OpcionBusquedaSocio("", transporte.SocioId, "S-001", "C", "0102030418", "Persona", "ACTIVO"));
            Assert.Equal(transporte.SocioId, baja.BajaSocioId);
            baja.BajaCausa = baja.CausasBaja[0];
            baja.BajaFechaSolicitud = "2026-12-07";
            baja.BajaMotivoSalida = "Retiro voluntario del socio";
            await using (var streamBaja = new MemoryStream(Encoding.UTF8.GetBytes("respaldo-baja-pdf")))
            {
                await baja.CargarRespaldoBajaAsync("respaldo.pdf", streamBaja, TestContext.Current.CancellationToken);
            }

            await baja.DarDeBajaSocioCommand.ExecuteAsync(null);
            Assert.Contains("Baja registrada", baja.Mensaje);

            liquidacion.LiquidacionSocioId = canal.Operativo.SocioConBajaRecienteId!;
            Assert.Equal(transporte.SocioId, liquidacion.LiquidacionSocioId);
            await liquidacion.LiquidarHaberesCommand.ExecuteAsync(null);
            Assert.Contains("firma", liquidacion.ResumenLiquidacion);
            Assert.Equal(transporte.FirmaCompensacionId, canal.Operativo.UltimaSolicitudAprobacionId);
            Assert.Empty(liquidacion.PagoLiquidacionId);
            Assert.Null(canal.Operativo.UltimaLiquidacionId);
            Assert.Empty(liquidacion.PagoSolicitudAprobacionId);

            await liquidacion.LiquidarHaberesCommand.ExecuteAsync(null);
            Assert.Equal(transporte.FirmaCompensacionId, transporte.FirmaRecibida);
            Assert.Contains("Liquidación calculada", liquidacion.Mensaje);
            Assert.Equal(transporte.LiquidacionId, liquidacion.PagoLiquidacionId);

            liquidacion.PagoMedio = liquidacion.MediosPagoLiquidacion[0];
            liquidacion.PagoTurnoId = Guid.CreateVersion7().ToString("D");
            await liquidacion.PagarLiquidacionCommand.ExecuteAsync(null);
            Assert.Contains("doble firma", liquidacion.ResumenPagoLiquidacion);
            Assert.Equal(transporte.SolicitudAprobacionId, liquidacion.PagoSolicitudAprobacionId);
        });

    [Fact]
    public Task AperturaBloqueosYEmpleados_OperanSobreContratosSociosYSesion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSocios();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");

            var sesion = new ConstructorSesionEscritorio().ConCapacidades(
                CatalogoPermisos.AbrirCuentaDeAhorro,
                CatalogoPermisos.AplicarOrdenJudicialAUnaCuenta,
                CatalogoPermisos.RegistrarEmpleadoOProveedor);
            using var apertura = sesion.PrepararPantalla(new PantallaAperturaAhorroViewModel(canal));
            await apertura.AbrirFormularioAperturaCommand.ExecuteAsync(null);
            Assert.NotNull(apertura.OfertaSeleccionada);
            apertura.SocioId = transporte.SocioId;
            apertura.DepositoInicialTexto = "25.50";
            apertura.TurnoId = Guid.CreateVersion7().ToString("D");
            await apertura.AbrirCuentaCommand.ExecuteAsync(null);
            var cuenta = Assert.Single(apertura.PaginadorCuentas.Elementos);
            Assert.Equal("AHO-0001", cuenta.NumeroCuenta);
            Assert.Equal(2550L, transporte.UltimoDepositoInicialCentavos);

            using var bloqueos = sesion.PrepararPantalla(new PantallaBloqueosCuentaViewModel(canal));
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
                await bloqueos.CargarOficioAsync("oficio.pdf", stream, TestContext.Current.CancellationToken);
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

            using var emp = sesion.PrepararPantalla(new PantallaEmpleadosProveedoresViewModel(canal));
            await emp.Buscador.BuscarTextoAsync("1710034065");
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
    public Task PantallaSocios_DesconexionGlobal_RestauraPadronOCierraSesionLimpia() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteConexionPadron();
            using var composicion = new Composicion(transporte);
            var principal = composicion.ModeloPrincipal;
            var padron = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaSociosViewModel>());
            var sesion = new ConstructorSesionEscritorio().ConCapacidades(CatalogoPermisos.RegistrarPersona);
            sesion.PrepararPantalla(padron);
            composicion.Canal.EstablecerSesion("sesion-padron-prueba");
            principal.Pantallas = [padron];
            principal.EstaAutenticado = true;
            principal.PantallaActiva = padron;

            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                await padron.ConsultarPadronCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                var modal = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("ModalConexionServidor"));
                var vista = Assert.Single(modal.GetVisualDescendants().OfType<DialogoConexionServidor>());
                var reintentar = Assert.IsType<Button>(vista.FindControl<Button>("BotonReintentarConexion"));
                var salir = Assert.IsType<Button>(vista.FindControl<Button>("BotonCerrarSesion"));
                Assert.Equal("Reintentar conexión", reintentar.Content);
                Assert.Equal("Cerrar sesión", salir.Content);
                Assert.True(modal.IsVisible);
                Assert.Null(padron.ErrorPadron);
                Assert.False(ventana.FindControl<Grid>("CarcasaPrincipal")!.IsEnabled);

                transporte.Disponible = true;
                await Assert.IsAssignableFrom<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>(reintentar.Command).ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modal.IsVisible);
                Assert.True(padron.PadronConsultado);
                Assert.True(ventana.FindControl<Grid>("CarcasaPrincipal")!.IsEnabled);

                transporte.Disponible = false;
                await padron.ConsultarPadronCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(modal.IsVisible);
                await Assert.IsAssignableFrom<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>(salir.Command).ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modal.IsVisible);
                Assert.False(principal.EstaAutenticado);
                Assert.IsType<PantallaAdministracionViewModel>(principal.PantallaActiva);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task PantallaSocios_DesconexionDeSesionAnteriorNoAbreElModal() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteDesconexionRetenida();
            using var composicion = new Composicion(transporte);
            var principal = composicion.ModeloPrincipal;
            var padron = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaSociosViewModel>());
            new ConstructorSesionEscritorio().ConCapacidades(CatalogoPermisos.RegistrarPersona).PrepararPantalla(padron);
            composicion.Canal.EstablecerSesion("sesion-anterior");
            principal.Pantallas = [padron];
            principal.EstaAutenticado = true;
            principal.PantallaActiva = padron;

            var consulta = padron.ConsultarPadronCommand.ExecuteAsync(null);
            await transporte.Iniciada.Task.WaitAsync(TestContext.Current.CancellationToken);
            composicion.Canal.EstablecerSesion("sesion-nueva");
            transporte.Respuesta.SetResult(ServidorGrpcSimulado.CrearRespuestaError(Grpc.Core.StatusCode.Unavailable));
            await consulta;
            Dispatcher.UIThread.RunJobs();

            Assert.False(principal.MostrarDialogoConexion);
        });

    private sealed class TransporteDesconexionRetenida : HttpMessageHandler
    {
        public TaskCompletionSource Iniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<HttpResponseMessage> Respuesta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Iniciada.TrySetResult();
            return Respuesta.Task.WaitAsync(cancellationToken);
        }
    }

    private sealed class TransporteConexionPadron : HttpMessageHandler
    {
        public bool Disponible { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var ruta = request.RequestUri?.AbsolutePath;
            if (!Disponible)
            {
                return Task.FromResult(ServidorGrpcSimulado.CrearRespuestaError(Grpc.Core.StatusCode.Unavailable));
            }

            if (ruta?.EndsWith("/ConsultarEstadoComando", StringComparison.Ordinal) == true)
            {
                var respuesta = ServidorGrpcSimulado.CrearRespuestaError(Grpc.Core.StatusCode.Unauthenticated);
                respuesta.TrailingHeaders.Add("codigo-error", "E-SEG-SESION");
                return Task.FromResult(respuesta);
            }

            return Task.FromResult(ServidorGrpcSimulado.CrearRespuestaOk(new ListarPadronSociosRespuesta { Exito = true }));
        }
    }

    [Fact]
    public Task PantallaSocios_ErrorPadron_SeMuestraComoFAInfoBarError() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            const string mensaje = "No se pudo consultar el padrón.";
            using var transporte = new TransporteSocios { ErrorPadron = mensaje };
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

                await modelo.ConsultarPadronCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                var aviso = Assert.Single(vista.GetLogicalDescendants().OfType<FAInfoBar>(),
                    control => control.Severity == FAInfoBarSeverity.Error);
                Assert.True(aviso.IsOpen);
                Assert.Contains(aviso.GetLogicalDescendants().OfType<SelectableTextBlock>(), texto => texto.Text == mensaje);
                Assert.Contains(vista.GetLogicalDescendants().OfType<Button>(),
                    boton => Equals(boton.Content, "Reintentar") && ReferenceEquals(boton.Command, modelo.ConsultarPadronCommand));
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task PantallaConsentimiento_UsaControlesFluentYExhibeInsignias() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSocios();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.RegistrarConsentimientoDeDatos);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaConsentimientoViewModel(canal));
            var vista = new PantallaConsentimiento { DataContext = modelo };
            modelo.PersonaId = transporte.PersonaId;
            await modelo.ConsultarCommand.ExecuteAsync(null);
            var ventana = new Window { Content = vista, Width = 1200, Height = 1000 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Single(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                Assert.Empty(vista.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.Single(modelo.Historial);
                var insignia = Assert.Single(vista.GetVisualDescendants().OfType<InsigniaEstado>());
                Assert.Equal("aprobada", insignia.Tipo);
            }
            finally
            {
                ventana.Close();
            }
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

                Assert.Single(vista.GetVisualDescendants().OfType<BuscadorSocioPredictivo>());
                Assert.Single(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                var aviso = Assert.Single(vista.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.True(aviso.IsOpen);
                Assert.False(aviso.IsClosable);
                Assert.Equal(FAInfoBarSeverity.Informational, aviso.Severity);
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

    [Fact]
    public Task Padron_AbreFichaConDobleClicYPrecargaLaBajaSoloConPermiso() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSocios();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.RegistrarPersona, CatalogoPermisos.DarDeBajaSocio);
            using var canal = sesion.ConstruirCanal();
            using var padron = sesion.PrepararPantalla(new PantallaSociosViewModel(canal));
            using var baja = sesion.PrepararPantalla(new PantallaBajaSocioViewModel(canal));
            DestinoSocios? elegido = null;
            ((IPantallaConIntencionSocios)padron).SolicitarNavegacionSocios = (destino, opcion) =>
            {
                elegido = destino;
                return destino == DestinoSocios.Baja && opcion is not null
                    ? ((IPantallaConIntencionSocios)baja).AplicarIntencionSociosAsync(new IntencionSocios(destino, opcion))
                    : Task.CompletedTask;
            };
            await padron.ConsultarPadronCommand.ExecuteAsync(null);

            var vista = new PantallaSocios { DataContext = padron };
            var ventana = new Window { Content = vista, Width = 1280, Height = 800 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();
                var fila = Assert.Single(vista.GetVisualDescendants().OfType<Border>(),
                    borde => borde.Classes.Contains("fila-datos"));
                var posicion = fila.TranslatePoint(new Point(fila.Bounds.Width * 0.35, fila.Bounds.Height / 2), ventana);
                Assert.NotNull(posicion);
                ventana.MouseDown(posicion.Value, MouseButton.Left);
                ventana.MouseUp(posicion.Value, MouseButton.Left);
                ventana.MouseDown(posicion.Value, MouseButton.Left);
                ventana.MouseUp(posicion.Value, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(DestinoSocios.Ficha, elegido);

                var boton = Assert.Single(fila.GetVisualDescendants().OfType<Button>(),
                    control => ReferenceEquals(control.Command, padron.AbrirBajaPadronCommand));
                Assert.True(boton.IsEffectivelyVisible);
                await padron.AbrirBajaPadronCommand.ExecuteAsync(Assert.IsType<FilaPadronSocio>(fila.DataContext));
                Assert.Equal(DestinoSocios.Baja, elegido);
                Assert.Equal(transporte.SocioId, baja.BajaSocioId);
                var vistaBaja = new PantallaBajaSocio { DataContext = baja };
                Assert.Empty(vistaBaja.GetLogicalDescendants().OfType<CapaDialogo>());
                Assert.Single(vistaBaja.GetLogicalDescendants().OfType<DialogoFormulario>());

                padron.AplicarSesion(new ConstructorSesionEscritorio().ConCapacidades(CatalogoPermisos.RegistrarPersona).ConstruirContextoSesion());
                Dispatcher.UIThread.RunJobs();
                Assert.False(boton.IsEffectivelyVisible);
                elegido = null;
                await padron.AbrirBajaPadronCommand.ExecuteAsync(fila.DataContext);
                Assert.Null(elegido);
            }
            finally
            {
                ventana.Close();
            }
        });



    [Fact]
    public async Task Empleados_AdmiteDocumentoNoSocioYAlEditarDescartaLaPersonaAnterior()
    {
        using var transporte = new TransporteSocios();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.RegistrarEmpleadoOProveedor);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaEmpleadosProveedoresViewModel(canal));
        modelo.RolIdTerminacion = "rol-anterior";

        await modelo.Buscador.BuscarTextoAsync("REF-2026-001");
        Assert.Equal(transporte.PersonaId, modelo.PersonaId);
        Assert.Contains("REF-2026-001", modelo.ResumenPersonaSeleccionada);

        modelo.Buscador.Texto = "0102030429";
        Assert.Empty(modelo.PersonaId);
        Assert.Empty(modelo.ResumenPersonaSeleccionada);
        Assert.Equal("rol-anterior", modelo.RolIdTerminacion);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task FormulariosSocios_DesplazanEncabezadoYCamposJuntos(bool admision) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            using var alta = new PantallaAdmisionSocioViewModel(canal);
            using var liquidacion = new PantallaLiquidacionHaberesViewModel(canal);
            UserControl vista = admision
                ? new PantallaAdmisionSocio { DataContext = alta }
                : new PantallaLiquidacionHaberes { DataContext = liquidacion };
            var ventana = new Window { Content = vista, Width = 620, Height = 350 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();
                var encabezado = Assert.Single(vista.GetVisualDescendants().OfType<SICAFIN.Escritorio.Controles.Diseno.EncabezadoPagina>());
                var scroll = Assert.Single(encabezado.GetVisualAncestors().OfType<ScrollViewer>());
                var antes = encabezado.TranslatePoint(default, vista)!.Value.Y;
                Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
                scroll.Offset = new Vector(0, 50);
                ventana.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.True(encabezado.TranslatePoint(default, vista)!.Value.Y < antes);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public async Task Empleados_EditarDuranteConsultaImpideRecuperarLaPersonaAnterior()
    {
        var iniciada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var transporte = new TransporteSocios
        {
            AntesDeResponder = async (ruta, cancellationToken) =>
            {
                if (ruta.EndsWith("/ListarPadronSocios", StringComparison.Ordinal))
                {
                    iniciada.TrySetResult();
                    await liberar.Task.WaitAsync(cancellationToken);
                }
            },
        };
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.RegistrarEmpleadoOProveedor);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaEmpleadosProveedoresViewModel(canal));

        modelo.Buscador.Texto = "0102030418";
        var consulta = modelo.Buscador.BuscarTextoAsync(modelo.Buscador.Texto);
        try
        {
            await iniciada.Task.WaitAsync(TestContext.Current.CancellationToken);
            modelo.Buscador.Texto = "0102030429";
        }
        finally
        {
            liberar.TrySetResult();
            await consulta;
        }

        Assert.Equal("0102030429", modelo.Buscador.Texto);
        Assert.Empty(modelo.PersonaId);
        Assert.Empty(modelo.ResumenPersonaSeleccionada);
    }

    [Fact]
    public async Task Padron_BusquedaSeDifere300MsYCancelaMientrasSeEscribe()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        using var transporte = new TransporteDebouncePadron();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConReloj(reloj);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaSociosViewModel(canal));
        var consultaCompletada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void AlCambiarEstado(object? _, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(PantallaSociosViewModel.CargandoPadron)
                && !modelo.CargandoPadron && modelo.PadronConsultado)
            {
                consultaCompletada.TrySetResult();
            }
        }
        modelo.PropertyChanged += AlCambiarEstado;
        try
        {
            modelo.Buscador.Texto = "Ana";
            reloj.Advance(TimeSpan.FromMilliseconds(299));
            Assert.Equal(0, transporte.Consultas);

            modelo.Buscador.Texto = "Anabel";
            reloj.Advance(TimeSpan.FromMilliseconds(299));
            Assert.Equal(0, transporte.Consultas);

            var espera = transporte.SiguienteConsulta();
            reloj.Advance(TimeSpan.FromMilliseconds(1));
            await espera.WaitAsync(TimeSpan.FromSeconds(5), ct);
            await consultaCompletada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.Equal(1, transporte.Consultas);

            modelo.Buscador.Texto = " Anabel ";
            reloj.Advance(TimeSpan.FromMilliseconds(300));
            await Task.Yield();
            Assert.Equal(1, transporte.Consultas);

            modelo.BusquedaPadron = "Inmediata";
            await modelo.Buscador.BuscarTextoAsync("Inmediata");
            Assert.Equal(2, transporte.Consultas);

            reloj.Advance(TimeSpan.FromMilliseconds(300));
            await Task.Yield();
            Assert.Equal(2, transporte.Consultas);
        }
        finally
        {
            modelo.PropertyChanged -= AlCambiarEstado;
        }
    }

    [Fact]
    public Task Padron_DebounceNoDescartaElFiltroMientrasCargaElAnterior() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            var reloj = new FakeTimeProvider();
            var iniciada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var recargada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var llamadas = 0;
            using var transporte = new TransporteSocios
            {
                AntesDeResponder = async (ruta, cancellationToken) =>
                {
                    if (ruta.EndsWith("/ListarPadronSocios", StringComparison.Ordinal)
                        && Interlocked.Increment(ref llamadas) == 1)
                    {
                        iniciada.TrySetResult();
                        await liberar.Task.WaitAsync(cancellationToken);
                    }
                },
            };
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConReloj(reloj);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaSociosViewModel(canal));
            modelo.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(modelo.CargandoPadron) && !modelo.CargandoPadron
                    && Volatile.Read(ref llamadas) == 2)
                {
                    recargada.TrySetResult();
                }
            };

            Task consulta = modelo.ConsultarPadronCommand.ExecuteAsync(null);
            try
            {
                await iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                Assert.True(modelo.CargandoPadron);
                modelo.Buscador.Texto = "Socio vigente";
                reloj.Advance(TimeSpan.FromMilliseconds(300));
                Dispatcher.UIThread.RunJobs();
            }
            finally
            {
                liberar.TrySetResult();
            }

            await consulta.WaitAsync(TimeSpan.FromSeconds(5), ct);
            await recargada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.Equal("Socio vigente", transporte.UltimaBusquedaPadron);
            Assert.True(modelo.PadronConsultado);
        });

    [Fact]
    public Task AperturaAhorro_EncabezadoSoloRecargaMientrasConsultaElListado() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            var iniciada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var transporte = new TransporteSocios
            {
                AntesDeResponder = async (ruta, cancellationToken) =>
                {
                    if (ruta.EndsWith("/ListarCuentasAhorro", StringComparison.Ordinal))
                    {
                        iniciada.TrySetResult();
                        await liberar.Task.WaitAsync(cancellationToken);
                    }
                },
            };
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.AbrirCuentaDeAhorro);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaAperturaAhorroViewModel(canal));
            var vista = new PantallaAperturaAhorro { DataContext = modelo };
            var ventana = new Window { Content = vista };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var encabezado = Assert.Single(vista.GetVisualDescendants().OfType<EncabezadoPagina>());
                Assert.False(encabezado.EstaRecargando);
                Task consulta = modelo.BuscarListadoCommand.ExecuteAsync(null);
                try
                {
                    await iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(encabezado.EstaRecargando);
                }
                finally
                {
                    liberar.TrySetResult();
                    await consulta.WaitAsync(TimeSpan.FromSeconds(5), ct);
                }

                Dispatcher.UIThread.RunJobs();
                Assert.False(encabezado.EstaRecargando);
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class TransporteDebouncePadron : HttpMessageHandler
    {
        private readonly Lock _sincronizacion = new();
        private readonly Queue<TaskCompletionSource> _esperas = new();
        private int _consultas;

        public int Consultas
        {
            get
            {
                lock (_sincronizacion)
                {
                    return _consultas;
                }
            }
        }

        public Task SiguienteConsulta()
        {
            var espera = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_sincronizacion)
            {
                _esperas.Enqueue(espera);
            }
            return espera.Task;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (_sincronizacion)
            {
                _consultas++;
                if (_esperas.Count > 0)
                {
                    _esperas.Dequeue().TrySetResult();
                }
            }
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(new ListarPadronSociosRespuesta { Exito = true }));
        }
    }

    internal sealed class TransporteSocios : HttpMessageHandler
    {
        public string? UltimaBusquedaPadron { get; private set; }
        public int UltimoTamanoPaginaPadron { get; private set; }
        public string? ErrorPadron { get; init; }
        public Func<string, CancellationToken, Task>? AntesDeResponder { get; init; }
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
            if (AntesDeResponder is { } antesDeResponder)
            {
                await antesDeResponder(ruta, ct);
            }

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

            if (ruta.EndsWith("/ListarCuentasAhorro", StringComparison.Ordinal))
            {
                var resp = ContratosGrpcPrueba.Crear(
                    "Socios.ListarCuentasAhorroRespuesta",
                    ("exito", true),
                    ("total_registros", 1L),
                    ("pagina", 1),
                    ("tamano_pagina", 8));
                ContratosGrpcPrueba.Agregar(
                    resp,
                    "cuentas",
                    ContratosGrpcPrueba.Crear(
                        "Socios.CuentaAhorroPadronResumen",
                        ("cuenta_ahorro_id", CuentaAhorroId),
                        ("socio_id", SocioId),
                        ("numero_cuenta", "AHO-0001"),
                        ("titular_nombre", "Ana P\u00e9rez"),
                        ("estado", "ACTIVA"),
                        ("fecha_apertura", "2026-12-07")));
                return ContratosGrpcPrueba.Enmarcar(resp);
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

            if (ruta.EndsWith("/ConsultarConsentimientos", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(new ConsultarConsentimientosRespuesta
                {
                    Exito = true,
                    Consentimientos =
                    {
                        new ConsentimientoResumen
                        {
                            ConsentimientoId = Guid.CreateVersion7().ToString("D"),
                            PersonaId = PersonaId,
                            Finalidad = "Prueba del historial",
                            Otorgado = true,
                            FechaUtc = "2026-01-01T12:00:00Z",
                        },
                    },
                });
            }

            if (ruta.EndsWith("/ListarPadronSocios", StringComparison.Ordinal))
            {
                if (ErrorPadron is { } errorPadron)
                {
                    return ContratosGrpcPrueba.Enmarcar(new ListarPadronSociosRespuesta
                    {
                        Exito = false,
                        Error = new SICAFIN.Contratos.Comun.Error { Mensaje = errorPadron },
                    });
                }

                var consulta = SICAFIN.Contratos.Socios.ListarPadronSociosSolicitud.Parser.ParseFrom(payload[5..]);
                UltimaBusquedaPadron = consulta.Busqueda;
                UltimoTamanoPaginaPadron = consulta.TamanoPagina;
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
                if (consulta.Identificacion.StartsWith("REF-", StringComparison.Ordinal) && consulta.TipoIdentificacion != "F")
                {
                    return ContratosGrpcPrueba.Enmarcar(new SICAFIN.Contratos.Socios.BuscarPersonaRespuesta { Exito = true });
                }
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "Socios.BuscarPersonaRespuesta",
                    ("exito", true),
                    ("encontrada", true),
                    ("persona", ContratosGrpcPrueba.Crear(
                        "Socios.PersonaResumen",
                        ("persona_id", PersonaId),
                        ("identificacion", consulta.Identificacion),
                        ("tipo_identificacion", consulta.TipoIdentificacion),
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
