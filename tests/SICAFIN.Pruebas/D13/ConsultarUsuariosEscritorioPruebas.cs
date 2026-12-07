using System.Buffers.Binary;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using Grpc.Core;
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

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public Task CrearUsuario_ReconsultaElFiltroSinPerderConfirmacionNiFilas(bool coincidePorPersona, bool fallaRefresco) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteUsuarios
            {
                AdmiteAlta = true,
                CoincidePorPersona = coincidePorPersona,
                FallaSegundaConsulta = fallaRefresco,
            };
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaUsuariosViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.TextoBusqueda = "ana";
            await pantalla.AplicarFiltroCommand.ExecuteAsync(null);
            var primeraFila = pantalla.PaginadorUsuarios.Elementos[0];

            pantalla.PersonaId = Guid.CreateVersion7().ToString("D");
            pantalla.NombreUsuario = "beatriz";
            pantalla.ContraseniaInicial = "clave-de-prueba";
            pantalla.FechaAlta = "2026-12-07";
            pantalla.RolesInicialesTexto = $"{Guid.CreateVersion7():D};2026-12-07;";
            await pantalla.CrearUsuarioCommand.ExecuteAsync(null);

            Assert.Equal(2, transporte.Solicitudes.Count);
            Assert.All(transporte.Solicitudes, solicitud => Assert.Equal("ana", solicitud.FiltroTexto));
            Assert.Equal(transporte.IdCuentaCreada, pantalla.UsuarioId);
            Assert.Contains("Usuario creado", pantalla.Mensaje);
            Assert.Equal(coincidePorPersona, pantalla.PaginadorUsuarios.Elementos.Any(fila => fila.Codigo == "beatriz"));
            if (fallaRefresco)
            {
                Assert.Equal(primeraFila, pantalla.PaginadorUsuarios.Elementos[0]);
                Assert.Contains("Se conservan los resultados anteriores", pantalla.Mensaje);
            }
        });

    private sealed class TransporteUsuarios : HttpMessageHandler
    {
        public List<ConsultarUsuariosSolicitud> Solicitudes { get; } = [];
        public bool EsperarRespuesta { get; init; }
        public bool AdmiteAlta { get; init; }
        public bool CoincidePorPersona { get; init; }
        public bool FallaSegundaConsulta { get; init; }
        public string IdCuentaCreada { get; } = Guid.CreateVersion7().ToString("D");
        public TaskCompletionSource SolicitudRecibida { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource LiberarRespuesta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.AbsolutePath;
            if (ruta.EndsWith("/CrearUsuario", StringComparison.Ordinal))
            {
                Assert.True(AdmiteAlta);
                return Enmarcar(new CrearUsuarioRespuesta
                {
                    Exito = true, UsuarioId = IdCuentaCreada, NombreUsuario = "beatriz", Estado = "ACTIVO",
                });
            }

            Assert.EndsWith("/ConsultarUsuarios", ruta, StringComparison.Ordinal);
            Assert.Equal("sesion-de-prueba", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var cuerpo = await request.Content!.ReadAsByteArrayAsync(ct);
            Solicitudes.Add(ConsultarUsuariosSolicitud.Parser.ParseFrom(cuerpo[5..]));
            if (FallaSegundaConsulta && Solicitudes.Count == 2)
            {
                throw new RpcException(new Status(StatusCode.Unavailable, "Sin conexión"));
            }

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

            if (CoincidePorPersona && Solicitudes.Count == 2)
            {
                respuesta.Usuarios.Insert(0, new UsuarioResumenContrato
                {
                    UsuarioId = IdCuentaCreada,
                    NombreUsuario = "beatriz",
                    NombrePersona = "Ana Beatriz",
                    Estado = "ACTIVO",
                });
            }

            return Enmarcar(respuesta);
        }

        private static HttpResponseMessage Enmarcar(IMessage respuesta)
        {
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
