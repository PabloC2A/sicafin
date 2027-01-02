using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Reportes;

[Trait("Categoria", "Escritorio")]
public sealed class ListarEmisionesFinancierasEscritorioPruebas
{
    [Fact]
    public Task Emisiones_AutocargaFiltraNavegaYDescartaSeleccionObsoleta() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            using var transporte = new TransporteEmisiones();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(CatalogoPermisos.EmitirEstadosFinancieros);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaEstadosFinancierosViewModel(canal));
            var vista = new PantallaEstadosFinancieros { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1280, Height = 850 };
            ventana.Show();
            try
            {
                modelo.NotificarApertura();
                await transporte.PrimeraConsulta.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                await modelo.CargaActual.WaitAsync(TimeSpan.FromSeconds(5), ct);
                var inicial = Assert.Single(transporte.Consultas);
                Assert.Equal(8, inicial.TamanoPagina);
                Assert.Equal(9, modelo.TotalEstados);
                Assert.Equal(8, modelo.PaginadorEstados.Elementos.Count);
                Dispatcher.UIThread.RunJobs();
                var primera = modelo.PaginadorEstados.Elementos[0];
                Assert.Contains(vista.GetVisualDescendants().OfType<Button>(),
                    b => b.IsEffectivelyVisible && Equals(b.CommandParameter, primera));
                modelo.AbrirFormularioFirmaCommand.Execute(primera);
                Assert.Equal(primera.ReporteEmitidoId, modelo.ReporteFirmarId);
                modelo.CerrarFormularioFlotanteCommand.Execute(null);

                await modelo.PaginaSiguienteCommand.ExecuteAsync(null);
                Assert.Equal(2, modelo.PaginaActual);
                Assert.Single(modelo.PaginadorEstados.Elementos);

                modelo.PeriodoFiltro = "2026-12";
                modelo.VersionFiltro = "2";
                Assert.Null(modelo.EstadoSeleccionado);
                Assert.Empty(modelo.ReporteFirmarId);
                Assert.Empty(modelo.PaginadorEstados.Elementos);
                modelo.AbrirFormularioFirmaCommand.Execute(primera);
                Assert.Null(modelo.ModeloFormularioFlotante);
                await modelo.BuscarEmisionesCommand.ExecuteAsync(null);
                var filtro = transporte.Consultas.Last();
                Assert.Equal("2026-12", filtro.Periodo);
                Assert.Equal(2, filtro.Version);
                Assert.Equal(1, filtro.Pagina);
                Assert.True(modelo.MostrarEmisionesVacias);

                modelo.CambiarUsuario(Guid.CreateVersion7());
                Assert.Empty(modelo.PeriodoFiltro);
                Assert.Empty(modelo.VersionFiltro);
                Assert.Empty(modelo.PaginadorEstados.Elementos);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public async Task PreservarSeleccion_RevinculaFilaActualizadaYLimpiaSiFallaOVacia()
    {
        var ct = TestContext.Current.CancellationToken;
        var periodoId = Guid.CreateVersion7().ToString("D");
        var reporteEmitidoId = Guid.CreateVersion7().ToString("D");
        using var transporte = new TransporteEmisiones
        {
            ResponderEmision = (_, _) =>
            {
                var respuesta = new EstadoFinancieroEmitidoRespuesta
                {
                    Exito = true,
                    EstadoFinanciero = new EstadoFinancieroEmitidoDatos
                    {
                        ReporteEmitidoId = reporteEmitidoId,
                        PeriodoContableId = periodoId,
                        TipoEstado = "RESULTADOS",
                        FechaCorte = "2026-12-31",
                        Version = 1,
                        Estado = "EMITIDO",
                    },
                };
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
            },
            ResponderListado = (solicitud, _) =>
            {
                var respuesta = new ListarEmisionesFinancierasRespuesta
                {
                    Exito = true,
                    TotalRegistros = 1,
                    Pagina = solicitud.Pagina,
                    Filas =
                    {
                        new EmisionFinancieraResumen
                        {
                            ReporteEmitidoId = reporteEmitidoId,
                            Periodo = "2026-12",
                            FechaCorte = "2026-12-31",
                            TipoEstado = "RESULTADOS",
                            Estado = "VALIDADO",
                            Version = 2,
                        },
                    },
                };
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
            },
        };
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.EmitirEstadosFinancieros);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaEstadosFinancierosViewModel(canal));
        modelo.PeriodoEmisionId = periodoId;

        await modelo.EmitirEstadoFinancieroCommand.ExecuteAsync(null).WaitAsync(ct);
        await modelo.CargaActual.WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.NotNull(modelo.EstadoSeleccionado);
        Assert.Equal(reporteEmitidoId, modelo.EstadoSeleccionado.ReporteEmitidoId);
        Assert.Equal(2, modelo.EstadoSeleccionado.Version);
        Assert.Equal(reporteEmitidoId, modelo.ReporteFirmarId);
        Assert.Equal(reporteEmitidoId, modelo.EmisionAnteriorId);

        // Si el refresco posterior devuelve error, no conserva IDs obsoletos.
        transporte.ResponderListado = (_, _) => Task.FromResult(ContratosGrpcPrueba.Enmarcar(new ListarEmisionesFinancierasRespuesta
        {
            Exito = false,
            Error = new Error { Codigo = "FALLO_CONSULTA", Mensaje = "No disponible." },
        }));
        await modelo.EmitirEstadoFinancieroCommand.ExecuteAsync(null).WaitAsync(ct);
        await modelo.CargaActual.WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Null(modelo.EstadoSeleccionado);
        Assert.Empty(modelo.ReporteFirmarId);
        Assert.Empty(modelo.EmisionAnteriorId);
        Assert.Equal("No disponible.", modelo.ErrorEmisiones);

        // Si el refresco posterior devuelve lista vacía, tampoco conserva IDs obsoletos.
        transporte.ResponderListado = (solicitud, _) => Task.FromResult(ContratosGrpcPrueba.Enmarcar(new ListarEmisionesFinancierasRespuesta
        {
            Exito = true,
            TotalRegistros = 0,
            Pagina = solicitud.Pagina,
        }));
        await modelo.EmitirEstadoFinancieroCommand.ExecuteAsync(null).WaitAsync(ct);
        await modelo.CargaActual.WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Null(modelo.EstadoSeleccionado);
        Assert.Empty(modelo.ReporteFirmarId);
        Assert.Empty(modelo.EmisionAnteriorId);
        Assert.True(modelo.MostrarEmisionesVacias);
    }

    [Fact]
    public async Task PaginaFueraDeRango_ReintentaUnaSolaVezEnUltimaPagina()
    {
        var ct = TestContext.Current.CancellationToken;
        var llamada = 0;
        var filaUnica = Guid.CreateVersion7().ToString("D");
        using var transporte = new TransporteEmisiones
        {
            ResponderListado = (solicitud, _) =>
            {
                llamada++;
                var respuesta = new ListarEmisionesFinancierasRespuesta
                {
                    Exito = true,
                    Pagina = solicitud.Pagina,
                };
                if (llamada == 1)
                {
                    respuesta.TotalRegistros = 9;
                    for (var i = 0; i < 8; i++)
                    {
                        respuesta.Filas.Add(CrearResumen(Guid.CreateVersion7().ToString("D")));
                    }
                }
                else if (llamada == 2)
                {
                    // Página 2 queda fuera de rango al reducirse el total a 8 registros.
                    respuesta.TotalRegistros = 8;
                }
                else
                {
                    respuesta.TotalRegistros = 8;
                    respuesta.Filas.Add(CrearResumen(filaUnica));
                }

                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
            },
        };
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.EmitirEstadosFinancieros);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaEstadosFinancierosViewModel(canal));

        await modelo.BuscarEmisionesCommand.ExecuteAsync(null).WaitAsync(ct);
        Assert.Equal(2, modelo.TotalPaginas);

        await modelo.PaginaSiguienteCommand.ExecuteAsync(null).WaitAsync(ct);
        var paginas = transporte.Consultas.Select(static c => c.Pagina).ToArray();
        Assert.Equal([1, 2, 1], paginas);
        Assert.Equal(1, modelo.PaginaActual);
        Assert.Equal(8, modelo.TotalRegistros);
        Assert.Equal(filaUnica, Assert.Single(modelo.PaginadorEstados.Elementos).ReporteEmitidoId);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task VersionFiltroInvalida_MuestraErrorSinConsultarServidor(string versionInvalida)
    {
        var ct = TestContext.Current.CancellationToken;
        using var transporte = new TransporteEmisiones();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.EmitirEstadosFinancieros);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaEstadosFinancierosViewModel(canal));

        modelo.VersionFiltro = versionInvalida;
        await modelo.BuscarEmisionesCommand.ExecuteAsync(null).WaitAsync(ct);

        Assert.Equal("Ingrese un número de versión válido.", modelo.ErrorEmisiones);
        Assert.False(modelo.CargandoEmisiones);
        Assert.Empty(transporte.Consultas);
    }

    [Fact]
    public async Task RespuestaSinExitoYRpcException_MuestranErrorYNotificanSesion()
    {
        var ct = TestContext.Current.CancellationToken;
        var codigosNotificados = new List<string?>();
        using var transporte = new TransporteEmisiones
        {
            ResponderListado = (_, _) => Task.FromResult(ContratosGrpcPrueba.Enmarcar(new ListarEmisionesFinancierasRespuesta
            {
                Exito = false,
                Error = new Error { Codigo = "SESION_EXPIRADA", Mensaje = "Sesión vencida." },
            })),
        };
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.EmitirEstadosFinancieros);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaEstadosFinancierosViewModel(canal));
        modelo.ErrorSesion += codigo => codigosNotificados.Add(codigo);

        await modelo.BuscarEmisionesCommand.ExecuteAsync(null).WaitAsync(ct);
        Assert.Equal("Sesión vencida.", modelo.ErrorEmisiones);
        Assert.Equal(["SESION_EXPIRADA"], codigosNotificados);

        transporte.ResponderListado = (_, _) => Task.FromResult(CrearErrorGrpc("16", "NO_AUTENTICADO"));
        await modelo.BuscarEmisionesCommand.ExecuteAsync(null).WaitAsync(ct);
        Assert.Equal("No se pudieron consultar las emisiones financieras. Intente recargar.", modelo.ErrorEmisiones);
        Assert.Equal(["SESION_EXPIRADA", "NO_AUTENTICADO"], codigosNotificados);
        Assert.False(modelo.CargandoEmisiones);
    }

    [Fact]
    public async Task SesionBloqueada_NoMuestraErrorNiDejaCargando()
    {
        var ct = TestContext.Current.CancellationToken;
        using var transporte = new TransporteEmisiones();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.EmitirEstadosFinancieros);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaEstadosFinancierosViewModel(canal));
        canal.EstablecerBloqueoSesion(true);

        await modelo.BuscarEmisionesCommand.ExecuteAsync(null).WaitAsync(ct);

        Assert.Empty(modelo.ErrorEmisiones);
        Assert.False(modelo.CargandoEmisiones);
        Assert.Empty(transporte.Consultas);
    }

    [Fact]
    public async Task SinPermiso_NoConsultaYLimpiaListadoAlRevocarCapacidad()
    {
        var ct = TestContext.Current.CancellationToken;
        using var transporte = new TransporteEmisiones();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(CatalogoPermisos.EmitirEstadosFinancieros);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaEstadosFinancierosViewModel(canal));

        await modelo.BuscarEmisionesCommand.ExecuteAsync(null).WaitAsync(ct);
        Assert.NotEmpty(modelo.PaginadorEstados.Elementos);
        Assert.Single(transporte.Consultas);

        modelo.AplicarSesion(new ConstructorSesionEscritorio().ConstruirContextoSesion());
        Assert.False(modelo.PuedeConsultarEmisiones);
        Assert.Empty(modelo.PaginadorEstados.Elementos);

        await modelo.BuscarEmisionesCommand.ExecuteAsync(null).WaitAsync(ct);
        Assert.Single(transporte.Consultas);
    }

    private static EmisionFinancieraResumen CrearResumen(string reporteId) => new()
    {
        ReporteEmitidoId = reporteId,
        Periodo = "2026-12",
        FechaCorte = "2026-12-31",
        TipoEstado = "RESULTADOS",
        Estado = "VALIDADO",
        Version = 1,
    };

    private static HttpResponseMessage CrearErrorGrpc(string estadoGrpc, string codigoError)
    {
        var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Version = HttpVersion.Version20,
            Content = new ByteArrayContent([]),
        };
        respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        respuesta.TrailingHeaders.Add("grpc-status", estadoGrpc);
        respuesta.TrailingHeaders.Add("codigo-error", codigoError);
        return respuesta;
    }

    private sealed class TransporteEmisiones : HttpMessageHandler
    {
        public ConcurrentQueue<ListarEmisionesFinancierasSolicitud> Consultas { get; } = new();
        public TaskCompletionSource PrimeraConsulta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Func<ListarEmisionesFinancierasSolicitud, CancellationToken, Task<HttpResponseMessage>>? ResponderListado { get; set; }
        public Func<EmitirEstadoFinancieroSolicitud, CancellationToken, Task<HttpResponseMessage>>? ResponderEmision { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var ruta = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (ruta.EndsWith("/EmitirEstadoFinanciero", StringComparison.Ordinal))
            {
                var cuerpoEmision = await Assert.IsAssignableFrom<HttpContent>(request.Content).ReadAsByteArrayAsync(cancellationToken);
                var solicitudEmision = EmitirEstadoFinancieroSolicitud.Parser.ParseFrom(cuerpoEmision[5..]);
                if (ResponderEmision is not null)
                {
                    return await ResponderEmision(solicitudEmision, cancellationToken);
                }

                return ContratosGrpcPrueba.Enmarcar(new EstadoFinancieroEmitidoRespuesta { Exito = false });
            }

            if (!ruta.EndsWith("/ListarEmisionesFinancieras", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(new SICAFIN.Contratos.ControlAcceso.ConsultarUsuariosRespuesta { Exito = true });
            }

            var content = Assert.IsAssignableFrom<HttpContent>(request.Content);
            var contenido = await content.ReadAsByteArrayAsync(cancellationToken);
            var consulta = ListarEmisionesFinancierasSolicitud.Parser.ParseFrom(contenido[5..]);
            Consultas.Enqueue(consulta);
            PrimeraConsulta.TrySetResult();

            if (ResponderListado is not null)
            {
                return await ResponderListado(consulta, cancellationToken);
            }

            var respuesta = new ListarEmisionesFinancierasRespuesta
            {
                Exito = true,
                TotalRegistros = consulta.HasVersion ? 0 : 9,
                Pagina = consulta.Pagina,
            };
            var cantidad = consulta.HasVersion ? 0 : consulta.Pagina == 1 ? 8 : 1;
            for (var i = 0; i < cantidad; i++)
            {
                respuesta.Filas.Add(CrearResumen(Guid.CreateVersion7().ToString("D")));
            }

            return ContratosGrpcPrueba.Enmarcar(respuesta);
        }
    }
}
