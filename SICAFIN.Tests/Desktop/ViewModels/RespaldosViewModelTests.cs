using Microsoft.Data.Sqlite;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Configuracion;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Respaldo;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class RespaldosViewModelTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task SelectorTardio_NoCambiaArchivoTrasSalirReingresarOPerderPermiso(int cambio)
    {
        var sesion = AhorroFase5Datos.Sesion(Permisos.AdminUsuarios);
        using var nav = new NavigationStore();
        var vm = Crear(sesion, nav);
        vm.ArchivoRecuperar = "seleccion-original.db";
        var resultado = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var seleccion = vm.SeleccionarArchivoAsync(() => resultado.Task);
        Assert.True(vm.Ocupado);
        if (cambio == 0) { vm.Desactivar(); vm.Activar(); }
        else if (cambio == 1) sesion.Iniciar(sesion.Sesion! with { });
        else sesion.Iniciar(sesion.Sesion! with { Permisos = [] });
        resultado.SetResult("seleccion-tardia.db");
        await seleccion;

        Assert.Equal("seleccion-original.db", vm.ArchivoRecuperar);
        Assert.Null(vm.Error);
        Assert.False(vm.Ocupado);
    }

    [Fact]
    public async Task SelectorCancelado_ConservaArchivoYNoSePresentaComoError()
    {
        using var nav = new NavigationStore();
        var vm = Crear(AhorroFase5Datos.Sesion(Permisos.AdminUsuarios), nav);
        vm.ArchivoRecuperar = "seleccion-original.db";
        await vm.SeleccionarArchivoAsync(() => Task.FromResult<string?>(null));
        Assert.Equal("seleccion-original.db", vm.ArchivoRecuperar);
        Assert.Null(vm.Error);
        Assert.True(vm.MostrarVacio);
    }

    [Fact]
    public async Task SelectorFallido_NoExponeDetalleYElEstadoVacioNoOcultaElError()
    {
        using var nav = new NavigationStore();
        var vm = Crear(AhorroFase5Datos.Sesion(Permisos.AdminUsuarios), nav);
        await vm.SeleccionarArchivoAsync(() => Task.FromException<string?>(new IOException("Detalle técnico del selector")));
        Assert.Contains("referencia", vm.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Detalle técnico", vm.Error, StringComparison.Ordinal);
        Assert.False(vm.MostrarVacio);
        vm.ActualizarCommand.Execute(null);
        Assert.Null(vm.Error);
        Assert.True(vm.MostrarVacio);
    }

    [Fact]
    public void Recuperacion_SiCambiaLaSeleccion_NoAplicaOtroArchivo()
    {
        using var nav = new NavigationStore();
        var vm = Crear(AhorroFase5Datos.Sesion(Permisos.AdminUsuarios), nav);
        vm.ArchivoRecuperar = "seleccion-original.db";
        vm.RecuperarCommand.Execute(null);
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        Assert.Contains(dialogo.Details, detail => detail.Value == vm.ArchivoRecuperar);
        vm.ArchivoRecuperar = "otro-archivo.db";
        dialogo.ConfirmCommand.Execute(null);
        Assert.Contains("cambió", vm.Error, StringComparison.Ordinal);
        Assert.False(vm.Ocupado);
        Assert.False(vm.RecuperacionPendiente);
    }

    private static RespaldosViewModel Crear(SICAFIN.Desktop.Services.SesionActual sesion, NavigationStore nav)
    {
        var ruta = Path.Combine(Path.GetTempPath(), "sicafin-selector-" + Guid.NewGuid().ToString("N"), "copia.db");
        return new RespaldosViewModel(new GestorRespaldosLocales(new SqliteConnectionStringBuilder { DataSource = ruta }.ToString(), sesion), sesion, nav);
    }

    [Fact]
    public async Task CrearRespaldo_ErrorTecnico_SeNotificaSinExponerRutaNiDetalle()
    {
        SQLitePCL.Batteries_V2.Init();
        var carpeta = Path.Combine(Path.GetTempPath(), "sicafin-respaldos-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(carpeta);
        try
        {
            var ruta = Path.Combine(carpeta, "copia.db");
            await File.WriteAllTextAsync(ruta, "Contenido inválido para SQLite");
            var sesion = AhorroFase5Datos.Sesion(Permisos.AdminUsuarios);
            var gestor = new GestorRespaldosLocales(new SqliteConnectionStringBuilder { DataSource = ruta, Pooling = false }.ToString(), sesion);
            using var navegacion = new NavigationStore();
            var pantalla = new RespaldosViewModel(gestor, sesion, navegacion);

            await pantalla.CrearCommand.ExecuteAsync(null);

            Assert.Contains("referencia", pantalla.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("SQLite", pantalla.Error, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(carpeta, pantalla.Error, StringComparison.Ordinal);
            Assert.Null(pantalla.Mensaje);
            Assert.False(pantalla.Ocupado);
        }
        finally
        {
            Directory.Delete(carpeta, recursive: true);
        }
    }

    [Fact]
    public void RecuperacionConfirmada_TrasSalirYReactivar_NoEjecutaLaConfirmacionAnterior()
    {
        var ruta = Path.Combine(Path.GetTempPath(), "sicafin-recuperacion-ui-" + Guid.NewGuid().ToString("N"), "copia.db");
        var sesion = AhorroFase5Datos.Sesion(Permisos.AdminUsuarios);
        var gestor = new GestorRespaldosLocales(new SqliteConnectionStringBuilder { DataSource = ruta }.ToString(), sesion);
        using var navegacion = new NavigationStore();
        var pantalla = new RespaldosViewModel(gestor, sesion, navegacion) { ArchivoRecuperar = "archivo-anterior.db" };
        pantalla.RecuperarCommand.Execute(null);
        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(navegacion.CurrentModalViewModel);
        pantalla.Desactivar();
        pantalla.Activar();

        confirmacion.ConfirmCommand.Execute(null);

        Assert.False(pantalla.Ocupado);
        Assert.Null(pantalla.Error);
        Assert.Null(pantalla.Mensaje);
        Assert.False(gestor.HayRecuperacionPendiente);
    }
}
