using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop;

public sealed class SeguridadPermisosConexionTests : E2EJourneyTest
{
    [Fact]
    public async Task AdministradorDeUsuarios_PuedeAsignarRolPeroNoConsultarCatalogoDeRoles()
    {
        var mundo = await MundoLogueadoAsync("permisos-usuarios");
        var admin = mundo.Usuario;
        var rolUsuarios = await Send(mundo, new CrearRol("Gestor de usuarios prueba", "Prueba",
            [Permisos.AdminUsuarios], admin));
        Exitoso(rolUsuarios, "crear rol gestor");
        var rolDestino = await Send(mundo, new CrearRol("Consulta prueba", "Prueba",
            [Permisos.ClientesConsultar], admin));
        Exitoso(rolDestino, "crear rol destino");
        var rolInactivo = await Send(mundo, new CrearRol("Desactivado prueba", "Prueba", [Permisos.ClientesConsultar], admin));
        Exitoso(rolInactivo, "crear rol inactivo");
        Exitoso(await Send(mundo, new DesactivarRol(rolInactivo.Valor, admin)), "desactivar rol");
        var gestor = await Send(mundo, new RegistrarUsuario("gestorprueba", "Gestor Prueba", "Prueba123!", rolUsuarios.Valor, admin));
        Exitoso(gestor, "registrar gestor");
        var destino = await Send(mundo, new RegistrarUsuario("destinoprueba", "Destino Prueba", "Prueba123!", rolDestino.Valor, admin));
        Exitoso(destino, "registrar destinatario");
        var login = await Send(mundo, new AutenticarUsuario("gestorprueba", "Prueba123!"));
        Exitoso(login, "autenticar gestor");

        var catalogo = await Send(mundo, new ListarRoles(), login.Valor);
        Assert.False(catalogo.EsExitoso);
        var asignables = await Send(mundo, new ListarRolesAsignables(), login.Valor);
        Exitoso(asignables, "consultar roles asignables");
        Assert.Contains(asignables.Valor, r => r.Id == rolDestino.Valor);
        Assert.DoesNotContain(asignables.Valor, r => r.Id == rolInactivo.Valor);
        var loginDestino = await Send(mundo, new AutenticarUsuario("destinoprueba", "Prueba123!"));
        Exitoso(loginDestino, "autenticar usuario sin gestión de usuarios");
        var denegado = await Send(mundo, new ListarRolesAsignables(), loginDestino.Valor);
        Assert.False(denegado.EsExitoso);
        var asignacion = await Send(mundo, new AsignarRol(destino.Valor, rolUsuarios.Valor, login.Valor.Codigo), login.Valor);
        Exitoso(asignacion, "asignar rol con permiso de usuarios");
    }
    [Fact]
    public async Task CuentasContables_ConsultaYRegistroExigenSusPermisosPorSeparado()
    {
        var mundo = await MundoLogueadoAsync("permisos-cuentas");
        var producto = await Enviar(mundo, new SICAFIN.Application.Productos.Comandos.CrearProductoAhorro(
            "Ahorro permisos", "Vista", 2m, mundo.Usuario, RetieneImpuesto: false, NombreCorto: "PERM"));
        Exitoso(producto, "crear producto");
        var gestorCatalogos = mundo.Sesion with { Permisos = [Permisos.CatalogosConsultar, Permisos.CatalogosGestionar] };
        var consulta = mundo.Sesion with { Permisos = [Permisos.ContabilidadConsultar] };
        var registro = mundo.Sesion with { Permisos = [Permisos.ContabilidadRegistrar] };
        var listar = new SICAFIN.Application.Contabilidad.Consultas.ListarMapeosRolProducto(producto.Valor);
        var guardar = new SICAFIN.Application.Contabilidad.Comandos.GuardarMapeosContablesProducto(producto.Valor, "Ahorro",
            [new("ReferenciaFondos", "1.1.01.05.05")], mundo.Usuario);
        Assert.False((await Enviar(mundo, listar, gestorCatalogos)).EsExitoso);
        Assert.False((await Enviar(mundo, listar, registro)).EsExitoso);
        Exitoso(await Enviar(mundo, listar, consulta), "consultar cuentas");
        Assert.False((await Enviar(mundo, guardar, consulta)).EsExitoso);
        Exitoso(await Enviar(mundo, guardar, registro), "registrar cuenta");
    }

}
