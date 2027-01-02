using System.Net.Http;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

public sealed partial class TesoreriaUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task EntidadesYCuentas_ConDatosConservaEtiquetasYTablas(double ancho) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            CancellationToken ct = TestContext.Current.CancellationToken;
            using var transporte = new TransporteListadosEntidades();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-entidades");
            using var modelo = new PantallaEntidadesYCuentasViewModel(canal);
            var usuario = Guid.CreateVersion7();
            modelo.CambiarUsuario(usuario);
            modelo.AplicarSesion(new ContextoSesionCliente(new(Guid.CreateVersion7(), usuario, "operador", "sesion-entidades",
                [], [CatalogoPermisos.ConciliarCuentaBancaria])));
            await modelo.ListadoEntidades.CargarAsync(cancellationToken: ct);
            await modelo.ListadoCuentas.CargarAsync(cancellationToken: ct);
            var vista = new PantallaEntidadesYCuentas { DataContext = modelo };
            var ventana = new Window { Width = ancho, Height = 850, Content = vista };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Cooperativa", Assert.Single(modelo.ListadoEntidades.Filas).TipoVisible);
                Assert.Equal("Ahorros", Assert.Single(modelo.ListadoCuentas.Filas).TipoVisible);
                Assert.Equal(1, modelo.ListadoEntidades.TotalRegistros);
                Assert.Equal(1, modelo.ListadoCuentas.TotalRegistros);
                Assert.Contains(vista.GetVisualDescendants().OfType<TablaEstandar>(), tabla => tabla.IsEffectivelyVisible);

                Button editar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    boton => AutomationProperties.GetName(boton) == "Actualizar entidad");
                Assert.True(editar.IsEnabled);
                editar.Command?.Execute(editar.CommandParameter);
                Assert.True(modelo.MostrarFormularioFlotante);
                Assert.False(modelo.FormularioFlotanteEsLateral);
                Assert.Equal(transporte.Id, modelo.EntidadExistenteId);
                Assert.Equal("Cooperativa de prueba", modelo.NombrePersonaEntidad);
                modelo.CerrarFormularioFlotanteCommand.Execute(null);

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(vista.GetVisualDescendants().OfType<TablaEstandar>(), tabla => tabla.IsEffectivelyVisible);
                modelo.PersonaEntidadId = transporte.Id;
                modelo.IdentificacionPersonaEntidad = "1790000000001";
                Assert.Empty(modelo.PersonaEntidadId);
                modelo.PersonaNuevaEntidadId = transporte.Id;
                modelo.IdentificacionPersonaNuevaEntidad = "1710000000";
                Assert.Empty(modelo.PersonaNuevaEntidadId);
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class TransporteListadosEntidades : HttpMessageHandler
    {
        public string Id { get; } = Guid.CreateVersion7().ToString("D");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var respuesta = new ListadoTesoreriaRespuesta { Exito = true, Pagina = 1, TotalRegistros = 1 };
            var fila = new FilaListadoTesoreriaContrato
            {
                Id = Id,
                EntidadSfnId = Id,
                PersonaId = Id,
                Nombre = "Cooperativa de prueba",
                Estado = "REGISTRADA",
            };
            if (request.RequestUri?.AbsolutePath.EndsWith("/ListarEntidadesSfn", StringComparison.Ordinal) == true)
            {
                fila.Tipo = "COOPERATIVA";
                fila.Referencia = "COOP-001";
            }
            else
            {
                Assert.EndsWith("/ListarCuentasInstitucionales", request.RequestUri?.AbsolutePath, StringComparison.Ordinal);
                fila.Tipo = "AHORROS";
                fila.Referencia = "••••6789";
            }
            respuesta.Filas.Add(fila);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
        }
    }
}
