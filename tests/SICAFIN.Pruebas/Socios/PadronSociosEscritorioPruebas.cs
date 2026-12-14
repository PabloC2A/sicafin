using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Escritorio")]
public sealed class PadronSociosEscritorioPruebas
{
    [Theory]
    [InlineData("SECRETARIO", false)]
    [InlineData("CAJERO", true)]
    [InlineData("ADMINISTRADOR_SISTEMA", true)]
    public Task Padron_NoNavegaNiConsultaSinAmbosRequisitos(string rol, bool conPermiso) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransportePadron();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaSociosViewModel(canal);
            var sesion = CrearSesion(rol, conPermiso);
            modelo.CambiarUsuario(sesion.UsuarioId);
            modelo.AplicarSesion(sesion);

            Assert.False(RegistroDescriptoresPantallas.Obtener(typeof(PantallaSociosViewModel))!.PuedeAcceder(sesion, modelo));
            Assert.False(modelo.PuedeConsultarPadron);
            await modelo.ConsultarPadronCommand.ExecuteAsync(null);
            Assert.Empty(transporte.Solicitudes);
            Assert.Empty(modelo.FilasPadron);
        });

    [Fact]
    public Task Padron_MuestraLaPaginaDelServicioYRetiraDatosAnteDenegacion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransportePadron();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var modelo = new PantallaSociosViewModel(canal);
            var sesion = CrearSesion("SECRETARIO", conPermiso: true);
            modelo.CambiarUsuario(sesion.UsuarioId);
            modelo.AplicarSesion(sesion);
            Assert.True(RegistroDescriptoresPantallas.Obtener(typeof(PantallaSociosViewModel))!.PuedeAcceder(sesion, modelo));
            Assert.True(modelo.PuedeConsultarPadron);
            Assert.False(modelo.PuedeGestionarPersona);

            var vista = new PantallaSocios { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var consultar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    boton => boton.Name == "BotonConsultarPadron" && boton.IsEffectivelyVisible);
                await Assert.IsAssignableFrom<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>(consultar.Command)
                    .ExecuteAsync(consultar.CommandParameter);
                Dispatcher.UIThread.RunJobs();

                var textos = vista.GetVisualDescendants().OfType<TextBlock>()
                    .Where(control => control.IsEffectivelyVisible).Select(control => control.Text).ToArray();
                Assert.Contains("Ana Salazar", textos);
                Assert.Contains("0001", textos);
                Assert.Contains("ACTIVO", textos);
                Assert.Contains("Cuenca", textos);
                Assert.Contains("0990000002", textos);
                Assert.DoesNotContain(textos, texto => texto?.StartsWith("Ingreso:", StringComparison.Ordinal) == true);
                var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(),
                    control => control.IsEffectivelyVisible);
                var encabezados = tabla.GetVisualDescendants().OfType<TextBlock>()
                    .Where(control => control.Classes.Contains("encabezado-lista-entidad"))
                    .Select(control => control.Text);
                Assert.Collection(encabezados,
                    titulo => Assert.Equal("Nombre", titulo),
                    titulo => Assert.Equal("N.º de socio", titulo),
                    titulo => Assert.Equal("Cantón", titulo),
                    titulo => Assert.Equal("Celular", titulo),
                    titulo => Assert.Equal("Estado", titulo));
                var insignia = Assert.Single(tabla.GetVisualDescendants().OfType<InsigniaEstado>());
                Assert.Equal("ACTIVO", insignia.Texto);
                Assert.Equal("ACTIVO", insignia.Tipo);
                Assert.NotNull(tabla.Pie);
                Assert.True(modelo.PuedeAvanzarPadron);
                var siguiente = Assert.Single(tabla.GetVisualDescendants().OfType<Button>(),
                    boton => Equals(boton.Content, "Siguiente") && boton.IsEffectivelyVisible);
                Assert.True(siguiente.IsEnabled);

                await Assert.IsAssignableFrom<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>(siguiente.Command)
                    .ExecuteAsync(siguiente.CommandParameter);
                Assert.Equal("0002", Assert.Single(modelo.FilasPadron).NumeroSocio);
                Assert.False(modelo.PuedeAvanzarPadron);
                Assert.True(modelo.PuedeRetrocederPadron);

                await modelo.ConsultarPadronCommand.ExecuteAsync("Anterior");
                Assert.Equal("0001", Assert.Single(modelo.FilasPadron).NumeroSocio);
                Assert.Collection(transporte.Solicitudes,
                    solicitud => Assert.Equal(string.Empty, solicitud.Cursor),
                    solicitud => Assert.Equal("0001", solicitud.Cursor),
                    solicitud => Assert.Equal(string.Empty, solicitud.Cursor));
                Assert.All(transporte.Solicitudes, solicitud => Assert.Equal(8, solicitud.TamanoPagina));

                transporte.Denegar = true;
                await modelo.ConsultarPadronCommand.ExecuteAsync(null);
                Assert.Empty(modelo.FilasPadron);
                Assert.False(modelo.PuedeAvanzarPadron);
                Assert.False(modelo.PuedeRetrocederPadron);

                transporte.Denegar = false;
                await modelo.ConsultarPadronCommand.ExecuteAsync(null);
                Assert.NotEmpty(modelo.FilasPadron);
                modelo.CambiarUsuario(null);
                Assert.Empty(modelo.FilasPadron);
                Assert.False(modelo.PuedeConsultarPadron);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task Padron_DescartaRespuestaTardiaAlCambiarDeUsuario() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransportePadron { Demorar = true };
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var modelo = new PantallaSociosViewModel(canal);
            var sesion = CrearSesion("SECRETARIO", conPermiso: true);
            modelo.CambiarUsuario(sesion.UsuarioId);
            modelo.AplicarSesion(sesion);

            var consulta = modelo.ConsultarPadronCommand.ExecuteAsync(null);
            await transporte.ConsultaIniciada.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var nuevaSesion = CrearSesion("SECRETARIO", conPermiso: true);
            modelo.CambiarUsuario(nuevaSesion.UsuarioId);
            modelo.AplicarSesion(nuevaSesion);
            transporte.ContinuarConsulta.SetResult(true);
            await consulta.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Empty(modelo.FilasPadron);
            Assert.False(modelo.PadronCargado);
            Assert.False(modelo.Ocupado);

            transporte.Demorar = false;
            await modelo.ConsultarPadronCommand.ExecuteAsync(null);
            Assert.Equal("0001", Assert.Single(modelo.FilasPadron).NumeroSocio);
        });

    [Fact]
    public Task Padron_DistingueVacioYConservaLaPaginaSiFallaLaConsulta() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransportePadron { Vacio = true };
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var modelo = new PantallaSociosViewModel(canal);
            var sesion = CrearSesion("SECRETARIO", conPermiso: true);
            modelo.CambiarUsuario(sesion.UsuarioId);
            modelo.AplicarSesion(sesion);

            await modelo.ConsultarPadronCommand.ExecuteAsync(null);
            Assert.True(modelo.MostrarPadronVacio);
            Assert.False(modelo.PuedeAvanzarPadron);

            transporte.Vacio = false;
            await modelo.ConsultarPadronCommand.ExecuteAsync(null);
            Assert.False(modelo.MostrarPadronVacio);
            Assert.True(modelo.PuedeAvanzarPadron);

            transporte.FalloTransitorio = true;
            await modelo.ConsultarPadronCommand.ExecuteAsync("Siguiente");
            Assert.Equal(1, modelo.PaginaPadron);
            Assert.Equal("0001", Assert.Single(modelo.FilasPadron).NumeroSocio);
            Assert.Contains("Se conservan los resultados anteriores.", modelo.Mensaje);

            modelo.AplicarSesion(CrearSesion("SECRETARIO", conPermiso: false));
            Assert.Empty(modelo.FilasPadron);
            Assert.False(modelo.PadronCargado);
            Assert.False(modelo.PuedeConsultarPadron);
        });

    private static ContextoSesionCliente CrearSesion(string rol, bool conPermiso) =>
        new(new ResultadoInicioSesionCliente(Guid.CreateVersion7(), Guid.CreateVersion7(), "usuario.pruebas",
            "sesion-de-prueba", [rol], conPermiso ? ["d3.consultar_socios"] : []));

    private sealed class TransportePadron : HttpMessageHandler
    {
        public List<ConsultarSociosSolicitud> Solicitudes { get; } = [];
        public bool Denegar { get; set; }
        public bool Vacio { get; set; }
        public bool FalloTransitorio { get; set; }
        public bool Demorar { get; set; }
        public TaskCompletionSource<bool> ConsultaIniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> ContinuarConsulta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/ConsultarSocios", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var cuerpo = await request.Content!.ReadAsByteArrayAsync(ct);
            var solicitud = ConsultarSociosSolicitud.Parser.ParseFrom(cuerpo, 5, cuerpo.Length - 5);
            Solicitudes.Add(solicitud);
            ConsultaIniciada.TrySetResult(true);
            if (Demorar)
            {
                await ContinuarConsulta.Task;
            }

            if (FalloTransitorio)
            {
                return ContratosGrpcPrueba.Enmarcar(new ConsultarSociosRespuesta
                {
                    Error = new Error { Codigo = "E-TEC-TRANSITORIO", Mensaje = "Intente nuevamente." },
                });
            }

            if (Vacio)
            {
                return ContratosGrpcPrueba.Enmarcar(new ConsultarSociosRespuesta { Exito = true });
            }

            if (Denegar)
            {
                return ContratosGrpcPrueba.Enmarcar(new ConsultarSociosRespuesta
                {
                    Error = new Error { Codigo = "E-SEG-PERMISO-DENEGADO", Mensaje = "No tiene permiso para consultar el padrón." },
                });
            }

            var primera = solicitud.Cursor.Length == 0;
            return ContratosGrpcPrueba.Enmarcar(new ConsultarSociosRespuesta
            {
                Exito = true,
                SiguienteCursor = primera ? "0001" : string.Empty,
                Socios = { new SocioPadronResumen
                {
                    NumeroSocio = primera ? "0001" : "0002",
                    Nombre = primera ? "Ana Salazar" : "Mateo Prueba",
                    Canton = primera ? "Cuenca" : string.Empty,
                    Celular = primera ? "0990000002" : string.Empty,
                    Estado = "ACTIVO",
                } },
            });
        }
    }
}
