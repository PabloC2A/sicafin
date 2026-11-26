using System.Net.Http;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Grpc.Core;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed class ComposicionPruebas
{
    public sealed class ClientePruebaCanal : ClientBase<ClientePruebaCanal>
    {
        public ClientePruebaCanal(CallInvoker invocador) : base(invocador)
        {
        }

        private ClientePruebaCanal(ClientBaseConfiguration configuration) : base(configuration)
        {
        }

        protected override ClientePruebaCanal NewInstance(ClientBaseConfiguration configuration) => new(configuration);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-9")]
    public void CanalServicio_RechazaLimitesMenoresA32MbYEntregaClientesTipados()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CanalServicio(new OpcionesCanalServicio { LimiteMensajeBytes = 4 * 1024 * 1024 }, manejadorHttp: new SocketsHttpHandler()));

        using var canal = new CanalServicio(manejadorHttp: new SocketsHttpHandler());
        canal.EstablecerSesion("token-de-prueba");
        var cliente = canal.Cliente<ClientePruebaCanal>();

        Assert.NotNull(cliente);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-12")]
    public async Task Composicion_ArmaManualmenteCanalCatalogoYVentanaPrincipal()
    {
        using var composicion = new Composicion(
            manejadorHttp: new SocketsHttpHandler(),
            ensambladosAdicionales: typeof(ComposicionPruebas).Assembly);

        Assert.NotNull(composicion.Canal);
        Assert.NotNull(composicion.Catalogo);
        Assert.NotNull(composicion.ModeloPrincipal);
        Assert.Contains(composicion.Catalogo.Pantallas, p => p.Titulo == "Pantalla de prueba");

        var (titulo, cantidadMenu) = await SesionAvalonia.Ejecutar(() =>
        {
            var ventana = composicion.CrearVentanaPrincipal();
            ventana.Show();
            var lista = ventana.GetLogicalDescendants().OfType<ListBox>().Single();
            var resultado = (ventana.Title, lista.ItemCount);
            ventana.Close();
            return resultado;
        });

        Assert.Equal("SICAFIN", titulo);
        Assert.True(cantidadMenu >= 1);
    }

    public sealed class PantallaPruebaComposicion(CanalServicio canal) : IPantalla
    {
        public CanalServicio Canal { get; } = canal;

        public string Titulo => "Pantalla de prueba";

        public string Modulo => "Nucleo";

        public IReadOnlyList<string> Permisos => ["PRUEBA"];
    }
}
