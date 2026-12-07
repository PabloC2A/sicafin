using System.Buffers.Binary;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.D13;

[Trait("Categoria", "Escritorio")]
public sealed class ConsultarUsuariosEscritorioPruebas
{
    [Fact]
    public Task Buscar_ConsultaServidorYPaginaOchoUsuariosSinCapturasDeEscritura() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteUsuarios();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaUsuariosViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.TextoBusqueda = "  Ana  ";

            var buscar = Assert.IsAssignableFrom<IAsyncRelayCommand>(pantalla.AplicarFiltroCommand);
            await buscar.ExecuteAsync(null);

            Assert.Equal("Ana", Assert.Single(transporte.Solicitudes).FiltroTexto);
            Assert.Equal(8, pantalla.PaginadorUsuarios.Elementos.Count);
            Assert.Equal(2, pantalla.PaginadorUsuarios.TotalPaginas);
            var fila = pantalla.PaginadorUsuarios.Elementos[0];
            Assert.Equal("Ana 0", fila.Nombres);
            Assert.Equal("Contador", fila.Rol);
            Assert.Equal("Bloqueado", fila.Estado);
            Assert.Null(fila.UltimoAcceso);
            pantalla.UsuarioSeleccionado = fila;
            Assert.Equal(fila.UsuarioId, pantalla.UsuarioAccesoId);
            pantalla.PaginadorUsuarios.PaginaActual = 2;
            Assert.Single(pantalla.PaginadorUsuarios.Elementos);

            pantalla.CambiarUsuario(Guid.CreateVersion7());
            Assert.Empty(pantalla.PaginadorUsuarios.Elementos);
            Assert.Null(pantalla.UsuarioSeleccionado);
        });

    [Fact]
    public Task Buscar_DescartaLaRespuestaSiCambiaLaSesion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteUsuarios { EsperarRespuesta = true };
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaUsuariosViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());

            var buscar = Assert.IsAssignableFrom<IAsyncRelayCommand>(pantalla.AplicarFiltroCommand);
            var consulta = buscar.ExecuteAsync(null);
            await transporte.SolicitudRecibida.Task.WaitAsync(TimeSpan.FromSeconds(5));
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            transporte.LiberarRespuesta.SetResult();
            await consulta;

            Assert.Empty(pantalla.PaginadorUsuarios.Elementos);
            Assert.Null(pantalla.UsuarioSeleccionado);
            Assert.False(pantalla.Ocupado);
        });

    private sealed class TransporteUsuarios : HttpMessageHandler
    {
        public List<ConsultarUsuariosSolicitud> Solicitudes { get; } = [];
        public bool EsperarRespuesta { get; init; }
        public TaskCompletionSource SolicitudRecibida { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource LiberarRespuesta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/ConsultarUsuarios", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            Assert.Equal("sesion-de-prueba", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var cuerpo = await request.Content!.ReadAsByteArrayAsync(ct);
            Solicitudes.Add(ConsultarUsuariosSolicitud.Parser.ParseFrom(cuerpo[5..]));
            SolicitudRecibida.TrySetResult();
            if (EsperarRespuesta)
            {
                await LiberarRespuesta.Task.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
            }

            var respuesta = new ConsultarUsuariosRespuesta { Exito = true };
            for (var i = 0; i < 9; i++)
            {
                var usuario = new UsuarioResumenContrato
                {
                    UsuarioId = Guid.CreateVersion7().ToString("D"),
                    NombreUsuario = $"ana{i}",
                    NombrePersona = $"Ana {i}",
                    Estado = "BLOQUEADO",
                };
                usuario.Roles.Add(new AsignacionRolUsuarioResumenContrato { NombreRol = "Contador" });
                respuesta.Usuarios.Add(usuario);
            }

            var payload = respuesta.ToByteArray();
            var bytes = new byte[5 + payload.Length];
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), payload.Length);
            payload.CopyTo(bytes, 5);
            var mensaje = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent(bytes),
            };
            mensaje.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
            mensaje.TrailingHeaders.Add("grpc-status", "0");
            return mensaje;
        }
    }
}
