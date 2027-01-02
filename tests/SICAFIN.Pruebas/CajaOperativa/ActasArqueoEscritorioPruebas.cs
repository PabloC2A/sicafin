using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "ActasArqueo")]
[Trait("Criterio", "CajaOperativa/ActasArqueo")]
public sealed class ActasArqueoEscritorioPruebas
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SelectorPendiente_CambioSesionCancelaSinAlterarLaCargaNueva(bool sorpresivo) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var escenario = new Escenario(sorpresivo);
            await using var anterior = new FlujoRetenido();
            await using var actual = new FlujoRetenido();
            escenario.ConectarSelector((cargar, ct) => cargar("anterior.pdf", anterior, ct));
            var cargaAnterior = escenario.Elegir.ExecuteAsync(null);
            await anterior.Iniciada;
            escenario.Modelo.CambiarUsuario(Guid.CreateVersion7());
            var cancelada = anterior.Token.IsCancellationRequested;
            var cargaActual = escenario.Cargar("actual.pdf", actual);
            await actual.Iniciada;
            anterior.Liberar();
            await cargaAnterior;
            var sigueOcupado = escenario.Modelo.Ocupado;
            var nombreAntesDeTerminar = escenario.Nombre;
            actual.Liberar();
            await cargaActual;

            Assert.True(cancelada);
            Assert.True(sigueOcupado);
            Assert.Empty(nombreAntesDeTerminar);
            Assert.Equal("actual.pdf", escenario.Nombre);
            Assert.False(escenario.Modelo.Ocupado);
            Assert.Null(escenario.Modelo.Mensaje);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SelectorPendiente_LiberarCancelaYSilenciaElErrorTardio(bool sorpresivo) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var escenario = new Escenario(sorpresivo);
            await using var flujo = new FlujoRetenido(fallar: true);
            escenario.ConectarSelector((cargar, ct) => cargar("anterior.pdf", flujo, ct));
            var carga = escenario.Elegir.ExecuteAsync(null);
            await flujo.Iniciada;
            escenario.Modelo.Dispose();
            var cancelada = flujo.Token.IsCancellationRequested;
            escenario.Modelo.Mensaje = "Estado conservado";
            flujo.Liberar();
            await carga;

            Assert.True(cancelada);
            Assert.Empty(escenario.Nombre);
            Assert.Equal("Estado conservado", escenario.Modelo.Mensaje);
            Assert.False(escenario.Modelo.Ocupado);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CargaDirectaPendiente_CambioSesionDescartaElActaAnterior(bool sorpresivo) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var escenario = new Escenario(sorpresivo);
            await using var flujo = new FlujoRetenido();
            var carga = escenario.Cargar("anterior.pdf", flujo);
            await flujo.Iniciada;
            escenario.Modelo.CambiarUsuario(Guid.CreateVersion7());
            var cancelada = flujo.Token.IsCancellationRequested;
            escenario.Modelo.Mensaje = "Sesión nueva";
            flujo.Liberar();
            await carga;

            Assert.True(cancelada);
            Assert.Empty(escenario.Nombre);
            Assert.Equal("Sesión nueva", escenario.Modelo.Mensaje);
            Assert.False(escenario.Modelo.Ocupado);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SelectorCancelado_ConservaElActaValidaSinPublicarError(bool sorpresivo) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var escenario = new Escenario(sorpresivo);
            await using var valida = new MemoryStream(Encoding.UTF8.GetBytes("acta válida"));
            await escenario.Cargar("valida.pdf", valida);
            await using var flujo = new FlujoRetenido();
            escenario.ConectarSelector((cargar, ct) => cargar("cancelada.pdf", flujo, ct));
            var carga = escenario.Elegir.ExecuteAsync(null);
            await flujo.Iniciada;
            escenario.Elegir.Cancel();
            var cancelada = flujo.Token.IsCancellationRequested;
            flujo.Liberar();
            await carga;

            Assert.True(cancelada);
            Assert.Equal("valida.pdf", escenario.Nombre);
            Assert.Null(escenario.Modelo.Mensaje);
            Assert.False(escenario.Modelo.Ocupado);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ActaValida_CierreConservaContenidoHuellaYMetadatos(bool sorpresivo) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var escenario = new Escenario(sorpresivo);
            var bytes = Encoding.UTF8.GetBytes("acta firmada de prueba");
            await using var flujo = new MemoryStream(bytes);
            await escenario.Cargar("acta.pdf", flujo);
            await escenario.Cerrar();

            var solicitud = Assert.Single(escenario.Transporte.Solicitudes);
            var acta = ContratosGrpcPrueba.Campo<IMessage>(solicitud, "acta");
            Assert.Equal("acta.pdf", ContratosGrpcPrueba.Campo<string>(acta, "nombre_archivo"));
            Assert.Equal(ByteString.CopyFrom(bytes), ContratosGrpcPrueba.Campo<ByteString>(acta, "contenido"));
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), ContratosGrpcPrueba.Campo<string>(acta, "huella_sha256_esperada"));
            Assert.Equal(bytes.LongLength, ContratosGrpcPrueba.Campo<long>(acta, "tamano_bytes_declarado"));
            Assert.Equal(escenario.PoliticaId, ContratosGrpcPrueba.Campo<string>(acta, "politica_retencion_id"));
            Assert.Equal("CONFIDENCIAL", ContratosGrpcPrueba.Campo<string>(acta, "clasificacion"));
        });

    [Fact]
    public Task BloqueosYSocios_CambioSesionDescartaAdjuntoPendiente() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteCierre();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-adjuntos-prueba");

            using var bloqueos = new PantallaBloqueosCuentaViewModel(canal);
            bloqueos.CambiarUsuario(Guid.CreateVersion7());
            await using var flujoOficio = new FlujoRetenido();
            var cargaOficio = bloqueos.CargarOficioAsync("oficio-anterior.pdf", flujoOficio, TestContext.Current.CancellationToken);
            await flujoOficio.Iniciada;
            bloqueos.CambiarUsuario(Guid.CreateVersion7());
            var oficioCancelado = flujoOficio.Token.IsCancellationRequested;
            flujoOficio.Liberar();
            await cargaOficio;
            Assert.True(oficioCancelado);
            Assert.Empty(bloqueos.NombreOficio);

            using var socios = new PantallaAdmisionSocioViewModel(canal);
            socios.CambiarUsuario(Guid.CreateVersion7());
            await using var flujoSol = new FlujoRetenido();
            var cargaSol = socios.CargarSolicitudAdmisionAsync("solicitud-anterior.pdf", flujoSol, TestContext.Current.CancellationToken);
            await flujoSol.Iniciada;
            socios.CambiarUsuario(Guid.CreateVersion7());
            var solicitudCancelada = flujoSol.Token.IsCancellationRequested;
            flujoSol.Liberar();
            await cargaSol;
            Assert.True(solicitudCancelada);
            Assert.Empty(socios.NombreArchivoSolicitudAdmision);
        });

    private sealed class Escenario : IDisposable
    {
        private readonly CanalServicio _canal;
        private readonly PantallaTurnosCajaViewModel? _turnos;
        private readonly PantallaSupervisionCajaViewModel? _supervision;

        public Escenario(bool sorpresivo)
        {
            Transporte = new TransporteCierre();
            _canal = new CanalServicio(Transporte);
            _canal.EstablecerSesion("sesion-actas-prueba");
            if (sorpresivo)
            {
                _supervision = new PantallaSupervisionCajaViewModel(_canal);
                Modelo = _supervision;
                _supervision.CajaSorpresivoId = Guid.CreateVersion7().ToString("D");
                _supervision.PoliticaRetencionId = PoliticaId;
            }
            else
            {
                _turnos = new PantallaTurnosCajaViewModel(_canal);
                Modelo = _turnos;
                _turnos.PoliticaRetencionId = PoliticaId;
            }

            Modelo.CambiarUsuario(Guid.CreateVersion7());
            if (_supervision is { } supervision)
            {
                supervision.CajaSorpresivoId = Guid.CreateVersion7().ToString("D");
                supervision.TestigoSorpresivoId = Guid.CreateVersion7().ToString("D");
                supervision.PoliticaRetencionId = PoliticaId;
            }
            else
            {
                _turnos!.PoliticaRetencionId = PoliticaId;
            }
        }

        public TransporteCierre Transporte { get; }
        public PantallaEscrituraViewModel Modelo { get; }
        public string PoliticaId { get; } = Guid.CreateVersion7().ToString("D");
        public string Nombre => _turnos?.NombreActa ?? _supervision!.NombreActaSorpresiva;
        public IAsyncRelayCommand Elegir => _turnos?.ElegirActaCommand ?? _supervision!.ElegirActaSorpresivaCommand;
        public Task Cargar(string nombre, Stream flujo) => _turnos is { } turnos
            ? turnos.CargarActaAsync(nombre, flujo, TestContext.Current.CancellationToken)
            : _supervision!.CargarActaSorpresivaAsync(nombre, flujo, TestContext.Current.CancellationToken);
        public Task Cerrar() => _turnos is { } turnos
            ? turnos.CerrarTurnoConArqueoCommand.ExecuteAsync(null)
            : _supervision!.CerrarArqueoSorpresivoCommand.ExecuteAsync(null);
        public void ConectarSelector(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> selector)
        {
            if (_turnos is { } turnos)
            {
                turnos.ConectarSelectorActa(selector);
            }
            else
            {
                _supervision!.ConectarSelectorActa(selector);
            }
        }

        public void Dispose()
        {
            Modelo.Dispose();
            _canal.Dispose();
        }
    }

    private sealed class FlujoRetenido(bool fallar = false) : MemoryStream(Encoding.UTF8.GetBytes("acta anterior"))
    {
        private readonly TaskCompletionSource _iniciada = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _continuar = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Iniciada => _iniciada.Task;
        public CancellationToken Token { get; private set; }
        public void Liberar() => _continuar.TrySetResult();
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Token = cancellationToken;
            _iniciada.TrySetResult();
            await _continuar.Task;
            if (fallar)
            {
                throw new IOException("Fallo tardío del archivo anterior.");
            }

            // Simula un proveedor que termina la lectura aunque ya recibió cancelación.
            return await base.ReadAsync(buffer, TestContext.Current.CancellationToken);
        }
    }

    private sealed class TransporteCierre : HttpMessageHandler
    {
        public List<IMessage> Solicitudes { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var sorpresivo = request.RequestUri!.AbsolutePath.EndsWith("/CerrarArqueoSorpresivo", StringComparison.Ordinal);
            var tipo = sorpresivo ? "Aprobaciones.CerrarArqueoSorpresivo" : "CajaOperativa.CerrarTurnoConArqueo";
            Solicitudes.Add(ContratosGrpcPrueba.LeerSolicitud(tipo + "Solicitud", await request.Content!.ReadAsByteArrayAsync(cancellationToken)));
            return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(tipo + "Respuesta", ("exito", true)));
        }
    }
}
