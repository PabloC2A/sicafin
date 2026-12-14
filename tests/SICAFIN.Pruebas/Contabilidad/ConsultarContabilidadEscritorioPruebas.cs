using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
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

    [Fact]
    public Task Matriz_EquilibraLasContrapartidasYEtiquetaLosCamposSinCambiarElComando() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaContabilidadViewModel(canal);
                return (modelo, new PantallaContabilidad { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaContabilidadViewModel>(vista.DataContext);
                Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                var formulario = Assert.IsType<Border>(vista.FindControl<Border>("FormularioMatriz"));
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(formulario,
                    "Identificador del tipo de transacción", "Identificador de la cuenta del debe", "Identificador de la cuenta del haber");
                var tabla = Assert.IsType<TablaEstandar>(vista.FindControl<TablaEstandar>("TablaMatrizContable"));
                Assert.Equal(860, tabla.AnchoMinimoContenido);
                var grilla = Assert.IsType<Grid>(tabla.Encabezado);
                Assert.Equal(grilla.ColumnDefinitions[3].Width, grilla.ColumnDefinitions[4].Width);
                var guardar = Assert.Single(formulario.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.GuardarMatrizCommand));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, guardar.HorizontalAlignment);
            });

    [Fact]
    public Task Nomina_AgrupaSusCamposYConservaElGuardado() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaContabilidadViewModel(canal);
                return (modelo, new PantallaContabilidad { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaContabilidadViewModel>(vista.DataContext);
                Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 2;
                Dispatcher.UIThread.RunJobs();
                var formulario = Assert.IsType<Border>(vista.FindControl<Border>("FormularioNomina"));
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(formulario,
                    "Código del concepto", "Nombre del concepto", "Tipo", "Forma de cálculo",
                    "Porcentaje en millonésimas (solo cálculo porcentual)", "Identificador del artículo (opcional)",
                    "Identificador de la cuenta del debe", "Identificador de la cuenta del haber");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<SICAFIN.Escritorio.Controles.Formularios.CampoFecha>(
                    formulario, "Vigente desde");
                var guardar = Assert.Single(formulario.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.GuardarConceptoCommand));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, guardar.HorizontalAlignment);
            });

    [Fact]
    public Task Importacion_DistingueArchivoYRespaldoSinCambiarLosComandos() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaContabilidadViewModel(canal);
                return (modelo, new PantallaContabilidad { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaContabilidadViewModel>(vista.DataContext);
                Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 3;
                Dispatcher.UIThread.RunJobs();
                var formulario = Assert.IsType<Border>(vista.FindControl<Border>("FormularioImportacion"));
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<TextBox>(formulario,
                    "Identificador de la resolución de aprobación");
                var archivos = Assert.IsType<WrapPanel>(vista.FindControl<WrapPanel>("AccionesArchivoPlan"));
                Assert.Collection(archivos.Children.OfType<Button>(),
                    plantilla => Assert.Same(modelo.GuardarPlantillaCommand, plantilla.Command),
                    elegir => Assert.Same(modelo.ElegirCsvCommand, elegir.Command));
                var importar = Assert.Single(formulario.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.ImportarCommand));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, importar.HorizontalAlignment);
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
