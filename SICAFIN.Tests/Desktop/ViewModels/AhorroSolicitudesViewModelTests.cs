using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AhorroSolicitudesViewModelTests
{
    [Fact]
    public async Task TitularCargado_SeBuscaPorNombre_YSeIdentificaAlAprobar()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var cuenta = Cuenta("PendienteAprobacion");
        var titular = new SICAFIN.Application.Clientes.Dtos.ClienteDto(
            Id: cuenta.ClienteId, NumeroCliente: "CLI-01-000042", NumeroDocumento: "1710034065",
            TipoDocumento: "Cédula", Nombres: "María Fernanda", Apellidos: "Cedeño Moreira", NombreCompleto: "María Fernanda Cedeño Moreira",
            FechaNacimiento: null, Genero: null, Estado: "Activo", Calle: null, Numero: null, Ciudad: "Daule", Provincia: "Guayas",
            Telefono: null, Email: null, Celular: null, SucursalId: cuenta.SucursalId, OficialId: null,
            FechaIngreso: new(2025, 5, 13), Observaciones: null, FechaAprobacion: null, AprobadoPorUsuarioId: null,
            FechaRechazo: null, RechazadoPorUsuarioId: null, MotivoRechazo: null, FechaCierre: null, CerradoPorUsuarioId: null,
            MotivoCierre: null, Historial: [], Identificadores: [], Direcciones: [], Familiares: [], CreadoEn: DateTime.UtcNow);
        mediator.Send(Arg.Is<SICAFIN.Application.Clientes.Consultas.ConsultarCliente>(q => q.ClienteId == cuenta.ClienteId), Arg.Any<CancellationToken>())
            .Returns(Resultado<SICAFIN.Application.Clientes.Dtos.ClienteDto>.Exitoso(titular));
        var vm = Crear(mediator, nav, cuenta); await vm.CargaActual;
        vm.Busqueda = "FERNANDA CEDEÑO";
        var fila = Assert.Single(vm.Paginador.Elementos);
        Assert.Equal(titular.NombreCompleto, fila.Titular);
        await vm.AprobarCommand.ExecuteAsync(fila);
        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        Assert.Contains(confirmacion.Details, detail => detail.Value == titular.NombreCompleto);
        Assert.Contains(confirmacion.Details, detail => detail.Value == cuenta.NumeroCuenta);
        vm.Desactivar();
    }

    private static CuentaAhorroDto Cuenta(string estado = "Aprobada", decimal minimo = 0m) => new(
        Guid.NewGuid(), "AHO-01-000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 3m, 0m, estado,
        new(2026, 10, 3), new(2026, 10, 3), null, null, [], SaldoMinimoApertura: minimo);

    private static TurnoCajaDto Turno() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow,
        "cajero", 100m, 100m, "Abierto", null, null, null, null, []);

    private static AhorroSolicitudesViewModel Crear(IMediator mediator, NavigationStore nav, CuentaAhorroDto cuenta, bool autorizado = true)
    {
        mediator.Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoAhorroDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([
                new(Guid.NewGuid(), "Efectivo", null, true, 1, true),
                new(Guid.NewGuid(), "Transferencia", null, false, 2, true)]));
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(Turno()));
        mediator.Send(Arg.Any<ListarSolicitudesCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([cuenta]));
        var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "cajero", "Cajero", Guid.NewGuid(), "Prueba",
            autorizado ? Permisos.Todos() : [Permisos.AhorrosConsultar], DateTime.UtcNow));
        return new(mediator, sesion, nav);
    }

    private static async Task Confirmar(NavigationStore nav, AhorroSolicitudesViewModel vm)
    {
        Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
        for (var i = 0; i < 200 && vm.IsBusy; i++) await Task.Delay(10);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task ConsultaFallida_NoPareceVacia_ConservaDatosYBloqueaDecisiones()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = Crear(mediator, nav, Cuenta("PendienteAprobacion")); await vm.CargaActual;
        mediator.Send(Arg.Any<ListarSolicitudesCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Fallido(DomainError.BusinessRule("No disponible")));
        await vm.ActualizarCommand.ExecuteAsync(null);
        Assert.Single(vm.Solicitudes);
        Assert.True(vm.HayErrorCarga); Assert.False(vm.MostrarVacio); Assert.False(vm.PuedeUsarBandeja);
        await vm.AprobarCommand.ExecuteAsync(vm.Solicitudes[0]);
        Assert.False(nav.IsModalOpen);
    }

    [Fact]
    public async Task Filtro_ConsultaEstadoReal_YBusquedaNoReconsultaBackend()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = Crear(mediator, nav, Cuenta()); await vm.CargaActual;
        vm.FiltroSeleccionado = vm.Filtros.Single(f => f.Estado == "Desistida");
        Assert.True(vm.FiltroPendiente); Assert.False(vm.PuedeUsarBandeja);
        await vm.ActualizarCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Is<ListarSolicitudesCuentaAhorro>(q => q.Estado == "Desistida"), Arg.Any<CancellationToken>());
        vm.Busqueda = "No coincide";
        Assert.True(vm.MostrarVacio);
        await mediator.Received(2).Send(Arg.Any<ListarSolicitudesCuentaAhorro>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("estado-desconocido")]
    [InlineData("Rechazada")]
    [InlineData("Desistida")]
    public async Task EstadoFinalODesconocido_NoPermiteAprobarNiPrepararActivacion(string estado)
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = Crear(mediator, nav, Cuenta(estado)); await vm.CargaActual;
        var fila = Assert.Single(vm.Solicitudes);
        Assert.False(fila.EstaPendiente); Assert.False(fila.EstaAprobada);
        await vm.AprobarCommand.ExecuteAsync(fila); vm.PrepararActivacionCommand.Execute(fila);
        Assert.Null(vm.SolicitudSeleccionada); Assert.False(nav.IsModalOpen);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Activacion_EnviaSoloDatosDelMedio_YNoSeRepite(int tipo)
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = Crear(mediator, nav, Cuenta()); await vm.CargaActual;
        var fila = Assert.Single(vm.Solicitudes);
        vm.PrepararActivacionCommand.Execute(fila);
        vm.DepositoInicial = tipo == 0 ? null : 20m;
        vm.MedioPagoSeleccionado = vm.MediosPago.Single(m => m.EsEfectivo == (tipo == 1));
        vm.Referencia = " REF-123 "; vm.Banco = " Banco ";
        mediator.Send(Arg.Any<ActivarCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(fila.Cuenta.Id));
        await vm.ActivarSolicitudCommand.ExecuteAsync(null); await Confirmar(nav, vm);
        await mediator.Received(1).Send(Arg.Is<ActivarCuentaAhorro>(c => c.CuentaId == fila.Cuenta.Id
            && c.DepositoInicial == (tipo == 0 ? null : 20m)
            && (tipo == 1 ? c.TurnoId == vm.TurnoActivo!.Id : c.TurnoId == null)
            && c.Referencia == (tipo == 2 ? "REF-123" : null)
            && c.Banco == (tipo == 2 ? "Banco" : null)), Arg.Any<CancellationToken>());
        Assert.Null(vm.SolicitudSeleccionada);
        await vm.ActivarSolicitudCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Any<ActivarCuentaAhorro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RechazoActivacion_ConservaFormularioYMuestraCausa()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = Crear(mediator, nav, Cuenta(minimo: 10m)); await vm.CargaActual;
        var fila = Assert.Single(vm.Solicitudes);
        vm.PrepararActivacionCommand.Execute(fila); vm.DepositoInicial = 5m;
        Assert.False(vm.ActivarSolicitudCommand.CanExecute(null));
        vm.DepositoInicial = 10m; vm.MedioPagoSeleccionado = vm.MediosPago.First();
        mediator.Send(Arg.Any<ActivarCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(DomainError.BusinessRule("El depósito no cubre los cargos de activación.")));
        await vm.ActivarSolicitudCommand.ExecuteAsync(null); await Confirmar(nav, vm);
        Assert.Same(fila, vm.SolicitudSeleccionada); Assert.Equal(10m, vm.DepositoInicial);
        Assert.Contains("cargos de activación", vm.ErrorOperacion);
    }

    [Fact]
    public async Task TurnoCerradoTrasPreparar_NoEnviaActivacion()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = Crear(mediator, nav, Cuenta()); await vm.CargaActual;
        vm.PrepararActivacionCommand.Execute(vm.Solicitudes[0]); vm.DepositoInicial = 20m;
        vm.MedioPagoSeleccionado = vm.MediosPago.First();
        await vm.ActivarSolicitudCommand.ExecuteAsync(null);
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        await Confirmar(nav, vm);
        Assert.True(vm.HayErrorOperacion);
        await mediator.DidNotReceive().Send(Arg.Any<ActivarCuentaAhorro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SoloConsulta_NoPreparaActivacion()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = Crear(mediator, nav, Cuenta(), autorizado: false); await vm.CargaActual;
        vm.PrepararActivacionCommand.Execute(vm.Solicitudes[0]);
        Assert.Null(vm.SolicitudSeleccionada); Assert.False(vm.ActivarSolicitudCommand.CanExecute(null));
    }
}
