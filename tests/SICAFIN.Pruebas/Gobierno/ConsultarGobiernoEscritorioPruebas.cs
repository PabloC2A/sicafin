using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using Grpc.Core;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Gobierno;

[Trait("Categoria", "Escritorio")]
public sealed class ConsultarGobiernoEscritorioPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task PantallasGobierno_ConsultanServidorYSincronizanOrganoYSesion(int ancho) =>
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

            VerificarTabla(new PantallaRegistroOrgano { DataContext = vmOrgano }, "TablaOrganos", ancho);
            VerificarTabla(new PantallaRegistroSesion { DataContext = vmSesion }, "TablaSesiones", ancho);
            VerificarTabla(new PantallaAdoptarResolucion { DataContext = vmResolucion }, "TablaResoluciones", ancho);

            vmOrgano.CambiarUsuario(Guid.CreateVersion7());
            vmSesion.CambiarUsuario(Guid.CreateVersion7());
            vmResolucion.CambiarUsuario(Guid.CreateVersion7());
            Assert.Empty(vmOrgano.PaginadorOrganos.Elementos);
            Assert.Empty(vmSesion.PaginadorSesiones.Elementos);
            Assert.Empty(vmSesion.OrganosDisponibles);
            Assert.Empty(vmResolucion.PaginadorResoluciones.Elementos);
            Assert.Empty(vmResolucion.SesionesDisponibles);
        });

    private static void VerificarTabla(UserControl vista, string nombre, int ancho) =>
        AsistentePresentacionAvalonia.EnVentana(vista, () =>
        {
            var tabla = Assert.IsType<TablaEstandar>(vista.FindControl<TablaEstandar>(nombre));
            Assert.True(tabla.IsEffectivelyVisible);
            Assert.InRange(tabla.Bounds.Width, 1, ancho);
            var columnas = Assert.IsType<Grid>(tabla.Encabezado).ColumnDefinitions.Select(c => c.Width).ToArray();
            Assert.Contains(tabla.GetVisualDescendants().OfType<ListBox>().SelectMany(l => l.GetVisualDescendants().OfType<Grid>()),
                grilla => columnas.SequenceEqual(grilla.ColumnDefinitions.Select(c => c.Width)));
        }, ancho);

    [Theory]
    [InlineData("Comité de crédito", "COMITE_CREDITO")]
    [InlineData("De socios", "SOCIOS")]
    [InlineData("De representantes", "REPRESENTANTES")]
    public Task BuscarOrganos_TraduceLaEtiquetaMostrada(string etiqueta, string codigo) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteGobierno();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var vm = new PantallaRegistroOrganoViewModel(canal);
            vm.CambiarUsuario(Guid.CreateVersion7());
            vm.BusquedaOrganos = etiqueta;

            await vm.BuscarOrganosCommand.ExecuteAsync(null);

            Assert.Equal(codigo, ContratosGrpcPrueba.Campo<string>(Assert.Single(transporte.ConsultasOrganos), "filtro_texto"));
        });

    [Fact]
    public Task ConsultarResoluciones_ConservaSesionYActaAlRecargarYDesconectar() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteGobierno();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var vm = new PantallaAdoptarResolucionViewModel(canal);
            vm.CambiarUsuario(Guid.CreateVersion7());
            await vm.BuscarResolucionesCommand.ExecuteAsync(null);
            vm.SesionSeleccionada = vm.SesionesDisponibles[0];
            var sesionId = vm.SesionId;
            using var acta = new MemoryStream([1, 2, 3]);
            await vm.CargarActaAsync("acta.pdf", acta, TestContext.Current.CancellationToken);
            vm.ConfirmaActaFirmada = true;

            await vm.BuscarResolucionesCommand.ExecuteAsync(null);
            transporte.SinCoincidencias = true;
            vm.BusquedaResoluciones = "sin coincidencias";
            await vm.BuscarResolucionesCommand.ExecuteAsync(null);
            Assert.True(vm.PaginadorResoluciones.Vacio);
            vm.DesconectarSelector();

            Assert.Equal(sesionId, vm.SesionId);
            Assert.Equal(sesionId, vm.SesionSeleccionada?.SesionId);
            Assert.Equal("acta.pdf", vm.NombreActa);
            Assert.True(vm.ConfirmaActaFirmada);
        });

    [Fact]
    public Task ConsultarResoluciones_DenegacionEliminaSesionesYSeleccion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteGobierno { DenegarSegundaConsultaSesiones = true };
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var vm = new PantallaAdoptarResolucionViewModel(canal);
            vm.CambiarUsuario(Guid.CreateVersion7());
            await vm.BuscarResolucionesCommand.ExecuteAsync(null);
            vm.SesionSeleccionada = vm.SesionesDisponibles[0];
            Assert.False(string.IsNullOrEmpty(vm.SesionId));
            Assert.True(vm.PuedeMostrarEstadoVacioConsulta);

            await vm.BuscarResolucionesCommand.ExecuteAsync(null);

            Assert.Empty(vm.PaginadorResoluciones.Elementos);
            Assert.Empty(vm.SesionesDisponibles);
            Assert.Null(vm.SesionSeleccionada);
            Assert.True(string.IsNullOrEmpty(vm.SesionId));
            Assert.False(vm.PuedeMostrarEstadoVacioConsulta);
        });

    [Fact]
    public Task SeleccionarRegistro_MuestraReferenciaCortaSinExponerUuid() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteGobierno();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var organos = new PantallaRegistroOrganoViewModel(canal);
            using var sesiones = new PantallaRegistroSesionViewModel(canal);
            organos.CambiarUsuario(Guid.CreateVersion7());
            sesiones.CambiarUsuario(Guid.CreateVersion7());
            await organos.BuscarOrganosCommand.ExecuteAsync(null);
            await sesiones.BuscarSesionesCommand.ExecuteAsync(null);
            organos.OrganoSeleccionado = organos.PaginadorOrganos.Elementos[0];
            sesiones.SesionSeleccionada = sesiones.PaginadorSesiones.Elementos[0];

            var vistaOrgano = new PantallaRegistroOrgano { DataContext = organos };
            var vistaSesion = new PantallaRegistroSesion { DataContext = sesiones };
            var ventana = new Window { Content = vistaOrgano, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var idOrgano = Assert.IsType<SelectableTextBlock>(vistaOrgano.FindControl<SelectableTextBlock>("IdentificadorOrganoSeleccionado"));
                Assert.Equal(organos.OrganoSeleccionado!.Referencia, idOrgano.Text);
                Assert.DoesNotContain(organos.OrganoSeleccionado.OrganoId, idOrgano.Text ?? string.Empty, StringComparison.Ordinal);
                Assert.True(idOrgano.IsEffectivelyVisible);

                ventana.Content = vistaSesion;
                Dispatcher.UIThread.RunJobs();
                var idSesion = Assert.IsType<SelectableTextBlock>(vistaSesion.FindControl<SelectableTextBlock>("IdentificadorSesionSeleccionada"));
                Assert.Equal(sesiones.SesionSeleccionada!.Referencia, idSesion.Text);
                Assert.True(idSesion.IsEffectivelyVisible);
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class TransporteGobierno : HttpMessageHandler
    {
        public List<IMessage> ConsultasOrganos { get; } = [];
        public List<IMessage> ConsultasSesiones { get; } = [];
        public bool DenegarSegundaConsultaSesiones { get; init; }

        public bool SinCoincidencias { get; set; }

        private readonly string _sesionId = Guid.CreateVersion7().ToString("D");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var payload = await request.Content!.ReadAsByteArrayAsync(ct);
            if (request.RequestUri!.AbsolutePath.EndsWith("/ConsultarOrganos", StringComparison.Ordinal))
            {
                ConsultasOrganos.Add(ContratosGrpcPrueba.LeerSolicitud("Gobierno.ConsultarOrganosSolicitud", payload));
                var resp = ContratosGrpcPrueba.Crear("Gobierno.ConsultarOrganosRespuesta", ("exito", true));
                for (var i = 0; i < 9; i++)
                {
                    ContratosGrpcPrueba.Agregar(
                        resp,
                        "organos",
                        ContratosGrpcPrueba.Crear(
                            "Gobierno.OrganoRegistradoContrato",
                            ("organo_id", Guid.CreateVersion7().ToString("D")),
                            ("tipo", "TipoOrganoDirectivo"),
                            ("modalidad_asamblea", "ModalidadAsambleaSocios")));
                }

                return ContratosGrpcPrueba.Enmarcar(resp);
            }

            Assert.EndsWith("/ConsultarSesionesYResoluciones", request.RequestUri.AbsolutePath, StringComparison.Ordinal);
            ConsultasSesiones.Add(ContratosGrpcPrueba.LeerSolicitud("Gobierno.ConsultarSesionesYResolucionesSolicitud", payload));
            if (DenegarSegundaConsultaSesiones && ConsultasSesiones.Count == 2)
            {
                throw new RpcException(new Status(StatusCode.PermissionDenied, "Consulta no autorizada"));
            }

            var respSes = ContratosGrpcPrueba.Crear("Gobierno.ConsultarSesionesYResolucionesRespuesta", ("exito", true));
            if (SinCoincidencias)
            {
                return ContratosGrpcPrueba.Enmarcar(respSes);
            }

            for (var i = 0; i < 9; i++)
            {
                var sesId = _sesionId;
                ContratosGrpcPrueba.Agregar(
                    respSes,
                    "sesiones",
                    ContratosGrpcPrueba.Crear(
                        "Gobierno.SesionConsultaResumen",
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
                        "Gobierno.ResolucionConsultaResumen",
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
