using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System;
using NSubstitute;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Navigation.ViewModels;
using SICAFIN.Desktop.Shell;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// P0 riesgo funcional: las tres tablas de ruteo (fábricas, módulos,
/// permisos) deben cubrir cada ruta declarada en <see cref="Rutas"/>.
/// Sin este candado, una pantalla nueva queda visible para todos
/// (PermisosPorRuta permite por defecto lo no listado) o sin módulo
/// en la topbar. Si este test falla al agregar una ruta, hay que
/// registrarla en ShellNavigator.Rutas, asignarle módulo y permiso.
/// </summary>
public sealed class RutasSeguridadFitnessTests
{
    private static List<string> TodasLasRutas() =>
        typeof(Rutas).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .OrderBy(r => r)
            .ToList();

    // Portadas y utilidades: solo exigen sesión, por diseño (ver PermisosPorRuta).
    // Organizacion/Sistema son landings que filtran sus links por permiso interno.
    private static readonly HashSet<string> SoloSesion = new(StringComparer.OrdinalIgnoreCase)
    {
        Rutas.Inicio, Rutas.CambiarClave, Rutas.CentroNotificaciones,
        Rutas.MenuSocios, Rutas.MenuPrestamos, Rutas.MenuAhorros, Rutas.MenuAportes,
        Rutas.MenuDPF, Rutas.MenuVentanilla, Rutas.MenuProductos, Rutas.MenuPuntosCaja,
        Rutas.MenuCatalogos, Rutas.Caja, Rutas.Contabilidad, Rutas.Administracion,
        Rutas.Organizacion, Rutas.Sistema,
    };

    private static readonly HashSet<string> ModulosConocidos = new(StringComparer.Ordinal)
    {
        Modulos.Socios, Modulos.Creditos, Modulos.Captaciones, Modulos.Caja,
        Modulos.Reportes, Modulos.Contabilidad, Modulos.Admin,
    };

    private static ShellNavigator CrearNavegadorDenegado(NavigationStore store) =>
        new(store,
            new SidebarViewModel("test", "Usuario", _ => false),
            Substitute.For<IViewModelFactory>(),
            "test", "Usuario", _ => false);

    [Fact]
    public void TodaRutaDeclarada_EstaRegistradaConFabrica()
    {
        using var store = new NavigationStore();
        var navegador = CrearNavegadorDenegado(store);

        Assert.All(TodasLasRutas(), ruta =>
            Assert.True(navegador.ExisteRuta(ruta), $"Ruta '{ruta}' sin fábrica en ShellNavigator.Rutas."));
    }

    [Fact]
    public void TodaRutaOperativa_ExigePermisoExplicito()
    {
        var operativas = TodasLasRutas().Where(r => !SoloSesion.Contains(r) && !PermisosPorRuta.EsPortada(r)).ToList();

        Assert.NotEmpty(operativas);
        Assert.All(operativas, ruta =>
            Assert.False(string.IsNullOrEmpty(PermisosPorRuta.Requerido(ruta)),
                $"Ruta '{ruta}' sin permiso explícito: quedaría visible para todos."));
    }

    [Fact]
    public void TodaRutaOperativa_ResuelveModuloConocido()
    {
        Assert.Null(ShellNavigator.ModuloDe(Rutas.Inicio));
        Assert.Null(ShellNavigator.ModuloDe(Rutas.CentroNotificaciones));
        var conModulo = TodasLasRutas().Where(r => r is not (Rutas.Inicio or Rutas.CentroNotificaciones)).ToList();

        Assert.All(conModulo, ruta =>
        {
            var modulo = ShellNavigator.ModuloDe(ruta);
            Assert.NotNull(modulo);
            Assert.Contains(modulo, ModulosConocidos);
        });
    }

    [Fact]
    public void RutaProtegida_SinPermiso_BloqueaNavegacionYConservaPantalla()
    {
        using var store = new NavigationStore();
        var navegador = CrearNavegadorDenegado(store);

        var navego = navegador.NavegarA(Rutas.AprobacionCredito, null, out var modulo);

        Assert.False(navego);
        Assert.Null(modulo);
        Assert.Null(store.CurrentViewModel);
        Assert.True(store.HayNotificacionAbierta);
        Assert.Equal("Acceso restringido", store.TituloNotificacion);
    }
    [Theory]
    [InlineData(Rutas.DepositoAhorro, true)]
    [InlineData(Rutas.RetiroAhorro, false)]
    public void OperacionSinParametro_RespetaTipoDeRuta(string ruta, bool deposito)
    {
        using var store = new NavigationStore();
        var factory = Substitute.For<IViewModelFactory>();
        var vm = new SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.AhorroOperacionViewModel(
            Substitute.For<MediatR.IMediator>(), new SICAFIN.Desktop.Services.SesionActual(), store);
        factory.Crear<SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.AhorroOperacionViewModel>().Returns(vm);
        var navigator = new ShellNavigator(store, new SidebarViewModel("test", "Administrador", _ => true),
            factory, "test", "Administrador", _ => true);
        Assert.True(navigator.NavegarA(ruta, null, out _));
        Assert.Same(vm, store.CurrentViewModel);
        Assert.Equal(deposito, vm.EsDeposito);
        Assert.False(vm.TieneCuenta);
    }

    [Fact]
    public void RutaInexistente_ConservaPantallaYExplicaError()
    {
        using var store = new NavigationStore();
        var navigator = CrearNavegadorDenegado(store);
        Assert.False(navigator.NavegarA("QA-ruta-inexistente", null, out var modulo));
        Assert.Null(modulo);
        Assert.Null(store.CurrentViewModel);
        Assert.True(store.HayNotificacionAbierta);
        Assert.Equal("Navegación no disponible", store.TituloNotificacion);
    }

}
