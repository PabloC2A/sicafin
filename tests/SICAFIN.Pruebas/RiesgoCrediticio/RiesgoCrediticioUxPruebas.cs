using System.Net;
using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.RiesgoCrediticio;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.RiesgoCrediticio;

[Trait("Categoria", "Escritorio")]
public sealed class RiesgoCrediticioUxPruebas
{
    [Fact]
    public void TipoActivoYResumenNoExponenCodigosInternosNiIdentificadores()
    {
        var codigoInterno = Guid.CreateVersion7().ToString("D");
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaCalificacionYProvisionesViewModel(canal)
        {
            InversionActivoId = codigoInterno,
        };
        using var castigo = new PantallaCastigoCreditoViewModel(canal)
        {
            CreditoId = codigoInterno,
            SolicitudAprobacionId = codigoInterno,
        };

        Assert.Equal("Cuenta por cobrar", PantallaCalificacionYProvisionesViewModel.EtiquetaTipoActivo("CUENTA_POR_COBRAR"));
        Assert.Equal("Inversión", modelo.TiposOtroActivo[0].Etiqueta);
        Assert.DoesNotContain(codigoInterno, modelo.ResumenInversionActivo, StringComparison.Ordinal);
        Assert.DoesNotContain(codigoInterno, castigo.ResumenCreditoCastigo, StringComparison.Ordinal);
        Assert.DoesNotContain(codigoInterno, castigo.ResumenAprobacionCastigo, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task InformePobladoConservaColumnasALosAnchosHabitualYAmplio(int ancho) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteInforme();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-riesgo-ux");
            using var modelo = new PantallaCalificacionYProvisionesViewModel(canal) { IndicePestana = 2 };
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.InformeId = Guid.CreateVersion7().ToString("D");
            var vista = new PantallaCalificacionYProvisiones { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = ancho, Height = 900 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                await modelo.ConsultarInformeCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                Assert.False(modelo.PaginadorRenglones.Vacio);
                Assert.DoesNotContain(Guid.Parse(transporte.InformeId).ToString("D"), modelo.ResumenInforme, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("Aprobado", modelo.ResumenInforme, StringComparison.Ordinal);
                var tablas = vista.GetVisualDescendants().OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>()
                    .Where(tabla => tabla.IsEffectivelyVisible)
                    .ToArray();
                Assert.NotEmpty(tablas);
                Assert.All(tablas, tabla => Assert.True(tabla.Bounds.Width > 0));
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task EditarIdentificadorDescartaElContextoDelInformeAnterior() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteInforme();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-riesgo-ux");
            using var modelo = new PantallaCalificacionYProvisionesViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.InformeId = Guid.CreateVersion7().ToString("D");

            await modelo.ConsultarInformeCommand.ExecuteAsync(null);

            Assert.Contains("Aprobado", modelo.ResumenInforme, StringComparison.Ordinal);
            Assert.Single(modelo.PaginadorRenglones.Elementos);
            modelo.InformeId = Guid.CreateVersion7().ToString("D");

            Assert.Empty(modelo.ResumenInforme);
            Assert.True(modelo.PaginadorRenglones.Vacio);
        });

    [Fact]
    public async Task CastigoNoRecuperaCreditoAnteriorAlLimpiarBuscador()
    {
        using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
        using var modelo = new ConstructorSesionEscritorio()
            .ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.CastigarCredito)
            .PrepararPantalla(new PantallaCastigoCreditoViewModel(canal));
        canal.Operativo.UltimoCreditoId = Guid.CreateVersion7().ToString("D");
        canal.Operativo.UltimoNumeroOperacionCredito = "OP-ANTERIOR";
        modelo.ResolucionId = Guid.CreateVersion7().ToString("D");

        var credito = new SICAFIN.Escritorio.Controles.OpcionBusquedaCredito(
            Guid.CreateVersion7().ToString("D"), "OP-NUEVA", "Ana Pérez", "****0123", "Vigente", "$ 5,00",
            "OP-NUEVA · Ana Pérez · $ 5,00");
        await modelo.BuscadorCredito.SeleccionarAsync(credito);
        Assert.Equal(credito.Etiqueta, modelo.ResumenCreditoCastigo);
        modelo.CastigarCreditoCommand.Execute(null);
        Assert.True(modelo.MostrarConfirmacion);

        modelo.BuscadorCredito.Limpiar();
        Assert.Empty(modelo.CreditoId);
        Assert.False(modelo.MostrarConfirmacion);
        modelo.CastigarCreditoCommand.Execute(null);
        Assert.False(modelo.MostrarConfirmacion);
        Assert.DoesNotContain("OP-ANTERIOR", modelo.ResumenCreditoCastigo, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("crédito")]
    [InlineData("resolución")]
    [InlineData("solicitud de aprobación")]
    [InlineData("desmontaje")]
    public Task CambiarContextoDeCastigoCancelaLaConfirmacionCapturada(string campo) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteCastigo();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaCastigoCreditoViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.CreditoId = Guid.CreateVersion7().ToString("D");
            modelo.ResolucionId = Guid.CreateVersion7().ToString("D");
            modelo.SolicitudAprobacionId = Guid.CreateVersion7().ToString("D");
            modelo.CastigarCreditoCommand.Execute(null);
            Assert.True(modelo.MostrarConfirmacion);

            if (campo == "desmontaje")
            {
                var ventana = new Window { Content = new PantallaCastigoCredito { DataContext = modelo } };
                ventana.Show();
                try
                {
                    ventana.Content = null;
                    Dispatcher.UIThread.RunJobs();
                    Assert.False(modelo.MostrarConfirmacion);
                }
                finally
                {
                    ventana.Close();
                }
            }

            switch (campo)
            {
                case "crédito":
                    modelo.CreditoId = Guid.CreateVersion7().ToString("D");
                    break;
                case "resolución":
                    modelo.ResolucionId = Guid.CreateVersion7().ToString("D");
                    break;
                case "solicitud de aprobación":
                    modelo.SolicitudAprobacionId = Guid.CreateVersion7().ToString("D");
                    break;
            }

            await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Equal(0, transporte.Llamadas);
        });

    [Fact]
    public Task InformesPaginadosPermitenConsultarLaFilaSinUuidYDescartarAdjuntoAlCambiarFiltro() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteListadoInformes();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-riesgo-listado");
            using var modelo = new PantallaCalificacionYProvisionesViewModel(canal) { IndicePestana = 2 };
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var vista = new PantallaCalificacionYProvisiones { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1080, Height = 900 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                await modelo.BuscarInformesCommand.ExecuteAsync(null);
                Assert.Equal(8, modelo.Elementos.Count);
                Assert.Equal(9, modelo.TotalRegistros);
                await modelo.PaginaSiguienteCommand.ExecuteAsync(null);
                Assert.Equal(2, modelo.PaginaActual);
                var fila = Assert.Single(modelo.Elementos);
                Assert.Equal("Aprobado", fila.Estado);
                Assert.DoesNotContain(transporte.InformeId, fila.Corte, StringComparison.Ordinal);
                await modelo.ConsultarFilaInformeCommand.ExecuteAsync(fila);
                Assert.Equal(transporte.InformeId, modelo.InformeId);
                Assert.Equal(transporte.ArchivoId, modelo.ArchivoInformeId);
                Assert.Equal("Archivo vinculado al informe", Assert.Single(modelo.ArchivosInformeDisponibles).Etiqueta);

                modelo.BusquedaInformes = "2092";
                Assert.Empty(modelo.Elementos);
                Assert.Empty(modelo.InformeId);
                Assert.Empty(modelo.ArchivoInformeId);
                Assert.Empty(modelo.ArchivosInformeDisponibles);
                Assert.Empty(modelo.ResumenInforme);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task CambiarFiltroCancelaUnaConsultaDelInformeDeSesionSinSeleccionExplicita() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteListadoInformes(retenerDetalle: true);
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-riesgo-filtro");
            using var modelo = new PantallaCalificacionYProvisionesViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            canal.Operativo.UltimoInformeCalificacionId = transporte.InformeId;

            var consulta = modelo.ConsultarInformeCommand.ExecuteAsync(null);
            var ct = TestContext.Current.CancellationToken;
            try
            {
                await transporte.DetalleIniciado.Task.WaitAsync(ct);
                modelo.BusquedaInformes = "2092";
            }
            finally
            {
                transporte.LiberarDetalle.TrySetResult();
            }

            await consulta.WaitAsync(ct);
            Assert.Empty(modelo.InformeId);
            Assert.Empty(modelo.ResumenInforme);
            Assert.Empty(modelo.ArchivosInformeDisponibles);
        });

    private sealed class TransporteListadoInformes(bool retenerDetalle = false) : HttpMessageHandler
    {
        public string InformeId { get; } = Guid.CreateVersion7().ToString("D");
        public string ArchivoId { get; } = Guid.CreateVersion7().ToString("D");
        public TaskCompletionSource DetalleIniciado { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource LiberarDetalle { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var ruta = request.RequestUri?.AbsolutePath ?? string.Empty;
            var contenido = Assert.IsAssignableFrom<HttpContent>(request.Content);
            var bytes = await contenido.ReadAsByteArrayAsync(cancellationToken);
            if (ruta.EndsWith("/ListarInformesCalificacion", StringComparison.Ordinal))
            {
                var consulta = ListarInformesCalificacionSolicitud.Parser.ParseFrom(bytes[5..]);
                Assert.Equal(8, consulta.TamanoPagina);
                var respuesta = new ListarInformesCalificacionRespuesta { Exito = true, TotalRegistros = 9, Pagina = consulta.Pagina };
                for (var i = 0; i < (consulta.Pagina == 1 ? 8 : 1); i++)
                {
                    respuesta.Filas.Add(new InformeCalificacionResumen
                    {
                        InformeCalificacionId = consulta.Pagina == 2 ? InformeId : Guid.CreateVersion7().ToString("D"),
                        FechaCorte = "2091-03-31",
                        Estado = "APROBADO",
                    });
                }

                return ContratosGrpcPrueba.Enmarcar(respuesta);
            }

            Assert.EndsWith("/ConsultarInformeCalificacion", ruta, StringComparison.Ordinal);
            var detalle = ConsultarInformeCalificacionSolicitud.Parser.ParseFrom(bytes[5..]);
            Assert.Equal(InformeId, detalle.InformeCalificacionId);
            if (retenerDetalle)
            {
                DetalleIniciado.TrySetResult();
                await LiberarDetalle.Task.WaitAsync(cancellationToken);
            }
            return ContratosGrpcPrueba.Enmarcar(new InformeCalificacionRespuesta
            {
                Exito = true,
                Informe = new InformeCalificacionContrato
                {
                    InformeCalificacionId = InformeId,
                    FechaCorte = "2091-03-31",
                    Estado = "APROBADO",
                    ArchivoId = ArchivoId,
                },
            });
        }
    }

    private sealed class TransporteInforme : HttpMessageHandler
    {
        public string InformeId { get; } = Guid.CreateVersion7().ToString("D");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.EndsWith("/ConsultarInformeCalificacion", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var linea = ContratosGrpcPrueba.Crear(
                "RiesgoCrediticio.LineaInformeCalificacionContrato",
                ("renglon", 1),
                ("tipo_activo", "INVERSION"),
                ("categoria", "A"),
                ("agrupacion", "Segmento representativo"),
                ("saldo", ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", 120000L))),
                ("provision_requerida", ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", 10000L))),
                ("provision_constituida", ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", 5000L))),
                ("ajuste_requerido", ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", 5000L))));
            var informe = ContratosGrpcPrueba.Crear(
                "RiesgoCrediticio.InformeCalificacionContrato",
                ("informe_calificacion_id", InformeId),
                ("periodo_contable_id", Guid.CreateVersion7().ToString("D")),
                ("fecha_corte", "2026-12-01"),
                ("estado", "APROBADO"),
                ("total_ajuste_requerido", ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", 5000L))));
            ContratosGrpcPrueba.Agregar(informe, "renglones", linea);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(
                ContratosGrpcPrueba.Crear("RiesgoCrediticio.InformeCalificacionRespuesta", ("exito", true), ("informe", informe))));
        }
    }

    private sealed class TransporteCastigo : HttpMessageHandler
    {
        public int Llamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(
                ContratosGrpcPrueba.Crear("RiesgoCrediticio.CastigarCreditoRespuesta", ("exito", false))));
        }
    }
}
