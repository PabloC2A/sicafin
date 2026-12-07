using System.Net.Http;
using Google.Protobuf;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.D4;

[Trait("Categoria", "Escritorio")]
public sealed class ConsultarGobiernoEscritorioPruebas
{
    [Fact]
    public Task PantallasGobierno_ConsultanServidorYSincronizanOrganoYSesion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteGobierno();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");

            using var vmOrgano = new PantallaRegistroOrganoViewModel(canal);
            vmOrgano.CambiarUsuario(Guid.CreateVersion7());
            vmOrgano.BusquedaOrganos = "  Directivo ";
            await vmOrgano.BuscarOrganosCommand.ExecuteAsync(null);
            Assert.Equal("Directivo", ContratosGrpcPrueba.Campo<string>(Assert.Single(transporte.ConsultasOrganos), "filtro_texto"));
            Assert.Equal(8, vmOrgano.PaginadorOrganos.Elementos.Count);
            Assert.Equal(2, vmOrgano.PaginadorOrganos.TotalPaginas);

            using var vmSesion = new PantallaRegistroSesionViewModel(canal);
            vmSesion.CambiarUsuario(Guid.CreateVersion7());
            await vmSesion.CargarOrganosCommand.ExecuteAsync(null);
            Assert.Equal(9, vmSesion.OrganosDisponibles.Count);
            vmSesion.OrganoSeleccionado = vmSesion.OrganosDisponibles[0];
            Assert.Equal(vmSesion.OrganosDisponibles[0].OrganoId, vmSesion.OrganoId);

            vmSesion.SoloConQuorum = true;
            await vmSesion.BuscarSesionesCommand.ExecuteAsync(null);
            Assert.True(ContratosGrpcPrueba.Campo<bool>(Assert.Single(transporte.ConsultasSesiones), "solo_con_quorum"));
            Assert.Equal(8, vmSesion.PaginadorSesiones.Elementos.Count);

            using var vmResolucion = new PantallaAdoptarResolucionViewModel(canal);
            vmResolucion.CambiarUsuario(Guid.CreateVersion7());
            vmResolucion.BusquedaResoluciones = "  RES-2026 ";
            await vmResolucion.BuscarResolucionesCommand.ExecuteAsync(null);
            Assert.Equal("RES-2026", ContratosGrpcPrueba.Campo<string>(transporte.ConsultasSesiones[1], "filtro_texto"));
            Assert.Equal(8, vmResolucion.PaginadorResoluciones.Elementos.Count);
            Assert.Equal(9, vmResolucion.SesionesDisponibles.Count);
            vmResolucion.SesionSeleccionada = vmResolucion.SesionesDisponibles[0];
            Assert.Equal(vmResolucion.SesionesDisponibles[0].SesionId, vmResolucion.SesionId);

            vmOrgano.CambiarUsuario(Guid.CreateVersion7());
            vmSesion.CambiarUsuario(Guid.CreateVersion7());
            vmResolucion.CambiarUsuario(Guid.CreateVersion7());
            Assert.Empty(vmOrgano.PaginadorOrganos.Elementos);
            Assert.Empty(vmSesion.PaginadorSesiones.Elementos);
            Assert.Empty(vmSesion.OrganosDisponibles);
            Assert.Empty(vmResolucion.PaginadorResoluciones.Elementos);
            Assert.Empty(vmResolucion.SesionesDisponibles);
        });

    private sealed class TransporteGobierno : HttpMessageHandler
    {
        public List<IMessage> ConsultasOrganos { get; } = [];
        public List<IMessage> ConsultasSesiones { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var payload = await request.Content!.ReadAsByteArrayAsync(ct);
            if (request.RequestUri!.AbsolutePath.EndsWith("/ConsultarOrganos", StringComparison.Ordinal))
            {
                ConsultasOrganos.Add(ContratosGrpcPrueba.LeerSolicitud("D4.ConsultarOrganosSolicitud", payload));
                var resp = ContratosGrpcPrueba.Crear("D4.ConsultarOrganosRespuesta", ("exito", true));
                for (var i = 0; i < 9; i++)
                {
                    ContratosGrpcPrueba.Agregar(
                        resp,
                        "organos",
                        ContratosGrpcPrueba.Crear(
                            "D4.OrganoRegistradoContrato",
                            ("organo_id", Guid.CreateVersion7().ToString("D")),
                            ("tipo", "TipoOrganoDirectivo"),
                            ("modalidad_asamblea", "ModalidadAsambleaSocios")));
                }

                return ContratosGrpcPrueba.Enmarcar(resp);
            }

            Assert.EndsWith("/ConsultarSesionesYResoluciones", request.RequestUri.AbsolutePath, StringComparison.Ordinal);
            ConsultasSesiones.Add(ContratosGrpcPrueba.LeerSolicitud("D4.ConsultarSesionesYResolucionesSolicitud", payload));
            var respSes = ContratosGrpcPrueba.Crear("D4.ConsultarSesionesYResolucionesRespuesta", ("exito", true));
            for (var i = 0; i < 9; i++)
            {
                var sesId = Guid.CreateVersion7().ToString("D");
                ContratosGrpcPrueba.Agregar(
                    respSes,
                    "sesiones",
                    ContratosGrpcPrueba.Crear(
                        "D4.SesionConsultaResumen",
                        ("sesion_id", sesId),
                        ("organo_id", Guid.CreateVersion7().ToString("D")),
                        ("tipo_organo", "TipoOrganoDirectivo"),
                        ("clase", "ClaseSesionOrdinaria"),
                        ("modalidad", "ModalidadSesionPresencial"),
                        ("inicio_utc", $"2026-12-0{Math.Min(i + 1, 9)}T14:00:00Z"),
                        ("socios_habilitados", 5),
                        ("presentes", 4),
                        ("quorum", true),
                        ("convocatoria_numero", 1)));
                ContratosGrpcPrueba.Agregar(
                    respSes,
                    "resoluciones",
                    ContratosGrpcPrueba.Crear(
                        "D4.ResolucionConsultaResumen",
                        ("resolucion_id", Guid.CreateVersion7().ToString("D")),
                        ("sesion_id", sesId),
                        ("tipo_organo", "TipoOrganoDirectivo"),
                        ("numero", $"RES-2026-{i:D2}"),
                        ("materia", "MateriaResolucionReglamento"),
                        ("votos_favor", 4),
                        ("nombre_archivo", $"acta-{i}.pdf")));
            }

            return ContratosGrpcPrueba.Enmarcar(respSes);
        }
    }
}
