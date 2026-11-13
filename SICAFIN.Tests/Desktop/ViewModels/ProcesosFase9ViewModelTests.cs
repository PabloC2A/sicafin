using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class ProcesosFase9Datos
{
    public static FilaTableroProcesoDto Fila(string nombre = "CIERRE-DIARIO") => new(Guid.NewGuid(), nombre, true, null, "Fallo", "Fallo real del proceso");
    public static void Preparar(IMediator m, params FilaTableroProcesoDto[] filas)
    {
        m.Send(Arg.Any<TableroProcesos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<FilaTableroProcesoDto>>.Exitoso(filas));
        m.Send(Arg.Any<ListarProcesosProgramados>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ProcesoProgramadoDto>>.Exitoso(
            filas.Select(f => new ProcesoProgramadoDto(f.ProcesoId, f.Nombre, "Descripción", "0 22 * * *", true, null, null, [])).ToArray()));
        m.Send(Arg.Any<ListarEjecucionesProceso>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<EjecucionProcesoDto>>.Exitoso([]));
    }
    public static ConfiguracionCatalogosViewModel Crear(IMediator m, NavigationStore nav, SesionActual? sesion = null) =>
        new(m, sesion ?? ContabilidadFase8Datos.Sesion(Permisos.CatalogosGestionar, Permisos.ContabilidadRegistrar), nav, FechaFija.Defecto, Substitute.For<IDialogService>());
    public static Task Confirmar(NavigationStore nav, ConfiguracionCatalogosViewModel vm) =>
        ContabilidadFase8Datos.Confirmar(Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel), () => vm.Ocupado);
}

public sealed class ProcesosFase9ViewModelTests
{
    [Fact]
    public async Task ProgramacionGuardadaNoSeDuplicaYParametroConfirmaProcesoOriginal()
    {
        var m = Substitute.For<IMediator>(); var a = ProcesosFase9Datos.Fila("A"); var b = ProcesosFase9Datos.Fila("B"); ProcesosFase9Datos.Preparar(m, a, b);
        m.Send(Arg.Any<CrearProcesoProgramado>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(a.ProcesoId));
        m.Send(Arg.Any<QuitarParametroProceso>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(a.ProcesoId));
        using var nav = new NavigationStore(); var vm = ProcesosFase9Datos.Crear(m, nav); await vm.CargaActual;
        vm.AbrirProcesoCommand.Execute(null); vm.NombreProceso = "Proceso nuevo"; vm.ExpresionCronProceso = "0 22 * * *";
        await vm.ConfirmarProcesoCommand.ExecuteAsync(null); await vm.ConfirmarProcesoCommand.ExecuteAsync(null);
        await m.Received(1).Send(Arg.Any<CrearProcesoProgramado>(), Arg.Any<CancellationToken>());
        var parametro = new ParametroProcesoDto("PARAMETRO", "valor", null);
        vm.AbrirParametrosProcesoCommand.Execute(new ProcesoProgramadoDto(a.ProcesoId, a.Nombre, null, "0 22 * * *", true, null, null, [parametro]));
        vm.QuitarParametroProcesoCommand.Execute(parametro); var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        vm.AbrirParametrosProcesoCommand.Execute(new ProcesoProgramadoDto(b.ProcesoId, b.Nombre, null, "0 22 * * *", true, null, null, []));
        await ContabilidadFase8Datos.Confirmar(confirmacion, () => vm.Ocupado); confirmacion.ConfirmCommand.Execute(null);
        await m.Received(1).Send(Arg.Is<QuitarParametroProceso>(c => c.ProcesoId == a.ProcesoId && c.Nombre == parametro.Nombre), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProductoCredito_CreacionEnviaOpcionDevengoYEdicionLaConsulta(bool devenga)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var id = Guid.NewGuid();
        m.Send(Arg.Any<SICAFIN.Application.Productos.Comandos.CrearProductoCredito>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(id));
        var editor = new SICAFIN.Desktop.ViewModels.Configuracion.Productos.EditorProductoCreditoViewModel(m, ContabilidadFase8Datos.Sesion(), nav, _ => Task.CompletedTask);
        editor.PrepararNuevo(); Assert.False(editor.NuevoCreditoDevengaInteres);
        editor.NuevoCreditoNombre = "Producto de prueba"; editor.NuevoCreditoDevengaInteres = devenga;
        await editor.GuardarProductoCreditoCommand.ExecuteAsync(null);
        await m.Received(1).Send(Arg.Is<SICAFIN.Application.Productos.Comandos.CrearProductoCredito>(c => c.DevengaInteres == devenga), Arg.Any<CancellationToken>());
        editor.PrepararEdicion(new(id, "Producto", null, 12m, 0m, 100m, 5000m, 24, false, true, 365, DevengaInteres: devenga));
        Assert.Equal(devenga, editor.NuevoCreditoDevengaInteres); editor.PrepararNuevo(); Assert.False(editor.NuevoCreditoDevengaInteres);
    }

    [Fact]
    public async Task TableroConsumeValor_HistorialPorIdPaginadoYErrorNoEsVacioExitoso()
    {
        var m = Substitute.For<IMediator>(); var fila = ProcesosFase9Datos.Fila(); ProcesosFase9Datos.Preparar(m, fila);
        var corridas = Enumerable.Range(1, 10).Select(i => new EjecucionProcesoDto(Guid.NewGuid(), fila.ProcesoId,
            new(2026, 10, i), null, "EnCurso", null, null)).ToArray();
        m.Send(Arg.Any<ListarEjecucionesProceso>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<EjecucionProcesoDto>>.Exitoso(corridas));
        using var nav = new NavigationStore(); var vm = ProcesosFase9Datos.Crear(m, nav); await vm.CargaActual;
        Assert.Same(fila, Assert.Single(vm.Tablero.Elementos));
        vm.SearchText = "sin coincidencia"; Assert.True(vm.Tablero.Vacio); Assert.True(vm.PaginadorProcesos.Vacio);
        vm.SearchText = "cierre"; Assert.Single(vm.Tablero.Elementos); Assert.Single(vm.PaginadorProcesos.Elementos);
        await vm.AbrirHistorialProcesoCommand.ExecuteAsync(fila);
        Assert.Equal(10, vm.Historial.TotalItems); Assert.Equal(8, vm.Historial.Elementos.Count); Assert.Equal(10, vm.Historial.Elementos[0].Inicio.Day);
        vm.Historial.NextPageCommand.Execute(null); await vm.ConsultarHistorialCommand.ExecuteAsync(null); Assert.Equal(2, vm.Historial.CurrentPage);
        await m.Received().Send(Arg.Is<ListarEjecucionesProceso>(q => q.ProcesoId == fila.ProcesoId && q.Tope == 50), Arg.Any<CancellationToken>());
        m.Send(Arg.Any<ListarEjecucionesProceso>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<EjecucionProcesoDto>>.Fallido(DomainError.BusinessRule("Bitácora no disponible")));
        await vm.ConsultarHistorialCommand.ExecuteAsync(null); Assert.Equal("Bitácora no disponible", vm.ErrorHistorial); Assert.True(vm.Historial.Vacio);
    }

    [Fact]
    public async Task SeleccionNuevaIgnoraRespuestaAnteriorYSalidaIgnoraCarga()
    {
        var m = Substitute.For<IMediator>(); var a = ProcesosFase9Datos.Fila("A"); var b = ProcesosFase9Datos.Fila("B"); ProcesosFase9Datos.Preparar(m, a, b);
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<EjecucionProcesoDto>>>();
        m.Send(Arg.Is<ListarEjecucionesProceso>(q => q.ProcesoId == a.ProcesoId), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore(); var vm = ProcesosFase9Datos.Crear(m, nav); await vm.CargaActual;
        var primera = vm.AbrirHistorialProcesoCommand.ExecuteAsync(a);
        var segunda = vm.AbrirHistorialProcesoCommand.ExecuteAsync(b); await segunda;
        pendiente.SetResult(Resultado<IReadOnlyList<EjecucionProcesoDto>>.Exitoso([new(Guid.NewGuid(), a.ProcesoId, DateTime.UtcNow, null, "EnCurso", null, null)]));
        await primera; Assert.Equal(b.ProcesoId, vm.ProcesoHistorial!.ProcesoId); Assert.True(vm.Historial.Vacio);
        var fuera = new TaskCompletionSource<Resultado<IReadOnlyList<EjecucionProcesoDto>>>();
        m.Send(Arg.Any<ListarEjecucionesProceso>(), Arg.Any<CancellationToken>()).Returns(fuera.Task);
        var carga = vm.ConsultarHistorialCommand.ExecuteAsync(null); vm.Desactivar(); fuera.SetResult(Resultado<IReadOnlyList<EjecucionProcesoDto>>.Exitoso([new(Guid.NewGuid(), b.ProcesoId, DateTime.UtcNow, null, "EnCurso", null, null)]));
        await carga; Assert.True(vm.Historial.Vacio);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CierreConservaTodosLosContadoresYNoReenviaTrasRecargaFallida(bool fallaLectura)
    {
        var m = Substitute.For<IMediator>(); ProcesosFase9Datos.Preparar(m);
        m.Send(Arg.Any<ProcesarCierreDiarioSistema>(), Arg.Any<CancellationToken>()).Returns(Resultado<ResumenCierreDiario>.Exitoso(new(new(2026, 10, 3), 11, true, 12, 13, 14, 15, 16, 17, 18)));
        using var nav = new NavigationStore(); var vm = ProcesosFase9Datos.Crear(m, nav); await vm.CargaActual;
        vm.EjecutarCierreCommand.Execute(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        Assert.Contains("parcial", dialogo.Message);
        if (fallaLectura) m.Send(Arg.Any<TableroProcesos>(), Arg.Any<CancellationToken>()).Returns(Task.FromException<Resultado<IReadOnlyList<FilaTableroProcesoDto>>>(new IOException("Sin lectura")));
        await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.Ocupado);
        foreach (var numero in Enumerable.Range(11, 8)) Assert.Contains(numero.ToString(System.Globalization.CultureInfo.InvariantCulture), vm.ResultadoCierre);
        dialogo.ConfirmCommand.Execute(null);
        await m.Received(1).Send(Arg.Any<ProcesarCierreDiarioSistema>(), Arg.Any<CancellationToken>());
        if (fallaLectura) Assert.NotNull(vm.ErrorProcesos);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is GenerarDevengoMensual);
    }

    [Fact]
    public async Task CierreFallidoMuestraErrorParcialYOrientaProductos()
    {
        var m = Substitute.For<IMediator>(); ProcesosFase9Datos.Preparar(m);
        m.Send(Arg.Any<ProcesarCierreDiarioSistema>(), Arg.Any<CancellationToken>()).Returns(Resultado<ResumenCierreDiario>.Fallido(DomainError.BusinessRule("Producto no tiene cuenta contable para el rol intereses")));
        using var nav = new NavigationStore(); var vm = ProcesosFase9Datos.Crear(m, nav); await vm.CargaActual;
        vm.EjecutarCierreCommand.Execute(null); await ProcesosFase9Datos.Confirmar(nav, vm);
        Assert.Contains("rol intereses", vm.ErrorCierre); Assert.Contains("pasos ya guardados", vm.ErrorCierre); Assert.True(vm.OrientarProductos); Assert.Null(vm.ResultadoCierre);
    }

    [Fact]
    public async Task DevengoCapturaPeriodoValidado_NoRepiteConfirmacionYConservaCero()
    {
        var m = Substitute.For<IMediator>(); ProcesosFase9Datos.Preparar(m);
        m.Send(Arg.Any<GenerarDevengoMensual>(), Arg.Any<CancellationToken>()).Returns(Resultado<int>.Exitoso(0));
        using var nav = new NavigationStore(); var vm = ProcesosFase9Datos.Crear(m, nav); await vm.CargaActual;
        vm.AnioDevengo = 1999; vm.GenerarDevengoCommand.Execute(null); Assert.NotNull(vm.ErrorDevengo); Assert.Null(nav.CurrentModalViewModel);
        vm.AnioDevengo = 2026; vm.MesDevengo = 13; vm.GenerarDevengoCommand.Execute(null); Assert.NotNull(vm.ErrorDevengo);
        vm.MesDevengo = 10; vm.GenerarDevengoCommand.Execute(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        Assert.Contains("10/2026", dialogo.Message); vm.AnioDevengo = 2027; vm.MesDevengo = 1;
        await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.Ocupado); dialogo.ConfirmCommand.Execute(null);
        await m.Received(1).Send(Arg.Is<GenerarDevengoMensual>(c => c.Anio == 2026 && c.Mes == 10 && c.UsuarioId == "contador"), Arg.Any<CancellationToken>());
        Assert.Contains("10/2026: 0", vm.ResultadoDevengo);
    }

    [Fact]
    public async Task PermisoEIdentidadSeRevisanTambienAlConfirmar()
    {
        var m = Substitute.For<IMediator>(); ProcesosFase9Datos.Preparar(m); using var nav = new NavigationStore();
        var sesion = ContabilidadFase8Datos.Sesion(Permisos.CatalogosGestionar);
        var vm = ProcesosFase9Datos.Crear(m, nav, sesion); await vm.CargaActual;
        vm.EjecutarCierreCommand.Execute(null); vm.GenerarDevengoCommand.Execute(null); Assert.Null(nav.CurrentModalViewModel);
        sesion.Iniciar(ContabilidadFase8Datos.Sesion().Sesion!); vm.GenerarDevengoCommand.Execute(null);
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel); sesion.Cerrar();
        dialogo.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is GenerarDevengoMensual or ProcesarCierreDiarioSistema);
    }

    [Fact]
    public async Task NoAdmiteOtraEjecucionMientrasHayUnaEnCurso()
    {
        var m = Substitute.For<IMediator>(); ProcesosFase9Datos.Preparar(m);
        var pendiente = new TaskCompletionSource<Resultado<int>>(); m.Send(Arg.Any<GenerarDevengoMensual>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore(); var vm = ProcesosFase9Datos.Crear(m, nav); await vm.CargaActual;
        vm.GenerarDevengoCommand.Execute(null); Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
        Assert.True(vm.Ocupado); vm.GenerarDevengoCommand.Execute(null); vm.EjecutarCierreCommand.Execute(null); Assert.Null(nav.CurrentModalViewModel);
        pendiente.SetResult(Resultado<int>.Exitoso(2)); for (var i = 0; i < 100 && vm.Ocupado; i++) await Task.Delay(10);
        Assert.False(vm.Ocupado); Assert.Contains("2 registros", vm.ResultadoDevengo);
    }
}
