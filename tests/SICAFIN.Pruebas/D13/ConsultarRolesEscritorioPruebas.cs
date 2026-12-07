using System.Buffers.Binary;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using Google.Protobuf;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.D13;

[Trait("Categoria", "Escritorio")]
public sealed class ConsultarRolesEscritorioPruebas
{
    [Fact]
    public Task Buscar_UsaRolesDelServidorYPaginaOchoPorHoja() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteRoles();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaCrearRolViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.BusquedaRoles = "  perfiles  ";

            await pantalla.BuscarRolesCommand.ExecuteAsync(null);

            Assert.Equal("perfiles", transporte.Filtro);
            Assert.Equal(8, pantalla.PaginadorRoles.Elementos.Count);
            Assert.Equal(2, pantalla.PaginadorRoles.TotalPaginas);
            var primero = pantalla.PaginadorRoles.Elementos[0];
            Assert.Equal("Perfil 0", primero.Nombre);
            Assert.Equal("d13.consultar (3500 ct)", Assert.Single(primero.Permisos));
            pantalla.RolSeleccionado = primero;
            pantalla.PaginadorRoles.PaginaActual = 2;
            Assert.Single(pantalla.PaginadorRoles.Elementos);

            pantalla.CambiarUsuario(Guid.CreateVersion7());
            Assert.Null(pantalla.RolSeleccionado);
            Assert.Empty(pantalla.PaginadorRoles.Elementos);
        });

    private sealed class TransporteRoles : HttpMessageHandler
    {
        public string? Filtro { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/ConsultarRoles", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            Assert.Equal("sesion-de-prueba", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var cuerpo = await request.Content!.ReadAsByteArrayAsync(ct);
            Filtro = ConsultarRolesSolicitud.Parser.ParseFrom(cuerpo[5..]).FiltroTexto;
            var respuesta = new ConsultarRolesRespuesta { Exito = true };
            for (var i = 0; i < 9; i++)
            {
                var rol = new RolResumenContrato { RolId = Guid.CreateVersion7().ToString("D"), Nombre = $"Perfil {i}" };
                rol.Permisos.Add(new PermisoRolContrato
                {
                    Permiso = "d13.consultar",
                    MontoLimite = new() { Centavos = 3500 },
                });
                respuesta.Roles.Add(rol);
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
