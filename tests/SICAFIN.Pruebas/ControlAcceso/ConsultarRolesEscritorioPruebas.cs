using System.Net.Http;
using Google.Protobuf;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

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
            var solicitud = ContratosGrpcPrueba.LeerSolicitud("ControlAcceso.ConsultarRolesSolicitud", cuerpo);
            Filtro = ContratosGrpcPrueba.Campo<string>(solicitud, "filtro_texto");

            var respuesta = ContratosGrpcPrueba.Crear("ControlAcceso.ConsultarRolesRespuesta", ("exito", true));
            for (var i = 0; i < 9; i++)
            {
                var rol = ContratosGrpcPrueba.Crear(
                    "ControlAcceso.RolResumenContrato",
                    ("rol_id", Guid.CreateVersion7().ToString("D")),
                    ("nombre", $"Perfil {i}"));
                ContratosGrpcPrueba.Agregar(
                    rol,
                    "permisos",
                    ContratosGrpcPrueba.Crear(
                        "ControlAcceso.PermisoRolContrato",
                        ("permiso", "d13.consultar"),
                        ("monto_limite", ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", 3500L)))));
                ContratosGrpcPrueba.Agregar(respuesta, "roles", rol);
            }

            return ContratosGrpcPrueba.Enmarcar(respuesta);
        }
    }
}
