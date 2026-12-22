using System.Net.Http;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
public sealed class ConsultarSuplenciasEscritorioPruebas
{
    [Fact]
    public Task Buscar_ConsultaServidorPaginaOchoYPermiteSeleccionarParaCerrar() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSuplencias();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaSuplenciaViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.EstablecerAutorizacion(puedeRegistrar: true, puedeCerrar: true);
            pantalla.BusquedaSuplencias = "  vacaciones  ";
            pantalla.SoloVigentes = true;

            await pantalla.BuscarSuplenciasCommand.ExecuteAsync(null);

            var solicitud = Assert.Single(transporte.Consultas);
            Assert.Equal("vacaciones", ContratosGrpcPrueba.Campo<string>(solicitud, "filtro_texto"));
            Assert.True(ContratosGrpcPrueba.Campo<bool>(solicitud, "solo_vigentes"));
            Assert.Equal(8, pantalla.PaginadorSuplencias.Elementos.Count);
            Assert.Equal(2, pantalla.PaginadorSuplencias.TotalPaginas);

            var fila = pantalla.PaginadorSuplencias.Elementos[0];
            pantalla.SuplenciaSeleccionada = fila;
            Assert.Equal(fila.SuplenciaId, pantalla.SuplenciaId);
            Assert.Contains("RES-0", fila.Resolucion);

            pantalla.CambiarUsuario(Guid.CreateVersion7());
            Assert.Empty(pantalla.PaginadorSuplencias.Elementos);
            Assert.Null(pantalla.SuplenciaSeleccionada);
        });

    [Fact]
    public Task Buscar_PermisoDenegadoLimpiaListadoPrevioYRegistrarReconsulta() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSuplencias { AdmiteAlta = true };
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaSuplenciaViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.EstablecerAutorizacion(puedeRegistrar: true, puedeCerrar: true);

            await pantalla.BuscarSuplenciasCommand.ExecuteAsync(null);
            Assert.Equal(8, pantalla.PaginadorSuplencias.Elementos.Count);

            pantalla.Desde = new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);
            pantalla.Hasta = new DateTimeOffset(2026, 12, 12, 0, 0, 0, TimeSpan.Zero);
            pantalla.Motivo = "Licencia médica";
            await pantalla.RegistrarCommand.ExecuteAsync(null);
            Assert.Equal(2, transporte.Consultas.Count);
            Assert.Contains("Suplencia registrada", pantalla.Mensaje);

            transporte.DenegarSiguienteConsulta = true;
            await pantalla.BuscarSuplenciasCommand.ExecuteAsync(null);
            Assert.Empty(pantalla.PaginadorSuplencias.Elementos);
            Assert.Contains("sin autorización", pantalla.Mensaje, StringComparison.OrdinalIgnoreCase);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Registrar_ConservaAltaAnteFalloOAvisaDeLosFiltros(bool fallaReconsulta) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSuplencias { AdmiteAlta = true };
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaSuplenciaViewModel(canal);
            using var carcasa = new MainWindowViewModel(new CatalogoPantallas([pantalla]), canal) { PantallaActiva = pantalla };
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.EstablecerAutorizacion(puedeRegistrar: true, puedeCerrar: true);
            pantalla.BusquedaSuplencias = "vacaciones";
            pantalla.SoloVigentes = true;
            await pantalla.BuscarSuplenciasCommand.ExecuteAsync(null);

            pantalla.Desde = new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);
            pantalla.Hasta = new DateTimeOffset(2026, 12, 12, 0, 0, 0, TimeSpan.Zero);
            pantalla.Motivo = "Licencia médica";
            transporte.DenegarSiguienteConsulta = fallaReconsulta;
            await pantalla.RegistrarCommand.ExecuteAsync(null);

            Assert.Equal(2, transporte.Consultas.Count);
            Assert.Equal("vacaciones", ContratosGrpcPrueba.Campo<string>(transporte.Consultas[1], "filtro_texto"));
            Assert.True(ContratosGrpcPrueba.Campo<bool>(transporte.Consultas[1], "solo_vigentes"));
            Assert.NotEmpty(transporte.AltaId);
            Assert.DoesNotContain(transporte.AltaId, carcasa.MensajeNotificacion, StringComparison.Ordinal);

            if (fallaReconsulta)
            {
                var alta = Assert.Single(pantalla.PaginadorSuplencias.Elementos);
                Assert.Equal(transporte.AltaId, alta.SuplenciaId);
                Assert.Contains("Usuario sin autorización", carcasa.MensajeNotificacion, StringComparison.Ordinal);
            }
            else
            {
                Assert.DoesNotContain(pantalla.PaginadorSuplencias.Elementos, fila => fila.SuplenciaId == transporte.AltaId);
                Assert.Contains("filtros", carcasa.MensajeNotificacion, StringComparison.OrdinalIgnoreCase);
            }
        });

    private sealed class TransporteSuplencias : HttpMessageHandler
    {
        public List<IMessage> Consultas { get; } = [];
        public bool AdmiteAlta { get; init; }
        public string AltaId { get; private set; } = string.Empty;
        public bool DenegarSiguienteConsulta { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);

            if (request.RequestUri!.AbsolutePath.EndsWith("/RegistrarSuplencia", StringComparison.Ordinal) && AdmiteAlta)
            {
                var sol = ContratosGrpcPrueba.LeerSolicitud("ControlAcceso.RegistrarSuplenciaSolicitud", bytes);
                AltaId = Guid.CreateVersion7().ToString("D");
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "ControlAcceso.RegistrarSuplenciaRespuesta",
                    ("exito", true),
                    ("suplencia_rol_id", AltaId),
                    ("desde", ContratosGrpcPrueba.Campo<string>(sol, "desde")),
                    ("hasta", ContratosGrpcPrueba.Campo<string>(sol, "hasta")),
                    ("estado", "Vigente"),
                    ("dias_habiles", 3)));
            }

            Assert.EndsWith("/ConsultarSuplencias", request.RequestUri.AbsolutePath, StringComparison.Ordinal);
            Consultas.Add(ContratosGrpcPrueba.LeerSolicitud("ControlAcceso.ConsultarSuplenciasSolicitud", bytes));

            if (DenegarSiguienteConsulta)
            {
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "ControlAcceso.ConsultarSuplenciasRespuesta",
                    ("exito", false),
                    ("error", ContratosGrpcPrueba.Crear(
                        "Comun.Error",
                        ("codigo", "E-SEG-PERMISO-DENEGADO"),
                        ("mensaje", "Usuario sin autorización.")))));
            }

            var respuesta = ContratosGrpcPrueba.Crear("ControlAcceso.ConsultarSuplenciasRespuesta", ("exito", true));
            for (var i = 0; i < 9; i++)
            {
                ContratosGrpcPrueba.Agregar(
                    respuesta,
                    "suplencias",
                    ContratosGrpcPrueba.Crear(
                        "ControlAcceso.SuplenciaResumenContrato",
                        ("suplencia_rol_id", Guid.CreateVersion7().ToString("D")),
                        ("nombre_usuario_suplente", $"rep.legal.{i}"),
                        ("desde", "2026-12-01"),
                        ("hasta", "2026-12-05"),
                        ("motivo", $"Vacaciones {i}"),
                        ("numero_resolucion", $"RES-{i}"),
                        ("estado", "Vigente")));
            }

            return ContratosGrpcPrueba.Enmarcar(respuesta);
        }
    }
}
