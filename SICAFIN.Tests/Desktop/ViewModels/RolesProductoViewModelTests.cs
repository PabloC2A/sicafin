using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class RolesProductoViewModelTests
{
    private static readonly string[] TiposCuenta = ["Activo", "Pasivo", "Ingreso", "Gasto"];
    [Fact]
    public async Task GuardarVarios_SiFallaElLote_ConservaCambiosYNoActualizaCatalogo()
    {
        var mediator = Substitute.For<IMediator>();
        var cuentas = TiposCuenta.Select((tipo, i) => new CuentaDto(Guid.NewGuid(), $"{i + 1}.01", tipo, tipo, 2, true, null, true))
            .ToArray();
        mediator.Send(Arg.Any<ListarPlanCuentas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaDto>>.Exitoso(cuentas));
        mediator.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ListarMapeosRolProducto>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MapeoRolProductoDto>>.Exitoso([]));
        mediator.Send(Arg.Any<GuardarMapeosContablesProducto>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(DomainError.Invalid("Cuenta rechazada")));
        var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "admin", "Admin", Guid.NewGuid(), "Admin",
            [Permisos.ContabilidadRegistrar, Permisos.CatalogosGestionar], DateTime.UtcNow));
        using var nav = new NavigationStore();
        int actualizaciones = 0;
        var vm = new RolesProductoViewModel(mediator, sesion, nav, TipoProductoContable.Ahorro,
            Guid.NewGuid(), "Ahorro", "SinHabilitar", false, false,
            _ => { actualizaciones++; return Task.CompletedTask; });
        await vm.CargaActual;
        var filas = vm.Grupos.SelectMany(g => g.Filas).Where(f => f.Compatibles.Count > 0).Take(2).ToArray();
        Assert.Equal(2, filas.Length);
        foreach (var fila in filas) fila.Cuenta = fila.Compatibles[0];

        await vm.GuardarTodoCommand.ExecuteAsync(null);

        Assert.Contains("Cuenta rechazada", nav.MensajeNotificacion);
        Assert.Equal(0, actualizaciones);
        Assert.All(filas, fila => Assert.True(fila.Modificada));
        await mediator.Received(1).Send(Arg.Is<GuardarMapeosContablesProducto>(c => c.Cuentas.Count == 2), Arg.Any<CancellationToken>());
        await mediator.DidNotReceive().Send(Arg.Any<CrearMapeoRolProducto>(), Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task SiFallaRecargaTrasGuardar_AdvierteQueSeGuardoYBloqueaEdicion()
    {
        var mediator = Substitute.For<IMediator>();
        CuentaDto[] cuentas = [new(Guid.NewGuid(), "1.01", "Caja", "Activo", 2, true, null, true)];
        mediator.Send(Arg.Any<ListarPlanCuentas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaDto>>.Exitoso(cuentas));
        mediator.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ListarMapeosRolProducto>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MapeoRolProductoDto>>.Exitoso([]),
                Resultado<IReadOnlyList<MapeoRolProductoDto>>.Fallido(DomainError.Invalid("Error de consulta")));
        mediator.Send(Arg.Any<GuardarMapeosContablesProducto>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "admin", "Admin", Guid.NewGuid(), "Admin",
            [Permisos.ContabilidadConsultar, Permisos.ContabilidadRegistrar, Permisos.CatalogosGestionar], DateTime.UtcNow));
        using var nav = new NavigationStore();
        var vm = new RolesProductoViewModel(mediator, sesion, nav, TipoProductoContable.Ahorro,
            Guid.NewGuid(), "Ahorro", "SinHabilitar", false, false, _ => Task.CompletedTask);
        await vm.CargaActual;
        var fila = vm.Grupos.SelectMany(g => g.Filas).First(f => f.Compatibles.Count > 0);
        fila.Cuenta = fila.Compatibles[0];
        await vm.GuardarTodoCommand.ExecuteAsync(null);
        Assert.Contains("se guardaron", nav.MensajeNotificacion);
        Assert.Contains("no se pudo actualizar", nav.MensajeNotificacion);
        Assert.False(vm.MapeosCargados);
        Assert.False(vm.PuedeConfigurarCuentas);
        Assert.False(vm.PuedeHabilitar);
        Assert.False(vm.GuardarTodoCommand.CanExecute(null));
    }

    [Fact]
    public async Task SoloConsulta_PuedeVerPeroNoGuardarCuentas()
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ListarPlanCuentas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ListarMapeosRolProducto>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MapeoRolProductoDto>>.Exitoso([]));
        var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "consulta", "Consulta", Guid.NewGuid(), "Consulta",
            [Permisos.ContabilidadConsultar], DateTime.UtcNow));
        using var nav = new NavigationStore();
        var vm = new RolesProductoViewModel(mediator, sesion, nav, TipoProductoContable.Ahorro,
            Guid.NewGuid(), "Ahorro", "SinHabilitar", false, false, _ => Task.CompletedTask);
        await vm.CargaActual;
        Assert.True(vm.MapeosCargados);
        Assert.False(vm.PuedeConfigurarCuentas);
        Assert.False(vm.GuardarTodoCommand.CanExecute(null));
    }

}
