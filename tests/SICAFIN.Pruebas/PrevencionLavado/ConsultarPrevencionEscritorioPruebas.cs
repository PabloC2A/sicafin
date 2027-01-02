using System.Net.Http;
using Google.Protobuf;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Categoria", "Escritorio")]
public sealed class ConsultarPrevencionEscritorioPruebas
{
    [Fact]
    public Task CatalogosCarganAlAbrirSinConsultarManualmente() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransportePrevencion();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.MantenerListasFactoresYSenalesDeAlerta);
            using var canal = sesion.ConstruirCanal();
            using var listas = sesion.PrepararPantalla(new PantallaListasControlViewModel(canal));
            using var factores = sesion.PrepararPantalla(new PantallaFactoresRiesgoViewModel(canal));
            using var senales = sesion.PrepararPantalla(new PantallaSenalesAlertaViewModel(canal));

            async Task AbrirAsync(PantallaCatalogoPrevencionViewModel modelo, Func<bool> tieneFilas)
            {
                var cargado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                modelo.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(modelo.Ocupado) && !modelo.Ocupado && tieneFilas())
                    {
                        cargado.TrySetResult();
                    }
                };
                modelo.NotificarApertura();
                await cargado.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                modelo.NotificarApertura();
            }

            await AbrirAsync(listas, () => listas.PaginadorListas.Elementos.Count > 0);
            await AbrirAsync(factores, () => factores.PaginadorFactores.Elementos.Count > 0);
            await AbrirAsync(senales, () => senales.PaginadorSenales.Elementos.Count > 0);
            Assert.Equal(3, transporte.Solicitudes.Count);
            Assert.Equal(8, listas.PaginadorListas.Elementos.Count);
            Assert.Equal(8, factores.PaginadorFactores.Elementos.Count);
            Assert.Equal(8, senales.PaginadorSenales.Elementos.Count);
        });

    [Fact]
    public Task PantallasPrevencion_ConsultanServidorYPaginanOchoPorHoja() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransportePrevencion();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");

            using var listas = new PantallaListasControlViewModel(canal);
            listas.CambiarUsuario(Guid.CreateVersion7());
            listas.BusquedaElementos = "  ONU  ";
            await listas.BuscarElementosCommand.ExecuteAsync(null);
            Assert.Equal("ONU", ContratosGrpcPrueba.Campo<string>(transporte.Solicitudes[0], "filtro_texto"));
            Assert.Equal(8, listas.PaginadorListas.Elementos.Count);
            Assert.Equal(2, listas.PaginadorListas.TotalPaginas);

            using var factores = new PantallaFactoresRiesgoViewModel(canal);
            factores.CambiarUsuario(Guid.CreateVersion7());
            factores.Dimension = factores.Dimensiones[0];
            factores.BusquedaElementos = "Contraparte";
            await factores.BuscarElementosCommand.ExecuteAsync(null);
            Assert.Equal("DimensionFactorRiesgoContraparte", ContratosGrpcPrueba.EnumNombre(transporte.Solicitudes[1], "dimension"));
            Assert.Equal(8, factores.PaginadorFactores.Elementos.Count);

            using var senales = new PantallaSenalesAlertaViewModel(canal);
            senales.CambiarUsuario(Guid.CreateVersion7());
            senales.BusquedaElementos = "EFE";
            await senales.BuscarElementosCommand.ExecuteAsync(null);
            Assert.Equal(8, senales.PaginadorSenales.Elementos.Count);

            listas.CambiarUsuario(Guid.CreateVersion7());
            factores.CambiarUsuario(Guid.CreateVersion7());
            senales.CambiarUsuario(Guid.CreateVersion7());
            Assert.Empty(listas.PaginadorListas.Elementos);
            Assert.Empty(factores.PaginadorFactores.Elementos);
            Assert.Empty(senales.PaginadorSenales.Elementos);
        });

    private sealed class TransportePrevencion : HttpMessageHandler
    {
        public List<IMessage> Solicitudes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/ConsultarElementosDeLavado", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var payload = await request.Content!.ReadAsByteArrayAsync(ct);
            Solicitudes.Add(ContratosGrpcPrueba.LeerSolicitud("PrevencionLavado.ConsultarElementosDeLavadoSolicitud", payload));

            var resp = ContratosGrpcPrueba.Crear("PrevencionLavado.ConsultarElementosDeLavadoRespuesta", ("exito", true));
            for (var i = 0; i < 9; i++)
            {
                ContratosGrpcPrueba.Agregar(
                    resp,
                    "listas_control",
                    ContratosGrpcPrueba.Crear(
                        "PrevencionLavado.ListaControlResumen",
                        ("lista_id", Guid.CreateVersion7().ToString("D")),
                        ("fuente", $"ONU-{i}"),
                        ("fecha_version", "2026-12-01")));
                ContratosGrpcPrueba.Agregar(
                    resp,
                    "factores_riesgo",
                    ContratosGrpcPrueba.Crear(
                        "PrevencionLavado.FactorRiesgoResumen",
                        ("factor_id", Guid.CreateVersion7().ToString("D")),
                        ("dimension", "DimensionFactorRiesgoContraparte"),
                        ("descripcion", $"Factor {i}"),
                        ("peso", ContratosGrpcPrueba.Crear("Comun.Tasa", ("millonesimas", 250000L))),
                        ("metodologia_version", 1)));
                ContratosGrpcPrueba.Agregar(
                    resp,
                    "senales_alerta",
                    ContratosGrpcPrueba.Crear(
                        "PrevencionLavado.SenalAlertaResumen",
                        ("senal_id", Guid.CreateVersion7().ToString("D")),
                        ("codigo", $"SEN-{i}"),
                        ("descripcion", $"Descripción {i}"),
                        ("tipologia", $"Tipología {i}")));
            }

            return ContratosGrpcPrueba.Enmarcar(resp);
        }
    }
}
