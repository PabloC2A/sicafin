using System.Net;
using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
public sealed class DerechosTitularInteraccionPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task SolicitudesPobladasMuestranResumenYSeleccionSinIdentificadores(int ancho) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaDerechosTitularViewModel(canal));
            await modelo.ListarSolicitudesCommand.ExecuteAsync(null);
            Assert.Equal(1, modelo.TotalSolicitudes);
            Assert.Equal(1, modelo.Pendientes);
            var fila = Assert.Single(modelo.TablaSolicitudes.Paginador.Elementos);
            Assert.DoesNotContain(transporte.SolicitudId, fila.C1);
            Assert.DoesNotContain(transporte.SocioId, fila.C2);
            modelo.TablaSolicitudes.Seleccionada = fila;
            Assert.Equal(transporte.SolicitudId, modelo.RespSolicitudDerechoId);
            var vista = new PantallaDerechosTitular { DataContext = modelo };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(vista.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsEffectivelyVisible && t.Text == "Solicitudes consultadas");
                Assert.Contains(vista.GetVisualDescendants().OfType<GrillaCamposAdaptativa>(),
                    g => g.IsEffectivelyVisible && g.ColumnasMaximas == 3);
            }, ancho);
        });

    [Fact]
    public Task FiltroInvalidoConservaListadoYFechaDeHoyNoEstaVencida() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var reloj = new FakeTimeProvider(new DateTimeOffset(2099, 12, 14, 12, 0, 0, TimeSpan.Zero));
            using var transporte = new Transporte { FechaLimite = reloj.GetUtcNow().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) };
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConReloj(reloj);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaDerechosTitularViewModel(canal));
            await modelo.ListarSolicitudesCommand.ExecuteAsync(null);
            Assert.Equal(0, modelo.Vencidas);
            Assert.Equal(1, modelo.TotalSolicitudes);
            modelo.FiltroSocioId = "identificador-inválido";
            await modelo.ListarSolicitudesCommand.ExecuteAsync(null);
            Assert.Equal(1, transporte.Listados);
            Assert.Equal(1, modelo.TotalSolicitudes);
            Assert.Single(modelo.TablaSolicitudes.Paginador.Elementos);
        });

    [Fact]
    public Task EditarFiltroDuranteBusquedaNoEnviaListadoObsoleto() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte { DemorarBusqueda = true };
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaDerechosTitularViewModel(canal));
            modelo.FiltroIdentificacionSocio = "1234567890";
            var consulta = modelo.ListarSolicitudesCommand.ExecuteAsync(null);
            await transporte.Iniciada.Task;
            modelo.FiltroIdentificacionSocio = "0987654321";
            transporte.Continuar.TrySetResult();
            await consulta;
            Assert.Equal(0, transporte.Listados);
            Assert.Empty(modelo.FiltroSocioId);
            Assert.False(modelo.TieneResumenSolicitudes);
        });

    [Fact]
    public Task RefugiadoConsultaTipoExactoYNoVinculaPersonaNoSocia() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte { NoSocio = true };
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaDerechosTitularViewModel(canal));
            modelo.TipoIdentificacionSocioBusqueda = "Refugiado";
            modelo.IdentificacionSocioBusqueda = "REF-2026-001";
            await modelo.BuscarSocioCommand.ExecuteAsync(null);
            Assert.Equal("F", transporte.TipoBuscado);
            Assert.Empty(modelo.SocioId);
            Assert.Contains("Ana Paz", modelo.ResumenSocio);
        });

    private sealed class Transporte : HttpMessageHandler
    {
        internal string SolicitudId { get; } = Guid.CreateVersion7().ToString("D");
        internal string SocioId { get; } = Guid.CreateVersion7().ToString("D");
        internal string FechaLimite { get; init; } = "2099-01-01";
        internal bool DemorarBusqueda { get; init; }
        internal bool NoSocio { get; init; }
        internal string? TipoBuscado { get; private set; }
        internal int Listados { get; private set; }
        internal TaskCompletionSource Iniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Continuar { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/BuscarPersona", StringComparison.Ordinal))
            {
                var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
                TipoBuscado = BuscarPersonaSolicitud.Parser.ParseFrom(bytes[5..]).TipoIdentificacion;
                Iniciada.TrySetResult();
                if (DemorarBusqueda)
                {
                    await Continuar.Task;
                }

                return ContratosGrpcPrueba.Enmarcar(new BuscarPersonaRespuesta
                {
                    Exito = true,
                    Encontrada = true,
                    Persona = new PersonaResumen
                    {
                        PersonaId = Guid.CreateVersion7().ToString("D"),
                        SocioId = NoSocio ? "" : SocioId,
                        Identificacion = "REF-2026-001",
                        Nombres = "Ana",
                        Apellidos = "Paz"
                    }
                });
            }
            Assert.EndsWith("/ListarSolicitudesDerechos", request.RequestUri.AbsolutePath);
            Listados++;
            return ContratosGrpcPrueba.Enmarcar(new ListarSolicitudesDerechosRespuesta
            {
                Exito = true,
                Solicitudes = { new SolicitudDerechoDatosContrato
                {
                    SolicitudDerechoId = SolicitudId, SocioId = SocioId,
                    Derecho = DerechoTitularContrato.DerechoTitularAcceso,
                    FechaLimite = FechaLimite
                } }
            });
        }
    }
}
