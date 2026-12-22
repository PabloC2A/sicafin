using System.Net.Http;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Tarjetas;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Escritorio")]
public sealed class RegulacionFase4Pruebas
{
    [Fact]
    public void Navegacion_SeparaParametrosYFeriadosEnCuatroPantallasSinKpisSolitarios()
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var institucionales = new PantallaParametrosInstitucionalesViewModel(canal);
        using var normativos = new PantallaParametrosNormativosViewModel(canal);
        using var tasas = new PantallaTasasAlivioRequisitosViewModel(canal);
        using var calendario = new PantallaCalendarioFeriadosViewModel(canal);
        var tipos = RegistroDescriptoresPantallas.FiltrarPorSeccion(
            [institucionales, normativos, tasas, calendario],
            "Parámetros y feriados");

        Assert.Equal(4, tipos.Count);
        Assert.DoesNotContain(RegistroDescriptoresPantallas.TiposRegistrados, t => t == typeof(PantallaParametrosYFeriadosViewModel));

        var vistas = new[]
        {
            LeerVista("PantallaParametrosInstitucionales.axaml"),
            LeerVista("PantallaParametrosNormativos.axaml"),
            LeerVista("PantallaTasasAlivioRequisitos.axaml"),
            LeerVista("PantallaCalendarioFeriados.axaml"),
        };
        Assert.DoesNotContain("TarjetaKpi", vistas[0], StringComparison.Ordinal);
        Assert.DoesNotContain("TarjetaKpi", vistas[1], StringComparison.Ordinal);
        Assert.DoesNotContain("TarjetaKpi", vistas[3], StringComparison.Ordinal);
        Assert.Equal(3, vistas[2].Split("kpi:TarjetaKpi", StringSplitOptions.None).Length - 1);
        Assert.Contains("Fijar tasa máxima", vistas[2], StringComparison.Ordinal);
        Assert.Contains("Agregar feriado", vistas[3], StringComparison.Ordinal);
        Assert.Contains("ACCIONES", vistas[3], StringComparison.Ordinal);

        var dialogoTasa = LeerVista(Path.Combine("Dialogos", "DialogoFijarTasaMaxima.axaml"));
        Assert.Contains("SelectorBuscable", dialogoTasa, StringComparison.Ordinal);
    }

    [Fact]
    public Task CalendarioFeriados_AgregarYAccionesDeFilaAbrenModalSinComboDeOperacion() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var vm = new PantallaCalendarioFeriadosViewModel(canal);
            vm.CambiarUsuario(Guid.CreateVersion7());
            var id = Guid.CreateVersion7().ToString("D");
            var fila = new FilaTexto("01/01/2027", "Año Nuevo", "Nacional", "01/01/2027", "Sin término", id);
            vm.TablaFeriados.Cargar([fila]);

            vm.AgregarFeriadoCommand.Execute(null);
            Assert.True(vm.MostrarFormularioFlotante);
            Assert.False(vm.MostrarSelectorAccionFeriado);
            Assert.Equal("Registrar", vm.AccionFeriado);
            Assert.Equal("Agregar feriado", vm.TituloModalFeriado);

            vm.EditarFeriadoFilaCommand.Execute(fila);
            Assert.False(vm.MostrarSelectorAccionFeriado);
            Assert.Equal("Corregir", vm.AccionFeriado);
            Assert.Equal("Editar feriado", vm.TituloModalFeriado);
            Assert.Equal("Año Nuevo", vm.FeriadoNombre);

            vm.BajaFeriadoFilaCommand.Execute(fila);
            Assert.False(vm.MostrarSelectorAccionFeriado);
            Assert.Equal("Dar de baja", vm.AccionFeriado);
            Assert.Equal("Dar de baja feriado", vm.TituloModalFeriado);
            Assert.Equal(id, vm.BajaFeriadoId);

            return Task.CompletedTask;
        });

    [Fact]
    public void PoliticasRiesgo_NoMuestraPrecargarDesdeSesionYRecargaSoloAnteAviso()
    {
        var vista = LeerVista("PantallaPoliticasRiesgo.axaml");
        Assert.DoesNotContain("Precargar desde sesión", vista, StringComparison.Ordinal);
        Assert.Contains("Nueva política / regla", vista, StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"{Binding Referencias.Aviso", vista, StringComparison.Ordinal);
    }

    [Fact]
    public Task NormasYAlertas_SeleccionarNormaCargaArticulosSinBorrarNormasYAbreModalDerogacion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            using var transporte = new TransporteNormas();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-normas");
            using var vm = new PantallaNormasYAlertasViewModel(canal);
            vm.CambiarUsuario(Guid.CreateVersion7());

            await vm.ConsultarNormasCommand.ExecuteAsync(null);
            Assert.Equal(2, vm.TablaNormas.Paginador.TotalRegistros);
            var norma2 = vm.TablaNormas.Paginador.Elementos[1];
            vm.TablaNormas.Seleccionada = norma2;
            await transporte.SegundaConsulta.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.Equal(2, transporte.Llamadas);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(2, vm.TablaNormas.Paginador.TotalRegistros);
            Assert.Contains(vm.TablaArticulos.Paginador.Elementos, a => a.C1 == "Art. 9");

            var articulo = vm.TablaArticulos.Paginador.Elementos[0];
            vm.AbrirDerogarArticuloCommand.Execute(articulo);
            Assert.True(vm.MostrarFormularioFlotante);
            Assert.IsType<FormularioDerogarArticulo>(vm.ModeloFormularioFlotante);
            Assert.False(vm.FormularioFlotanteEsLateral);

            var dialogo = new DialogoDerogarArticulo { DataContext = new FormularioDerogarArticulo(vm) };
            AsistentePresentacionAvalonia.EnVentana(dialogo, () =>
            {
                Assert.Contains(dialogo.GetVisualDescendants().OfType<SelectorBuscable>(),
                    s => AutomationProperties.GetName(s) == "Norma derogatoria (opcional)");
            }, 720, 560);

            var vistaNormas = LeerVista("PantallaNormasYAlertas.axaml");
            Assert.DoesNotContain("Precargar desde sesión", vistaNormas, StringComparison.Ordinal);
            Assert.DoesNotContain("Derogar artículo normativo", vistaNormas, StringComparison.Ordinal);
            Assert.Contains("Ver artículos y obligaciones", vistaNormas, StringComparison.Ordinal);

            var panelArticulos = LeerVista(Path.Combine("Dialogos", "PanelArticulosNorma.axaml"));
            Assert.Contains("TablaArticulosNorma", panelArticulos, StringComparison.Ordinal);
        });

    private sealed class TransporteNormas : HttpMessageHandler
    {
        private readonly string _norma1Id = Guid.CreateVersion7().ToString("D");
        private readonly string _norma2Id = Guid.CreateVersion7().ToString("D");
        private int _llamadas;
        public int Llamadas => Volatile.Read(ref _llamadas);
        public TaskCompletionSource SegundaConsulta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/ConsultarNormasYObligaciones", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            var solicitud = ConsultarNormasYObligacionesSolicitud.Parser.ParseFrom(bytes[5..]);
            Interlocked.Increment(ref _llamadas);

            if (solicitud.NormaId == _norma2Id)
            {
                SegundaConsulta.TrySetResult();
                return ContratosGrpcPrueba.Enmarcar(new ConsultarNormasYObligacionesRespuesta
                {
                    Exito = true,
                    Normas = { new NormaDatos { NormaId = _norma2Id, Numero = "RES-02", Titulo = "Norma Dos", TipoNorma = "RESOLUCION", VigenteDesde = "2026-01-01" } },
                    Articulos = { new ArticuloNormaDatos { ArticuloId = Guid.CreateVersion7().ToString("D"), NormaId = _norma2Id, Numero = "Art. 9", TextoResumen = "Detalle norma dos", EstadoVigencia = "VIGENTE", Ambito = "EXPRESO_CAJAS" } },
                });
            }

            return ContratosGrpcPrueba.Enmarcar(new ConsultarNormasYObligacionesRespuesta
            {
                Exito = true,
                Normas =
                {
                    new NormaDatos { NormaId = _norma1Id, Numero = "RES-01", Titulo = "Norma Uno", TipoNorma = "RESOLUCION", VigenteDesde = "2026-01-01" },
                    new NormaDatos { NormaId = _norma2Id, Numero = "RES-02", Titulo = "Norma Dos", TipoNorma = "RESOLUCION", VigenteDesde = "2026-01-01" },
                },
                Articulos = { new ArticuloNormaDatos { ArticuloId = Guid.CreateVersion7().ToString("D"), NormaId = _norma1Id, Numero = "Art. 1", TextoResumen = "Detalle norma uno", EstadoVigencia = "VIGENTE", Ambito = "EXPRESO_CAJAS" } },
            });
        }
    }

    private static string LeerVista(string archivo)
    {
        for (var directorio = new DirectoryInfo(AppContext.BaseDirectory); directorio is not null; directorio = directorio.Parent)
        {
            if (File.Exists(Path.Combine(directorio.FullName, "SICAFIN.slnx")))
            {
                return File.ReadAllText(Path.Combine(directorio.FullName, "src", "SICAFIN.Escritorio", "Pantallas", "Regulacion", archivo));
            }
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio SICAFIN.");
    }
}
