using SICAFIN.Desktop.Shell;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Cara de presentación del RBAC: cada ruta protegida exige un permiso real del catálogo.
/// </summary>
public sealed class PermisosPorRutaTests
{
    [Theory]
    [InlineData("UsuariosSistema", Permisos.AdminUsuarios)]
    [InlineData("RolesPermisos", Permisos.AdminRoles)]
    [InlineData("AsientoManual", Permisos.ContabilidadRegistrar)]
    [InlineData("CierresContables", Permisos.ContabilidadConsultar)]
    [InlineData("PeriodoContable", Permisos.ContabilidadCerrar)]
    [InlineData("AprobacionCredito", Permisos.CreditosAprobar)]
    [InlineData("DesembolsoCredito", Permisos.CreditosDesembolsar)]
    [InlineData("TurnoCaja", Permisos.AhorrosOperar)]
    public void RutasSensibles_ExigenSuPermiso(string ruta, string permiso)
    {
        Assert.Equal(permiso, PermisosPorRuta.Requerido(ruta));
        Assert.False(PermisosPorRuta.PuedeNavegar(ruta, _ => false));
        Assert.True(PermisosPorRuta.PuedeNavegar(ruta, p => p == permiso));
    }

    [Theory]
    [InlineData("Inicio")]
    [InlineData("CambiarClave")]
    public void RutasSinPermiso_SoloExigenSesion(string ruta)
    {
        Assert.Null(PermisosPorRuta.Requerido(ruta));
        Assert.True(PermisosPorRuta.PuedeNavegar(ruta, _ => false));
    }

    [Theory]
    [InlineData("MenuSocios", Permisos.ClientesCrear)]
    [InlineData("Contabilidad", Permisos.ContabilidadRegistrar)]
    [InlineData("Administracion", Permisos.AdminRoles)]
    [InlineData("MenuPrestamos", Permisos.CreditosDesembolsar)]
    public void Portada_SoloSeAbreSiTieneUnDestinoVisible(string ruta, string permiso)
    {
        Assert.False(PermisosPorRuta.PuedeNavegar(ruta, _ => false));
        Assert.True(PermisosPorRuta.PuedeNavegar(ruta, p => p == permiso));
    }

    [Fact]
    public void PermisosRequeridos_ExistenEnElCatalogo()
    {
        string[] rutas =
        [
            "Socios", "RegistrarSocio", "EditarSocio", "Ahorros", "AperturaAhorro", "Aportes",
            "ExcedentesAporte", "Creditos", "SolicitudCredito", "AprobacionCredito", "CobroCredito",
            "TurnoCaja", "LibroDiario", "AsientoManual", "PeriodoContable", "Reportes",
            "UsuariosSistema", "RolesPermisos", "Productos", "Sucursales", "CatalogosProcesos",
        ];
        var catalogo = Permisos.Todos();

        Assert.All(rutas, ruta => Assert.Contains(PermisosPorRuta.Requerido(ruta), catalogo));
    }
}
