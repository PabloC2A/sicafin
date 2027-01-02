using Grpc.Core;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Pruebas.AuditoriaInterna;

[Trait("Categoria", "Escritorio")]
public sealed class ListadoAuditoriaEscritorioPruebas
{
    private static readonly IReadOnlyList<FiltroAuditoriaOpcion> FiltrosPrueba =
        [new(string.Empty, "Todos"), new("INTERNA", "Interna"), new("ARQUEO", "Arqueo")];

    [Fact]
    public async Task Buscar_CargaPrimeraPaginaYActualizaPaginacion()
    {
        var ct = TestContext.Current.CancellationToken;
        var llamadas = new List<(string Busqueda, string Filtro, int Pagina, int Tamano)>();
        var vm = CrearViewModel((busqueda, filtro, pagina, tamano, _) =>
        {
            llamadas.Add((busqueda, filtro, pagina, tamano));
            var respuesta = new ListadoAuditoriaRespuesta
            {
                Exito = true,
                Pagina = pagina,
                TotalRegistros = 9,
            };
            for (var i = 0; i < 8; i++)
            {
                respuesta.Filas.Add(CrearFila($"AUD-{i + 1}"));
            }

            return Llamada(Task.FromResult(respuesta));
        });

        vm.Busqueda = "  arqueo  ";
        vm.Filtro = FiltrosPrueba[1];
        await vm.BuscarCommand.ExecuteAsync(null).WaitAsync(ct);

        Assert.Equal([("arqueo", "INTERNA", 1, 8)], llamadas);
        Assert.Equal(8, vm.Filas.Count);
        Assert.Equal(9, vm.Total);
        Assert.Equal(1, vm.PaginaActual);
        Assert.Equal(2, vm.TotalPaginas);
        Assert.Equal(1, vm.MostrandoDesde);
        Assert.Equal(8, vm.MostrandoHasta);
        Assert.True(vm.HayFilas);
        Assert.True(vm.PuedeSiguiente);
        Assert.False(vm.PuedeAnterior);
        Assert.False(vm.Cargando);
        Assert.Empty(vm.Error);
        Assert.Empty(vm.Mensaje);
    }

    [Fact]
    public async Task Cargar_PaginaFueraDeRangoReintentaUnaVezEnUltimaPagina()
    {
        var ct = TestContext.Current.CancellationToken;
        var paginas = new List<int>();
        var vm = CrearViewModel((_, _, pagina, _, _) =>
        {
            paginas.Add(pagina);
            var respuesta = new ListadoAuditoriaRespuesta
            {
                Exito = true,
                Pagina = pagina,
                TotalRegistros = 9,
            };
            if (pagina == 2)
            {
                respuesta.Filas.Add(CrearFila("AUD-9"));
            }

            return Llamada(Task.FromResult(respuesta));
        });

        await vm.CargarAsync(3, ct);

        Assert.Equal([3, 2], paginas);
        Assert.Equal(2, vm.PaginaActual);
        Assert.Equal(9, vm.TotalRegistros);
        Assert.Equal("AUD-9", Assert.Single(vm.Filas).Referencia);
        Assert.False(vm.Cargando);
    }

    [Fact]
    public async Task Cargar_ReintentoQueSigueVacioNoEntraEnRecursion()
    {
        var ct = TestContext.Current.CancellationToken;
        var paginas = new List<int>();
        var vm = CrearViewModel((_, _, pagina, _, _) =>
        {
            paginas.Add(pagina);
            return Llamada(Task.FromResult(new ListadoAuditoriaRespuesta
            {
                Exito = true,
                Pagina = pagina,
                TotalRegistros = 9,
            }));
        });

        await vm.CargarAsync(4, ct);

        Assert.Equal([4, 2], paginas);
        Assert.Empty(vm.Filas);
        Assert.Equal(2, vm.PaginaActual);
        Assert.Equal("No hay registros que coincidan con la búsqueda.", vm.Mensaje);
    }

    [Fact]
    public async Task Cargar_AcotaPaginaAlMaximoCuandoServidorExcedeTotal()
    {
        var ct = TestContext.Current.CancellationToken;
        var vm = CrearViewModel((_, _, _, _, _) =>
            Llamada(Task.FromResult(new ListadoAuditoriaRespuesta
            {
                Exito = true,
                Pagina = 99,
                TotalRegistros = 9,
                Filas = { CrearFila("AUD-9") },
            })));

        await vm.CargarAsync(1, ct);

        Assert.Equal(2, vm.PaginaActual);
        Assert.Equal(2, vm.TotalPaginas);
    }

    [Fact]
    public async Task CambiarFiltroOCambiarBusqueda_InvalidaYCancelaConsultaAnterior()
    {
        var ct = TestContext.Current.CancellationToken;
        var iniciada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var detallesLimpiados = 0;

        var vm = CrearViewModel(
            (_, _, _, _, token) =>
            {
                iniciada.TrySetResult();
                var tcs = new TaskCompletionSource<ListadoAuditoriaRespuesta>(TaskCreationOptions.RunContinuationsAsynchronously);
                token.Register(() =>
                {
                    cancelada.TrySetResult();
                    tcs.TrySetCanceled(token);
                });
                return Llamada(tcs.Task);
            },
            limpiarDetalle: () => detallesLimpiados++);

        var carga = vm.BuscarCommand.ExecuteAsync(null);
        await iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);

        vm.Filtro = FiltrosPrueba[2];
        await cancelada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        await carga.WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Empty(vm.Filas);
        Assert.Equal(0, vm.Total);
        Assert.Equal(1, vm.Pagina);
        Assert.False(vm.Cargando);
        Assert.True(detallesLimpiados >= 1);

        vm.Limpiar();
        Assert.Empty(vm.Busqueda);
        Assert.Equal(FiltrosPrueba[0], vm.Filtro);
    }

    [Fact]
    public async Task CambioDeUsuario_DescartaRespuestaObsoletaYAbreSoloEnSesionActiva()
    {
        var ct = TestContext.Current.CancellationToken;
        var version = 1;
        var usuarioActivo = true;
        var detallesConsultados = new List<string>();
        var pendiente = new TaskCompletionSource<ListadoAuditoriaRespuesta>(TaskCreationOptions.RunContinuationsAsynchronously);

        var vm = new ListadoAuditoriaViewModel(
            FiltrosPrueba,
            (_, _, _, _, _) => Llamada(pendiente.Task),
            id =>
            {
                detallesConsultados.Add(id);
                return Task.CompletedTask;
            },
            () => { },
            () => version,
            v => v == version,
            () => usuarioActivo,
            () => false,
            _ => { });

        var carga = vm.CargarAsync(1, ct);
        version = 2;
        pendiente.SetResult(new ListadoAuditoriaRespuesta
        {
            Exito = true,
            Pagina = 1,
            TotalRegistros = 1,
            Filas = { CrearFila("AUD-VIEJA") },
        });
        await carga.WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Empty(vm.Filas);
        Assert.Equal(0, vm.Total);

        usuarioActivo = false;
        await vm.AbrirFilaCommand.ExecuteAsync(new RegistroListadoAuditoriaFila(CrearFila("AUD-1"))).WaitAsync(ct);
        Assert.Empty(detallesConsultados);
    }

    [Fact]
    public async Task SesionBloqueada_NoMuestraErrorNiDejaCargando()
    {
        var ct = TestContext.Current.CancellationToken;
        var vm = new ListadoAuditoriaViewModel(
            FiltrosPrueba,
            (_, _, _, _, _) => throw new InvalidOperationException("Sesión bloqueada"),
            _ => Task.CompletedTask,
            () => { },
            () => 1,
            v => v == 1,
            () => true,
            () => true,
            _ => { });

        await vm.CargarAsync(1, ct);

        Assert.Empty(vm.Error);
        Assert.Empty(vm.Mensaje);
        Assert.False(vm.Cargando);
    }

    [Fact]
    public async Task Errores_RespuestaSinExitoRpcYObjectDisposed_SeManejanYNotificanSesion()
    {
        var ct = TestContext.Current.CancellationToken;
        var codigos = new List<string?>();
        var modo = 0;

        var vm = new ListadoAuditoriaViewModel(
            FiltrosPrueba,
            (_, _, _, _, _) => modo switch
            {
                0 => Llamada(Task.FromResult(new ListadoAuditoriaRespuesta
                {
                    Exito = false,
                    Error = new Error { Codigo = "SESION_INVALIDA", Mensaje = "Sesión rechazada." },
                })),
                1 => throw new RpcException(
                    new Status(StatusCode.Unauthenticated, "No autorizado"),
                    new Metadata { { "codigo-error", "NO_AUTENTICADO" } }),
                _ => throw new ObjectDisposedException("Canal"),
            },
            _ => Task.CompletedTask,
            () => { },
            () => 1,
            v => v == 1,
            () => true,
            () => false,
            codigos.Add);

        await vm.CargarAsync(1, ct);
        Assert.Equal("Sesión rechazada.", vm.Error);
        Assert.Equal(vm.Error, vm.Mensaje);

        modo = 1;
        await vm.CargarAsync(1, ct);
        Assert.Equal("No se pudo consultar el listado. Compruebe la conexión e intente nuevamente.", vm.Error);
        Assert.Equal(vm.Error, vm.Mensaje);

        modo = 2;
        await vm.CargarAsync(1, ct);
        Assert.Equal("La conexión ya no está disponible.", vm.Error);
        Assert.Equal(vm.Error, vm.Mensaje);

        Assert.Equal(["SESION_INVALIDA", "NO_AUTENTICADO"], codigos);
        Assert.False(vm.Cargando);
    }

    private static ListadoAuditoriaViewModel CrearViewModel(
        Func<string, string, int, int, CancellationToken, AsyncUnaryCall<ListadoAuditoriaRespuesta>> invocar,
        Action? limpiarDetalle = null) =>
        new(
            FiltrosPrueba,
            invocar,
            _ => Task.CompletedTask,
            limpiarDetalle ?? (() => { }),
            () => 1,
            v => v == 1,
            () => true,
            () => false,
            _ => { });

    private static RegistroAuditoriaResumen CrearFila(string referencia) => new()
    {
        Id = Guid.CreateVersion7().ToString("D"),
        Referencia = referencia,
        Tipo = "INTERNA",
        Fecha = "2026-12-01",
        Estado = "ABIERTA",
        Descripcion = "Revisión de prueba",
    };

    private static AsyncUnaryCall<ListadoAuditoriaRespuesta> Llamada(Task<ListadoAuditoriaRespuesta> tarea) =>
        new(tarea, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => [], () => { });
}
