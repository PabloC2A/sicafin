using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Inicio;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class InicioFinancieroViewModelTests
{
    internal static SICAFIN.Desktop.Services.SesionActual SesionCompleta()
        => CreditoFase7Datos.Sesion([.. SICAFIN.Domain.Seguridad.Permisos.Todos()]);

    internal static ResumenInicioDto Foto(decimal saldo = 150m) => new(new(2026, 11, 13), saldo, 3, 80m, 20m,
        [new("Activo", 1, 0), new("Aprobado", 1, 0)], [new("Al día", 1, 80m)],
        [new("Crédito para emprendimiento y mejora de vivienda", 1, 80m)],
        [new(2026, 11, 100m)]);

    internal static IReadOnlyList<MayorAhorroInicioDto> Ranking() =>
        [new("Socio con nombres y apellidos muy extensos para comprobar el ajuste de columnas", 100m),
         new("Ana", 50m)];

    internal static IMediator Mediador()
    {
        var m = Substitute.For<IMediator>();
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        m.Send(Arg.Any<ObtenerAltasSociosInicio>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<GrupoSociosInicioDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso([]));
        m.Send(Arg.Any<ObtenerVencimientosCreditoInicio>(), Arg.Any<CancellationToken>()).Returns(
            Resultado<VencimientosCreditoInicioDto>.Exitoso(new(FechaFija.Defecto.Hoy, FechaFija.Defecto.Hoy.AddDays(6), 0, 0, 0m)));
        m.Send(Arg.Any<ObtenerSupervisionCajaInicio>(), Arg.Any<CancellationToken>()).Returns(
            Resultado<SupervisionCajaInicioDto>.Exitoso(new(null, 0, 0)));
        m.Send(Arg.Any<ObtenerFlujoCajaInicio>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ResumenCajaDiaInicioDto>>.Exitoso([]));
        m.Send(Arg.Any<ObtenerResumenInicio>(), Arg.Any<CancellationToken>()).Returns(Resultado<ResumenInicioDto>.Exitoso(Foto()));
        m.Send(Arg.Any<ListarMayoresAhorrosInicio>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MayorAhorroInicioDto>>.Exitoso(Ranking()));
        return m;
    }

    [Fact]
    public async Task DenegacionTrasRecargarLimpiaImportesYGraficos_ConservandoRankingAutorizado()
    {
        var m = Mediador(); using var nav = new NavigationStore();
        var vm = new InicioViewModel(m, nav, FechaFija.Defecto, InicioFinancieroViewModelTests.SesionCompleta()); await vm.CargaActual;
        Assert.Equal("$150.00", vm.Complementarios.AhorroTotal);
        m.Send(Arg.Any<ObtenerResumenInicio>(), Arg.Any<CancellationToken>()).Returns(Resultado<ResumenInicioDto>.Fallido(DomainError.Forbidden("Sin permiso")));
        await vm.RecargarCommand.ExecuteAsync(null);
        Assert.Equal("—", vm.Complementarios.AhorroTotal); Assert.Empty(vm.Complementarios.Desembolsos);
        Assert.True(vm.Complementarios.MostrarMayoresAhorros);
        Assert.NotEmpty(vm.Complementarios.MayoresAhorros);
        Assert.False(vm.Complementarios.HayComposicionCartera);
        Assert.True(vm.TieneFlujo);
        Assert.Null(vm.ErrorConsulta);

        m.Send(Arg.Any<ListarMayoresAhorrosInicio>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MayorAhorroInicioDto>>.Fallido(DomainError.Forbidden("Sin permiso")));
        await vm.RecargarCommand.ExecuteAsync(null);
        Assert.False(vm.Complementarios.MostrarMayoresAhorros);
        Assert.Empty(vm.Complementarios.MayoresAhorros);
        vm.Desactivar();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RespuestaAnteriorNoSustituyeFotoNuevaNiPublicaDespuesDeSalir(bool salir)
    {
        var m = Mediador(); var pendiente = new TaskCompletionSource<Resultado<ResumenInicioDto>>(); var llamadas = 0;
        m.Send(Arg.Any<ObtenerResumenInicio>(), Arg.Any<CancellationToken>()).Returns(_ => ++llamadas == 1
            ? pendiente.Task : Task.FromResult(Resultado<ResumenInicioDto>.Exitoso(Foto(200m))));
        using var nav = new NavigationStore(); var vm = new InicioViewModel(m, nav, FechaFija.Defecto, InicioFinancieroViewModelTests.SesionCompleta());
        if (salir) vm.Desactivar(); else await vm.RecargarCommand.ExecuteAsync(null);
        pendiente.SetResult(Resultado<ResumenInicioDto>.Exitoso(Foto(999m))); await vm.CargaActual;
        Assert.Equal(salir ? "—" : "$200.00", vm.Complementarios.AhorroTotal);
        vm.Desactivar();
    }
}
