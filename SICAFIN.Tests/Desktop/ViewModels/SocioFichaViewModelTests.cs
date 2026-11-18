using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class SocioFichaViewModelTests
{
    [Fact]
    public async Task ConsultarFicha_CargaNombreDelOficial_YReintentaSiFallaLaConsulta()
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = CrearViewModel(mediator, nav);
        var oficialId = Guid.NewGuid();
        var socio = Cliente(estado: "Activo") with { OficialId = oficialId };
        ConfigurarCargaExitosa(mediator, socio);
        var oficial = new SICAFIN.Application.Personal.Dtos.PersonalDto(
            oficialId, "Lucía", "Santillán", "Lucía Santillán", "", "", null,
            socio.SucursalId, true, null, null, null, true);
        mediator.Send(Arg.Any<SICAFIN.Application.Personal.Consultas.ListarPersonal>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<SICAFIN.Application.Personal.Dtos.PersonalDto>>.Fallido(
                    DomainError.BusinessRule("Consulta temporalmente no disponible.")),
                Resultado<IReadOnlyList<SICAFIN.Application.Personal.Dtos.PersonalDto>>.Exitoso([oficial]));

        vm.Cargar(socio.Id);
        await vm.CargaActual;
        Assert.Equal(socio.Id, vm.Detalle?.Id);
        vm.Cargar(socio.Id);
        await vm.CargaActual;

        Assert.Equal("Lucía Santillán", vm.NombreOficial);
        await mediator.Received(2).Send(Arg.Any<SICAFIN.Application.Personal.Consultas.ListarPersonal>(), Arg.Any<CancellationToken>());
        Assert.False(nav.IsModalOpen);
    }

    [Theory]
    [InlineData("Activo")]
    [InlineData("Pendiente")]
    [InlineData("Suspendido")]
    public void SoloConsulta_NoOfreceCambiosDeEstado(string estado)
    {
        using var nav = new NavigationStore();
        var vm = new SocioFichaViewModel(Substitute.For<IMediator>(), new SesionActual(), nav, Substitute.For<IDialogService>())
            { Detalle = Cliente(estado: estado) };
        Assert.False(vm.PuedeAprobar);
        Assert.False(vm.PuedeSuspender);
        Assert.False(vm.PuedeReactivar);
        Assert.False(vm.PuedeCerrar);
        Assert.False(vm.PuedeRetirar);
        Assert.False(vm.PuedeEditarDatos);
        Assert.False(vm.PuedeCobrarCargo);
        Assert.False(vm.PuedeGestionarEstadoCargo);
        vm.CerrarCommand.Execute(null);
        vm.RetirarCommand.Execute(null);
        vm.SuspenderCommand.Execute(null);
        vm.ReactivarCommand.Execute(null);
        vm.AbrirDireccionCommand.Execute(null);
        vm.AbrirFamiliarCommand.Execute(null);
        vm.AbrirIdentificadorCommand.Execute(null);
        vm.DesactivarDireccionCommand.Execute(Guid.NewGuid());
        vm.EliminarFamiliarCommand.Execute(Guid.NewGuid());
        vm.DesactivarIdentificadorCommand.Execute(Guid.NewGuid());
        vm.AbrirAnularCargoCommand.Execute(Guid.NewGuid());
        Assert.False(nav.IsModalOpen);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BajaRechazada_IdentificaSocio_MuestraRestriccion_YConservaFicha(bool retirar)
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = CrearViewModel(mediator, nav);
        var cliente = Cliente(estado: "Activo");
        vm.Detalle = cliente;
        var rechazo = Resultado<Guid>.Fallido(DomainError.BusinessRule("No se puede cerrar al socio: tiene cuentas abiertas (AHO-01-000001)."));
        var enviado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        mediator.Send(Arg.Any<CerrarCliente>(), Arg.Any<CancellationToken>()).Returns(_ => { enviado.TrySetResult(); return rechazo; });
        mediator.Send(Arg.Any<RetirarCliente>(), Arg.Any<CancellationToken>()).Returns(_ => { enviado.TrySetResult(); return rechazo; });
        if (retirar) vm.RetirarCommand.Execute(null); else vm.CerrarCommand.Execute(null);
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        Assert.Contains(dialogo.Details, d => d.Value == cliente.NumeroCliente);
        Assert.Contains("solicitudes pendientes", dialogo.Message);
        dialogo.ConfirmCommand.Execute(null);
        await enviado.Task.WaitAsync(TimeSpan.FromSeconds(2));
        for (var i = 0; i < 100 && vm.IsBusy; i++) await Task.Delay(10);
        Assert.Same(cliente, vm.Detalle);
        Assert.Contains("AHO-01-000001", nav.MensajeNotificacion);
        await mediator.DidNotReceive().Send(Arg.Any<ConsultarCliente>(), Arg.Any<CancellationToken>());
    }
    [Theory]
    [InlineData("depositar", 1, true)]
    [InlineData("retirar", 1, false)]
    [InlineData("depositar", 2, true)]
    [InlineData("retirar", 2, false)]
    public void MenuOperarAhorro_AbreOperacionSinElegirUnaLibretaArbitraria(string accion, int cantidad, bool deposito)
    {
        using var nav = new NavigationStore();
        var mediador = Substitute.For<IMediator>();
        var vm = new SocioFichaViewModel(mediador, new SesionActual(), nav, new DialogService(mediador, nav));
        vm.Detalle = Cliente(estado: "Activo");
        for (var i = 0; i < cantidad; i++)
            vm.CuentasAhorro.Add(new CuentaAhorroDto(Guid.NewGuid(), "AHO-01-00000" + i, vm.Detalle.Id,
                Guid.NewGuid(), Guid.NewGuid(), 4, 1000, "Activa", new DateOnly(2026, 1, 1),
                new DateOnly(2026, 1, 1), null, null, []));
        string? ruta = null; object? parametro = null;
        nav.NavegacionSolicitada += (r, p) => { ruta = r; parametro = p; };
        vm.OperarAhorroCommand.Execute(accion);
        if (cantidad > 1)
        {
            Assert.Null(ruta);
            var selector = Assert.IsType<SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.LibretaSelectorViewModel>(nav.CurrentModalViewModel);
            Assert.False(selector.ContinuarCommand.CanExecute(null));
            selector.Seleccionada = vm.CuentasAhorro[1];
            selector.ContinuarCommand.Execute(null);
            Assert.Null(nav.CurrentModalViewModel);
        }
        Assert.Equal(deposito ? SICAFIN.Desktop.Navigation.Routes.Rutas.DepositoAhorro : SICAFIN.Desktop.Navigation.Routes.Rutas.RetiroAhorro, ruta);
        var operacion = Assert.IsType<SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.AhorroOperacionParams>(parametro);
        Assert.Equal(deposito, operacion.EsDeposito);
        Assert.Equal(vm.CuentasAhorro[cantidad == 1 ? 0 : 1].NumeroCuenta, operacion.NumeroCuenta);
    }

    private static ClienteDto Cliente(
        Guid? id = null,
        string estado = "Pendiente",
        string nombres = "María",
        string apellidos = "Pérez",
        string numeroCliente = "CLI-01-000042") => new(
        Id: id ?? Guid.NewGuid(),
        NumeroCliente: numeroCliente,
        NumeroDocumento: "1710034065",
        TipoDocumento: "Cédula",
        Nombres: nombres,
        Apellidos: apellidos,
        NombreCompleto: $"{nombres} {apellidos}",
        FechaNacimiento: new DateOnly(1990, 5, 12),
        Genero: null,
        Estado: estado,
        Calle: null,
        Numero: null,
        Ciudad: null,
        Provincia: null,
        Telefono: null,
        Email: null,
        Celular: null,
        SucursalId: Guid.NewGuid(),
        OficialId: null,
        FechaIngreso: new DateOnly(2026, 1, 5),
        Observaciones: null,
        FechaAprobacion: null,
        AprobadoPorUsuarioId: null,
        FechaRechazo: null,
        RechazadoPorUsuarioId: null,
        MotivoRechazo: null,
        FechaCierre: null,
        CerradoPorUsuarioId: null,
        MotivoCierre: null,
        Historial: [],
        Identificadores: [],
        Direcciones: [],
        Familiares: [],
        CreadoEn: DateTime.UtcNow);

    private static SocioFichaViewModel CrearViewModel(
        IMediator mediador, NavigationStore navigationStore)
    {
        mediador.Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarCuentasAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAporteDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarCreditos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CreditoDto>>.Exitoso([]));
        var sesion = new SesionActual();
        sesion.Iniciar(new SICAFIN.Application.Seguridad.Dtos.SesionDto(Guid.NewGuid(), "gerente", "Gerente",
            Guid.NewGuid(), "Gerente", SICAFIN.Domain.Seguridad.Permisos.Todos(), DateTime.UtcNow));
        return new(mediador, sesion, navigationStore, Substitute.For<IDialogService>());
    }

    private static void ConfigurarCargaExitosa(IMediator mediador, ClienteDto cliente)
    {
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Exitoso(
                new ListaPaginada<ClienteDto>([cliente], 1, 1, 10, 1)));
        mediador.Send(Arg.Any<ConsultarCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ClienteDto>.Exitoso(cliente));
        mediador.Send(Arg.Any<ListarCargosCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CargoClienteDto>>.Exitoso([]));
    }

    [Fact]
    public void ResumenDistingueConsultaFallidaDeSaldoCeroYNavegaRuta()
    {
        using var nav = new NavigationStore();
        var vm = CrearViewModel(Substitute.For<IMediator>(), nav);
        Assert.StartsWith("$ ", vm.ResumenAhorros);
        vm.ErrorCuentas = "Error de consulta";
        Assert.Equal("No disponible", vm.ResumenAhorros);
        Assert.Equal("No disponible", vm.ResumenAportes);
        vm.ErrorCreditos = "Error de consulta";
        Assert.Equal("No disponible", vm.ResumenCreditos);
        string? destino = null;
        nav.NavegacionSolicitada += (ruta, _) => destino = ruta;
        vm.NavegarRutaCommand.Execute("Inicio");
        Assert.Equal(SICAFIN.Desktop.Navigation.Routes.Rutas.Inicio, destino);
    }

    [Fact]
    public async Task ConsultarAsync_BusquedaVacia_MuestraErrorYSinDetalle()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.BusquedaSocio = "   ";

        await vm.ConsultarCommand.ExecuteAsync(null);

        Assert.Equal("Ingrese número de socio, documento o apellidos para consultar.",
            navigationStore.MensajeNotificacion);
        Assert.Null(vm.Detalle);
    }

    [Fact]
    public async Task ConsultarAsync_SinCoincidencias_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Exitoso(
                new ListaPaginada<ClienteDto>([], 0, 1, 10, 0)));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.BusquedaSocio = "CLI-01-999999";

        await vm.ConsultarCommand.ExecuteAsync(null);

        Assert.Equal("No se encontró ningún socio con 'CLI-01-999999'.",
            navigationStore.MensajeNotificacion);
        Assert.Null(vm.Detalle);
    }

    [Fact]
    public async Task ConsultarAsync_Exito_CargaDetalleYCargos()
    {
        var cliente = Cliente();
        var mediador = Substitute.For<IMediator>();
        ConfigurarCargaExitosa(mediador, cliente);
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.BusquedaSocio = cliente.NumeroCliente;

        await vm.ConsultarCommand.ExecuteAsync(null);

        Assert.Equal(cliente.Id, vm.Detalle?.Id);
        Assert.Equal(cliente.NumeroCliente, vm.BusquedaSocio);
        Assert.Empty(vm.Cargos);
        Assert.False(navigationStore.HayNotificacionAbierta);
        Assert.False(vm.Ocupado);
    }

    [Fact]
    public async Task AprobarAsync_SinDetalle_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);

        await vm.AprobarCommand.ExecuteAsync(null);

        Assert.Equal("Consulte primero la ficha de un socio.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task AprobarAsync_Exito_MuestraExitoYRecarga()
    {
        var cliente = Cliente();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<AprobarCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(cliente.Id));
        mediador.Send(Arg.Any<ConsultarCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ClienteDto>.Exitoso(cliente with { Estado = "Activo" }));
        mediador.Send(Arg.Any<ListarCargosCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CargoClienteDto>>.Exitoso([]));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Detalle = cliente;

        await vm.AprobarCommand.ExecuteAsync(null);

        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        await mediador.DidNotReceive().Send(Arg.Any<AprobarCliente>(), Arg.Any<CancellationToken>());
        confirmacion.ConfirmCommand.Execute(null);
        for (var i = 0; i < 100 && string.IsNullOrWhiteSpace(navigationStore.MensajeNotificacion); i++)
            await Task.Delay(10);

        Assert.Equal($"Socio {cliente.NumeroCliente} aprobado correctamente.",
            navigationStore.MensajeNotificacion);
        Assert.Equal("Activo", vm.Detalle?.Estado);
        await mediador.Received().Send(
            Arg.Is<AprobarCliente>(c => c.ClienteId == cliente.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RechazarAsync_SinMotivo_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Detalle = Cliente();
        vm.Motivo = "  ";

        await vm.RechazarCommand.ExecuteAsync(null);

        Assert.Equal("Indique por qué se rechaza.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public void SuspenderCommand_SinDetalle_NoMuestraNada()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);

        vm.SuspenderCommand.Execute(null);

        Assert.False(navigationStore.IsModalOpen);
        Assert.False(navigationStore.HayNotificacionAbierta);
    }

    [Fact]
    public void SuspenderCommand_ConDetalle_MuestraConfirmacion()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Detalle = Cliente(estado: "Activo");

        vm.SuspenderCommand.Execute(null);

        Assert.True(navigationStore.IsModalOpen);
        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    [Theory]
    [InlineData("Pendiente", true, false, false, false, false)]
    [InlineData("Activo", false, true, false, true, true)]
    [InlineData("Suspendido", false, false, true, true, true)]
    [InlineData("Cerrado", false, false, false, false, false)]
    [InlineData("Aprobado", false, false, false, false, false)] // no existe en EstadoCliente
    public void FlagsCicloVida_SegunEstado_EvaluanCorrectamente(
        string estado, bool aprobar, bool suspender, bool reactivar, bool cerrar, bool retirar)
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Detalle = Cliente(estado: estado);

        Assert.Equal(aprobar, vm.PuedeAprobar);
        Assert.Equal(suspender, vm.PuedeSuspender);
        Assert.Equal(reactivar, vm.PuedeReactivar);
        Assert.Equal(cerrar, vm.PuedeCerrar);
        Assert.Equal(retirar, vm.PuedeRetirar);
    }

    [Theory]
    [InlineData("Pendiente", "pending")]
    [InlineData("Activo", "success")]
    [InlineData("Retirado", "cancelled")]
    [InlineData("Suspendido", "warning")]
    public void BadgeKind_SegunEstado_MapeaCorrectamente(string estado, string esperado)
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Detalle = Cliente(estado: estado);

        Assert.Equal(esperado, vm.BadgeKind);
    }

    [Fact]
    public void Iniciales_ConNombres_ComponeCorrectamente()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Detalle = Cliente(nombres: "María", apellidos: "Pérez");

        Assert.Equal("MP", vm.Iniciales);
    }
    [Fact]
    public void AbrirCredito_ConservaSocioYPestanaDeOrigen()
    {
        using var nav = new NavigationStore();
        var vm = CrearViewModel(Substitute.For<IMediator>(), nav);
        vm.Detalle = Cliente(estado: "Activo"); vm.SelectedTabIndex = 1;
        string? ruta = null; object? parametro = null;
        nav.NavegacionSolicitada += (r, p) => { ruta = r; parametro = p; };
        var id = Guid.NewGuid(); vm.VerCreditoSocioCommand.Execute(id);
        Assert.Equal(SICAFIN.Desktop.Navigation.Routes.Rutas.Prestamos, ruta);
        var destino = Assert.IsType<SICAFIN.Desktop.ViewModels.Creditos.CreditoParams>(parametro);
        Assert.Equal(id, destino.CreditoId);
        Assert.Equal(new SICAFIN.Desktop.Navigation.Models.SocioFichaContext(vm.Detalle.Id, 1), destino.OrigenSocio);
    }

    [Fact]
    public async Task RegresarAFicha_RestauraPestanaDespuesDeCargarYEnmascaraDatos()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = CrearViewModel(mediator, nav); var socio = Cliente(estado: "Activo");
        ConfigurarCargaExitosa(mediator, socio);
        vm.MostrarDatosSensibles = true;
        vm.CargarDesdeContexto(new SICAFIN.Desktop.Navigation.Models.SocioFichaContext(socio.Id, 1));
        await vm.CargaActual;
        Assert.Equal(socio.Id, vm.Detalle?.Id);
        Assert.Equal(1, vm.SelectedTabIndex);
        Assert.False(vm.MostrarDatosSensibles);
    }

    [Fact]
    public void ErrorDeCreditos_NoSePresentaComoListaVacia()
    {
        using var nav = new NavigationStore(); var vm = CrearViewModel(Substitute.For<IMediator>(), nav);
        Assert.True(vm.MostrarSinCreditos);
        vm.ErrorCreditos = "No se pudo consultar";
        Assert.False(vm.MostrarSinCreditos);
        Assert.False(vm.MostrarSinCuentas);
    }

    [Fact]
    public void ResumenSolicitado_NoConfundeMontoAprobadoNiInventaCuotas()
    {
        var dto = NavegacionNotificacionesTests.Credito(Guid.NewGuid(), "Solicitado") with { MontoAprobado = 0m };
        var resumen = new CreditoVinculado(dto, "Microcrédito");
        Assert.Equal("Monto solicitado", resumen.MontoTitulo);
        Assert.Equal("Sin cuota pendiente en el cronograma", resumen.ProximaCuota);
        Assert.Equal("pending", resumen.EstadoVisual);
    }
    [Fact]
    public async Task FalloDelCatalogo_NoOcultaLosCreditosNiImpideRestaurarLaPestana()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = CrearViewModel(mediator, nav); var socio = Cliente(estado: "Activo");
        ConfigurarCargaExitosa(mediator, socio);
        var credito = NavegacionNotificacionesTests.Credito(Guid.NewGuid()) with { ClienteId = socio.Id };
        mediator.Send(Arg.Any<ListarCreditos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CreditoDto>>.Exitoso([credito]));
        mediator.Send(Arg.Any<SICAFIN.Application.Productos.Consultas.ListarProductosCredito>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Resultado<IReadOnlyList<SICAFIN.Application.Productos.Dtos.ProductoCreditoDto>>>(new InvalidOperationException("Fallo ficticio del catálogo")));
        vm.CargarDesdeContexto(new SICAFIN.Desktop.Navigation.Models.SocioFichaContext(socio.Id, 1));
        await vm.CargaActual;
        Assert.False(vm.HayErrorConsulta);
        Assert.Equal(1, vm.SelectedTabIndex);
        Assert.Equal(credito.Id, Assert.Single(vm.CreditosVinculados).Id);
    }
}
