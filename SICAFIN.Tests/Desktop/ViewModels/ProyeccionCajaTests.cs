using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ProyeccionCajaTests
{
    private static readonly DateOnly Hoy = FechaFija.Defecto.Hoy;
    private static readonly Guid Caja = Guid.NewGuid();
    private static readonly int[] DiasHistoria = [30, 15, 1];
    private static TurnoCajaDto Turno(decimal saldo, IReadOnlyList<MovimientoCajaDto>? movimientos = null) =>
        new(Guid.NewGuid(), Caja, Guid.NewGuid(), Hoy.ToDateTime(TimeOnly.MinValue), "QA", 1000m, saldo,
            "Abierto", null, null, null, null, movimientos ?? []);
    private static MovimientoCajaDto Movimiento(int diasAtras, string tipo, decimal monto) =>
        new(tipo, monto, tipo == "Salida" ? -monto : monto, DateTime.UtcNow, null, "QA")
        { FechaValor = Hoy.AddDays(-diasAtras) };
    private static TurnoCajaDto Historia(decimal entrada = 150m, decimal salida = 50m) => Turno(1000m,
        DiasHistoria.SelectMany(d => new[] { Movimiento(d, "Entrada", entrada), Movimiento(d, "Salida", salida) }).ToArray());

    [Fact]
    public void UsaFechaValorYUltimos30Dias_SinMezclarOtrasCajasAperturasAjustesNiDuplicados()
    {
        var historia = Historia();
        var ignorados = Turno(1000m, [Movimiento(31, "Entrada", 9999m), Movimiento(0, "Entrada", 9999m),
            Movimiento(-1, "Entrada", 9999m), Movimiento(2, "Apertura", 9999m), Movimiento(3, "Ajuste", 9999m)]);
        var otraCaja = Historia(9999m) with { CajaId = Guid.NewGuid() };
        var p = ProyeccionCajaCalculada.Calcular(Turno(1000m), [historia, historia, ignorados, otraCaja], Hoy);
        Assert.Equal(3, p.DiasConOperaciones); Assert.Equal(10m, p.PromedioNetoDiario);
        Assert.Equal(1070m, p.Saldo); Assert.Equal(Hoy.AddDays(7), p.FechaEstimada);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void MenosDeTresDiasNoInventaUnaEstimacion(int dias)
    {
        var h = Turno(1000m, Enumerable.Range(1, dias).Select(d => Movimiento(d, "Entrada", 100m)).ToArray());
        Assert.Null(ProyeccionCajaCalculada.Calcular(Turno(1000m), [h], Hoy).Saldo);
    }

    [Fact]
    public void FlujoCeroConHistorialMantieneSaldo_YDeficitNoSeRecortaACero()
    {
        Assert.Equal(1000m, ProyeccionCajaCalculada.Calcular(Turno(1000m), [Historia(50m, 50m)], Hoy).Saldo);
        var deficit = ProyeccionCajaCalculada.Calcular(Turno(10m), [Historia(50m, 150m)], Hoy);
        Assert.Equal(-60m, deficit.Saldo);
        var datos = new DatosComplementariosInicio(); datos.PublicarProyeccion(deficit, 10m);
        Assert.Contains("Déficit estimado", datos.DetalleProyeccion);
        Assert.Null(ProyeccionCajaCalculada.Calcular(Turno(1000m) with { Estado = "Cerrado" }, [Historia()], Hoy).Saldo);
    }

    [Fact]
    public void RedondeaSoloResultadoFinal()
    {
        var h = Turno(1000m, [Movimiento(1, "Entrada", 30m), Movimiento(2, "Entrada", 30m), Movimiento(3, "Entrada", 40m)]);
        Assert.Equal(1023.33m, ProyeccionCajaCalculada.Calcular(Turno(1000m), [h], Hoy).Saldo);
    }

    [Fact]
    public async Task InicioConsultaSoloLaCajaActual_YLimpiaProyeccionSiFallaHistorialOSeCierraTurno()
    {
        var m = InicioFinancieroViewModelTests.Mediador(); var actual = Turno(1000m);
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(actual));
        m.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([Historia()]));
        using var nav = new NavigationStore(); var vm = new InicioViewModel(m, nav, FechaFija.Defecto); await vm.CargaActual;
        Assert.Equal("$1,070.00", vm.Complementarios.SaldoProyectado);
        await m.Received(1).Send(new ListarTurnos(Caja), Arg.Any<CancellationToken>());
        m.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Fallido(DomainError.Forbidden("Sin acceso")));
        await vm.RecargarCommand.ExecuteAsync(null); Assert.Equal("Sin estimación", vm.Complementarios.SaldoProyectado);
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        await vm.RecargarCommand.ExecuteAsync(null); Assert.Contains("Abra un turno", vm.Complementarios.DetalleProyeccion);
        vm.Desactivar();
    }

    [Fact]
    public async Task HistorialDeConsultaAnteriorNoPublicaUnaProyeccionObsoleta()
    {
        var m = InicioFinancieroViewModelTests.Mediador();
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(Turno(1000m)));
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<TurnoCajaDto>>>(); var llamadas = 0;
        m.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>()).Returns(_ => ++llamadas == 1
            ? pendiente.Task : Task.FromResult(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([Historia(50m, 50m)])));
        using var nav = new NavigationStore(); var vm = new InicioViewModel(m, nav, FechaFija.Defecto);
        await vm.RecargarCommand.ExecuteAsync(null);
        pendiente.SetResult(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([Historia()])); await vm.CargaActual;
        Assert.Equal("$1,000.00", vm.Complementarios.SaldoProyectado); vm.Desactivar();
    }
}
