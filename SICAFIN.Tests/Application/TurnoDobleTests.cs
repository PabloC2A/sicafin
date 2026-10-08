using NSubstitute;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Invariante de ventanilla: una caja, un solo turno abierto.
/// </summary>
public sealed class TurnoDobleTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private const string UsuarioId = "GERENTE1";

    [Fact]
    public async Task AbrirTurno_CajaConTurnoAbierto_BusinessRule()
    {
        var caja = SICAFIN.Domain.Caja.Caja.Crear("Ventanilla 1", SucursalId);
        var cajero = Personal.Crear("Luis", "Paz", "1101010104", "0999999999", SucursalId, esOficialCredito: false);
        var turnoAbierto = TurnoCaja.Abrir(caja.Id, cajero.Id, 50m, UsuarioId);

        var cajas = Substitute.For<ICajaRepositorio>();
        cajas.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(caja);

        var personal = Substitute.For<IPersonalRepositorio>();
        personal.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(cajero);

        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerAbiertoPorCajaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turnoAbierto);

        var uow = Substitute.For<IUnitOfWork>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(DateOnly.FromDateTime(DateTime.UtcNow));
        var usuarios = Substitute.For<IUsuarioRepositorio>();
        var handler = new AbrirTurnoHandler(cajas, personal, turnos, fecha, uow, usuarios);

        var resultado = await handler.Handle(new AbrirTurno(caja.Id, cajero.Id, 50m, UsuarioId), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
