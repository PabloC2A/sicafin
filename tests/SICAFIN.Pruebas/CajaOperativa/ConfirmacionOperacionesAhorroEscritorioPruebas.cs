using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Escritorio")]
public sealed class ConfirmacionOperacionesAhorroEscritorioPruebas
{
    private static readonly string[] NombresBuscadores = ["BusquedaCuentaDeposito", "BusquedaCuentaRetiro", "BusquedaCuentaOrigen", "BusquedaCuentaDestino"];

    [Theory]
    [InlineData(1200, 2)]
    [InlineData(560, 1)]
    public Task Transferencia_AlineaOrigenYDestinoYConservaLosComandos(int ancho, int columnas) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new Transporte();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaOperacionesAhorroViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.IndicePestana = 2;
            var vista = new PantallaOperacionesAhorro { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = ancho, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var cuentas = Assert.IsAssignableFrom<Grid>(vista.FindControl<Grid>("CuentasTransferencia"));
                Assert.True(cuentas.IsEffectivelyVisible);
                Assert.Equal(columnas, cuentas.ColumnDefinitions.Count);
                Assert.Equal(columnas == 2 ? 1 : 0, Grid.GetColumn(cuentas.Children[1]));
                Assert.Equal(columnas == 2 ? 0 : 1, Grid.GetRow(cuentas.Children[1]));
                Assert.Same(modelo.ConsultarOrigenTransferenciaCommand,
                    vista.FindControl<CampoBusqueda>("BusquedaCuentaOrigen")!.ComandoBuscar);
                Assert.Same(modelo.ConsultarDestinoTransferenciaCommand,
                    vista.FindControl<CampoBusqueda>("BusquedaCuentaDestino")!.ComandoBuscar);
                var confirmar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && Equals(boton.Content, "Transferir entre cuentas"));
                Assert.Same(modelo.TransferirCommand, confirmar.Command);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task ConfirmacionInstitucionalBloqueaCarcasaYPresentaLaCapturaRevisada() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-confirmacion");
            using var operaciones = new PantallaOperacionesAhorroViewModel(canal);
            operaciones.CambiarUsuario(Guid.CreateVersion7());
            using var principal = new MainWindowViewModel { PantallaActiva = operaciones };
            var ventana = new MainWindow { DataContext = principal, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var vista = Assert.Single(ventana.GetVisualDescendants().OfType<PantallaOperacionesAhorro>());
                foreach (var nombre in NombresBuscadores)
                {
                    Assert.IsType<CampoBusqueda>(vista.FindControl<CampoBusqueda>(nombre));
                }

                await Preparar(operaciones, "Deposito");
                Dispatcher.UIThread.RunJobs();
                var modal = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("ModalConfirmarOperacionCredito"));
                Assert.True(modal.IsVisible);
                Assert.Equal(ventana.ClientSize, modal.Bounds.Size);
                Assert.False(ventana.FindControl<Control>("BarraLateralPrincipal")!.IsEffectivelyEnabled);
                Assert.False(ventana.FindControl<Control>("BarraSuperiorPrincipal")!.IsEffectivelyEnabled);
                var dialogo = Assert.Single(modal.GetVisualDescendants().OfType<DialogoFormulario>());
                Assert.Same(operaciones.ConfirmarOperacionCommand, dialogo.ComandoAceptar);
                Assert.Same(operaciones.CancelarConfirmacionCommand, dialogo.ComandoCancelar);
                Assert.Contains(modal.GetVisualDescendants().OfType<SelectableTextBlock>(), texto => texto.Text == operaciones.ResumenConfirmacion);
                modal.ComandoCerrar!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modal.IsVisible);
                Assert.Empty(transporte.Escrituras);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Theory]
    [InlineData("Deposito")]
    [InlineData("Retiro")]
    [InlineData("Transferencia")]
    public Task PrepararNoEscribe_ConfirmarEnviaUnaVezLaCapturaRevisada(string operacion) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-confirmacion");
            using var modelo = new PantallaOperacionesAhorroViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            await Preparar(modelo, operacion);
            Assert.Empty(transporte.Escrituras);
            Assert.True(modelo.MostrarConfirmacion);
            var resumen = modelo.ResumenConfirmacion;
            Assert.Contains("Titular origen", resumen);
            Assert.Contains("AHO-1", resumen);
            Assert.Contains("25", resumen);
            if (operacion == "Transferencia")
            {
                Assert.Contains("Titular destino", resumen);
                Assert.Contains("AHO-2", resumen);
            }

            modelo.MontoDepositoTexto = modelo.MontoRetiroTexto = modelo.MontoTransferenciaTexto = "99.00";
            await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
            var enviada = Assert.Single(transporte.Escrituras);
            Assert.Equal(2500L, ContratosGrpcPrueba.Campo<long>(ContratosGrpcPrueba.Campo<IMessage>(enviada, "monto"), "centavos"));
            Assert.Equal(transporte.OrigenId, ContratosGrpcPrueba.Campo<string>(enviada, operacion == "Transferencia" ? "cuenta_origen_id" : "cuenta_ahorro_id"));
            Assert.False(modelo.MostrarConfirmacion);
            await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Single(transporte.Escrituras);
        });

    [Theory]
    [InlineData("Cancelar")]
    [InlineData("Sesion")]
    [InlineData("Navegacion")]
    [InlineData("Liberar")]
    [InlineData("Cuenta")]
    public Task DescartarConfirmacionImpideEnviarLaCapturaAnterior(string motivo) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-confirmacion");
            using var modelo = new PantallaOperacionesAhorroViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            using var carcasa = new MainWindowViewModel { PantallaActiva = modelo };
            await Preparar(modelo, "Deposito");
            Assert.Empty(transporte.Escrituras);
            switch (motivo)
            {
                case "Cancelar": modelo.CancelarConfirmacionCommand.Execute(null); break;
                case "Sesion": modelo.CambiarUsuario(Guid.CreateVersion7()); break;
                case "Navegacion": carcasa.PantallaActiva = null; break;
                case "Liberar": modelo.Dispose(); break;
                case "Cuenta": modelo.CuentaDeposito = "OTRA"; break;
            }

            Assert.False(modelo.MostrarConfirmacion);
            Assert.Empty(modelo.ResumenConfirmacion);
            await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Empty(transporte.Escrituras);
        });

    [Fact]
    public Task RetiroEnviaLicitudRealSinAplicarUmbralesEnCliente() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-confirmacion");
            using var modelo = new PantallaOperacionesAhorroViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.BeneficiarioRetiro = "Persona beneficiaria";
            modelo.OrigenFondosRetiro = "Ahorros";
            modelo.DestinoFondosRetiro = "Gastos";
            modelo.ArchivoLicitudRetiroId = Guid.CreateVersion7().ToString("D");

            await Preparar(modelo, "Retiro");
            Assert.Empty(transporte.Escrituras);
            await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
            var formulario = ContratosGrpcPrueba.Campo<IMessage>(Assert.Single(transporte.Escrituras), "formulario_licitud");
            Assert.Equal("Persona beneficiaria", ContratosGrpcPrueba.Campo<string>(formulario, "beneficiario_final"));
            Assert.Equal("Ahorros", ContratosGrpcPrueba.Campo<string>(formulario, "origen_fondos"));
            Assert.Equal("Gastos", ContratosGrpcPrueba.Campo<string>(formulario, "destino_fondos"));
            Assert.Equal("EFECTIVO", ContratosGrpcPrueba.Campo<string>(formulario, "forma"));
            Assert.NotEmpty(ContratosGrpcPrueba.Campo<string>(formulario, "archivo_id"));
        });

    private static async Task Preparar(PantallaOperacionesAhorroViewModel modelo, string operacion)
    {
        modelo.MontoDepositoTexto = modelo.MontoRetiroTexto = modelo.MontoTransferenciaTexto = "25.00";
        switch (operacion)
        {
            case "Deposito":
                modelo.CuentaDeposito = "AHO-1";
                await modelo.ConsultarCuentaDepositoCommand.ExecuteAsync(null);
                await modelo.DepositarCommand.ExecuteAsync(null);
                break;
            case "Retiro":
                modelo.CuentaRetiro = "AHO-1";
                await modelo.ConsultarCuentaRetiroCommand.ExecuteAsync(null);
                await modelo.RetirarCommand.ExecuteAsync(null);
                break;
            default:
                modelo.CuentaOrigen = "AHO-1";
                modelo.CuentaDestino = "AHO-2";
                await modelo.ConsultarOrigenTransferenciaCommand.ExecuteAsync(null);
                await modelo.ConsultarDestinoTransferenciaCommand.ExecuteAsync(null);
                await modelo.TransferirCommand.ExecuteAsync(null);
                break;
        }
    }

    private sealed class Transporte : HttpMessageHandler
    {
        public string OrigenId { get; } = Guid.CreateVersion7().ToString("D");
        private string DestinoId { get; } = Guid.CreateVersion7().ToString("D");
        public List<IMessage> Escrituras { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.Segments[^1];
            var bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            if (metodo.StartsWith("ConsultarCuenta", StringComparison.Ordinal))
            {
                var consulta = ContratosGrpcPrueba.LeerSolicitud($"CajaOperativa.{metodo}Solicitud", bytes);
                var destino = ContratosGrpcPrueba.Campo<string>(consulta, "numero_cuenta") == "AHO-2";
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    metodo == "ConsultarCuentaDeposito" ? "CajaOperativa.ConsultarCuentaDepositoRespuesta" : "CajaOperativa.ConsultarCuentaRetiroRespuesta",
                    ("exito", true), ("cuenta_ahorro_id", destino ? DestinoId : OrigenId),
                    ("numero_cuenta", destino ? "AHO-2" : "AHO-1"), ("nombre_titular", destino ? "Titular destino" : "Titular origen"), ("estado_cuenta", "ACTIVA")));
            }

            Escrituras.Add(ContratosGrpcPrueba.LeerSolicitud($"CajaOperativa.{metodo}Solicitud", bytes));
            return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear($"CajaOperativa.{metodo}Respuesta", ("exito", true)));
        }
    }
}
