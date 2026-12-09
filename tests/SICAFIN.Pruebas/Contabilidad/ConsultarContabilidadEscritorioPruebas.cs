using System.Net.Http;
using Google.Protobuf;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Categoria", "Escritorio")]
public sealed class ConsultarContabilidadEscritorioPruebas
{
    [Fact]
    public Task BuscarPlanYMatriz_ConsultanServidorPaginanDiezYNoCambianPadreAlSeleccionar() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteContabilidad();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaContabilidadViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.BusquedaPlanCuentas = "  1101  ";
            pantalla.SoloMovimientoPlan = true;

            await pantalla.BuscarPlanCuentasCommand.ExecuteAsync(null);

            var solPlan = Assert.Single(transporte.ConsultasPlan);
            Assert.Equal("1101", ContratosGrpcPrueba.Campo<string>(solPlan, "filtro_texto"));
            Assert.True(ContratosGrpcPrueba.Campo<bool>(solPlan, "solo_vigentes"));
            Assert.True(ContratosGrpcPrueba.Campo<bool>(solPlan, "solo_movimiento"));
            Assert.Equal(10, pantalla.PaginadorPlanCuentas.Elementos.Count);
            Assert.Equal(2, pantalla.PaginadorPlanCuentas.TotalPaginas);

            var primera = pantalla.PaginadorPlanCuentas.Elementos[0];
            pantalla.CuentaSeleccionada = primera;
            Assert.True(string.IsNullOrEmpty(pantalla.Cuenta.CodigoPadre));
            pantalla.UsarCuentaComoPadreCommand.Execute(null);
            Assert.Equal(primera.Codigo, pantalla.Cuenta.CodigoPadre);

            pantalla.BusquedaMatrizContable = "  DEPOSITO  ";
            pantalla.ModuloFiltroMatriz = "AHO";
            await pantalla.BuscarMatrizContableCommand.ExecuteAsync(null);

            var solMatriz = Assert.Single(transporte.ConsultasMatriz);
            Assert.Equal("DEPOSITO", ContratosGrpcPrueba.Campo<string>(solMatriz, "filtro_texto"));
            Assert.Equal("AHO", ContratosGrpcPrueba.Campo<string>(solMatriz, "modulo"));
            Assert.Equal(10, pantalla.PaginadorMatrizContable.Elementos.Count);
            Assert.Equal(2, pantalla.PaginadorMatrizContable.TotalPaginas);

            pantalla.CambiarUsuario(Guid.CreateVersion7());
            Assert.Empty(pantalla.PaginadorPlanCuentas.Elementos);
            Assert.Empty(pantalla.PaginadorMatrizContable.Elementos);
        });

    private sealed class TransporteContabilidad : HttpMessageHandler
    {
        public List<IMessage> ConsultasPlan { get; } = [];
        public List<IMessage> ConsultasMatriz { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var payload = await request.Content!.ReadAsByteArrayAsync(ct);
            if (request.RequestUri!.AbsolutePath.EndsWith("/ConsultarPlanCuentas", StringComparison.Ordinal))
            {
                ConsultasPlan.Add(ContratosGrpcPrueba.LeerSolicitud("Contabilidad.ConsultarPlanCuentasSolicitud", payload));
                var resp = ContratosGrpcPrueba.Crear("Contabilidad.ConsultarPlanCuentasRespuesta", ("exito", true));
                for (var i = 0; i < 11; i++)
                {
                    ContratosGrpcPrueba.Agregar(
                        resp,
                        "cuentas",
                        ContratosGrpcPrueba.Crear(
                            "Contabilidad.PlanCuentaResumen",
                            ("cuenta_contable_id", Guid.CreateVersion7().ToString("D")),
                            ("codigo", $"1101{i:D2}"),
                            ("nombre", $"Cuenta {i}"),
                            ("nivel", 3),
                            ("codigo_padre", "1101"),
                            ("naturaleza", "D"),
                            ("movimiento", true),
                            ("vigente_desde", "2026-01-01")));
                }

                return ContratosGrpcPrueba.Enmarcar(resp);
            }

            Assert.EndsWith("/ConsultarMatrizContable", request.RequestUri.AbsolutePath, StringComparison.Ordinal);
            ConsultasMatriz.Add(ContratosGrpcPrueba.LeerSolicitud("Contabilidad.ConsultarMatrizContableSolicitud", payload));
            var respMatriz = ContratosGrpcPrueba.Crear("Contabilidad.ConsultarMatrizContableRespuesta", ("exito", true));
            for (var i = 0; i < 11; i++)
            {
                ContratosGrpcPrueba.Agregar(
                    respMatriz,
                    "reglas",
                    ContratosGrpcPrueba.Crear(
                        "Contabilidad.MatrizContableResumen",
                        ("matriz_id", Guid.CreateVersion7().ToString("D")),
                        ("tipo_codigo", $"TIPO_{i}"),
                        ("tipo_modulo", "AHO"),
                        ("componente", "CAPITAL"),
                        ("cuenta_debe_codigo", "110105"),
                        ("cuenta_debe_nombre", "Caja"),
                        ("cuenta_haber_codigo", "210105"),
                        ("cuenta_haber_nombre", "Ahorro"),
                        ("vigente_desde", "2026-01-01")));
            }

            return ContratosGrpcPrueba.Enmarcar(respMatriz);
        }
    }
}
