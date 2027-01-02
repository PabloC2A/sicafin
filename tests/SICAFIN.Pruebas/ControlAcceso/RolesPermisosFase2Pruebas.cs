using System.Net.Http;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
public sealed class RolesPermisosFase2Pruebas
{
    [Fact]
    public void SelectorPermisos_MuestraCatalogoAgrupadoYFiltraEnVivo()
    {
        using var transporte = new TransporteNulo();
        using var canal = new CanalServicio(transporte);
        using var pantalla = new PantallaCrearRolViewModel(canal);

        Assert.NotEmpty(pantalla.PermisosCatalogo);
        Assert.Contains(pantalla.PermisosCatalogo, permiso => permiso.Codigo == CatalogoPermisos.DepositarAhorro);
        Assert.Contains(pantalla.GruposPermisos, grupo => grupo.Nombre == "D1");

        var permiso = Assert.Single(pantalla.PermisosCatalogo, p => p.Codigo == CatalogoPermisos.DepositarAhorro);
        permiso.Seleccionado = true;
        Assert.Equal(1, pantalla.CantidadPermisosSeleccionados);

        pantalla.BusquedaPermisos = "depositar";
        Assert.Contains(pantalla.PermisosVisibles, permiso => permiso.Codigo == CatalogoPermisos.DepositarAhorro);
        Assert.DoesNotContain(pantalla.PermisosVisibles, permiso => permiso.Codigo == CatalogoPermisos.RetirarAhorro);

        pantalla.CambiarUsuario(Guid.CreateVersion7());
        Assert.Equal(0, pantalla.CantidadPermisosSeleccionados);
        Assert.False(permiso.Seleccionado);
    }

    [Fact]
    public Task Crear_EnviaCodigosTopesOpcionalesYRolesElegidosPorNombre() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteCreacion();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaCrearRolViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            await pantalla.BuscarRolesCommand.ExecuteAsync(null);
            var incompatible = Assert.Single(pantalla.OpcionesRolesIncompatibles);
            Assert.Equal("Revisor", incompatible.Nombre);
            incompatible.Seleccionado = true;
            pantalla.Nombre = "Perfil operativo";

            var deposito = Assert.Single(pantalla.PermisosCatalogo, p => p.Codigo == CatalogoPermisos.DepositarAhorro);
            deposito.Seleccionado = true;
            deposito.MontoLimiteTexto = "3500";
            Assert.Single(pantalla.PermisosCatalogo, p => p.Codigo == CatalogoPermisos.RetirarAhorro).Seleccionado = true;
            await pantalla.CrearCommand.ExecuteAsync(null);

            CrearRolSolicitud solicitud = Assert.IsType<CrearRolSolicitud>(transporte.Solicitud);
            Assert.Equal("Perfil operativo", solicitud.Nombre);
            Assert.Equal(transporte.IdRevisor, Assert.Single(solicitud.RolesIncompatiblesId));
            Assert.Equal(3500L, Assert.Single(solicitud.Permisos, p => p.Permiso == CatalogoPermisos.DepositarAhorro).MontoLimite.Centavos);
            Assert.Null(Assert.Single(solicitud.Permisos, p => p.Permiso == CatalogoPermisos.RetirarAhorro).MontoLimite);
            Assert.Equal(2, solicitud.Permisos.Count);
        });

    private sealed class TransporteCreacion : HttpMessageHandler
    {
        public string IdRevisor { get; } = Guid.CreateVersion7().ToString("D");
        public CrearRolSolicitud? Solicitud { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var ruta = request.RequestUri!.AbsolutePath;
            if (ruta.EndsWith("/ConsultarRoles", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(new ConsultarRolesRespuesta
                {
                    Exito = true,
                    Roles = { new RolResumenContrato { RolId = IdRevisor, Nombre = "Revisor" } },
                });
            }

            Assert.EndsWith("/CrearRol", ruta, StringComparison.Ordinal);
            byte[] bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            Solicitud = CrearRolSolicitud.Parser.ParseFrom(bytes[5..]);
            return ContratosGrpcPrueba.Enmarcar(new CrearRolRespuesta
            {
                Exito = true,
                RolId = Guid.CreateVersion7().ToString("D"),
                Nombre = Solicitud.Nombre,
            });
        }
    }

    private sealed class TransporteNulo : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("La prueba del catálogo no debe ejecutar una llamada de red.");
    }
}
