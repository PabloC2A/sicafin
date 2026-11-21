using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Navigation;
using SICAFIN.Desktop.Services;
using SICAFIN.Application.Seguridad.Dtos;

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

    [Fact]
    public void AjustesDeCobranza_ExigenConsultaYAprobacion_SinExtenderPermisoDeCobro()
    {
        Assert.False(PermisosPorRuta.PuedeNavegar(Rutas.AjustesCobranzaCredito, p => p == Permisos.CreditosAprobar));
        Assert.False(PermisosPorRuta.PuedeNavegar(Rutas.AjustesCobranzaCredito, p => p == Permisos.CreditosConsultar));
        Assert.True(PermisosPorRuta.PuedeNavegar(Rutas.AjustesCobranzaCredito, p => p is Permisos.CreditosConsultar or Permisos.CreditosAprobar));
        Assert.False(PermisosPorRuta.PuedeNavegar(Rutas.CobroCredito, p => p is Permisos.CreditosConsultar or Permisos.CreditosAprobar));
    }

    [Theory]
    [InlineData(Rutas.DepositoAhorro)]
    [InlineData(Rutas.RetiroAhorro)]
    [InlineData(Rutas.TransferenciaAhorro)]
    [InlineData(Rutas.CompraCertificados)]
    public void OperacionesDeCaptaciones_ExigenOperacionYConsulta(string ruta)
    {
        Assert.False(PermisosPorRuta.PuedeNavegar(ruta, p => p == Permisos.AhorrosOperar));
        Assert.False(PermisosPorRuta.PuedeNavegar(ruta, p => p == Permisos.AhorrosConsultar));
        Assert.True(PermisosPorRuta.PuedeNavegar(ruta, p => p is Permisos.AhorrosOperar or Permisos.AhorrosConsultar));
    }

    [Fact]
    public void CobroCredito_ExigeOperacionYConsultaDeCreditos()
    {
        Assert.False(PermisosPorRuta.PuedeNavegar(Rutas.CobroCredito, p => p == Permisos.AhorrosOperar));
        Assert.False(PermisosPorRuta.PuedeNavegar(Rutas.CobroCredito, p => p == Permisos.CreditosConsultar));
        Assert.True(PermisosPorRuta.PuedeNavegar(Rutas.CobroCredito, p => p is Permisos.AhorrosOperar or Permisos.CreditosConsultar));
    }

    [Fact]
    public void CompraDesdePortada_AbreFichaParaSeleccionarCuenta()
    {
        var portada = new CaptacionesLandingViewModel(new NavigationStore());
        var enlace = Assert.Single(portada.Enlaces, link => link.Titulo == "Compra de certificados");
        Assert.Equal(Rutas.Aportes, enlace.RouteKey);
        Assert.Contains("revise la cuenta", enlace.Descripcion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompraDesdePortada_ExigePermisoParaOperarYConsultar(bool puedeOperar)
    {
        var sesion = new SesionActual();
        string[] permisos = puedeOperar
            ? [Permisos.AhorrosConsultar, Permisos.AhorrosOperar]
            : [Permisos.AhorrosConsultar];
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "usuario", "Usuario", Guid.NewGuid(), "Rol", permisos, DateTime.UtcNow));
        using var store = new NavigationStore();
        var portada = new CaptacionesLandingViewModel(store, sesion);
        Assert.Equal(puedeOperar, portada.Enlaces.Any(link => link.Titulo == "Compra de certificados"));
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
