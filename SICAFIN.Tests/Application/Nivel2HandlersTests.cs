using NSubstitute;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Nivel 2: ventanilla sin vigencia no opera.
/// </summary>
public sealed class Nivel2HandlersTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private const string UsuarioId = "GERENTE1";

    private static (ICajaRepositorio Cajas, IPersonalRepositorio Personal, ITurnoCajaRepositorio Turnos, IFechaOperativa Fecha, IUnitOfWork Uow)
        Mocks(Caja caja, Personal cajero, DateOnly hoy)
    {
        var cajas = Substitute.For<ICajaRepositorio>();
        cajas.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(caja);

        var personal = Substitute.For<IPersonalRepositorio>();
        personal.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(cajero);

        var turnos = Substitute.For<ITurnoCajaRepositorio>();

        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(hoy);

        var uow = Substitute.For<IUnitOfWork>();
        return (cajas, personal, turnos, fecha, uow);
    }

    [Fact]
    public async Task AbrirTurno_CajaVencida_BusinessRule()
    {
        var caja = Caja.Crear("Ventanilla 1", SucursalId, null,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var cajero = Personal.Crear("Luis", "Paz", "1101010104", "0999999999", SucursalId, esOficialCredito: false);
        var (cajas, personal, turnos, fecha, uow) = Mocks(caja, cajero, new DateOnly(2027, 1, 5));
        var handler = new AbrirTurnoHandler(cajas, personal, turnos, fecha, uow);

        var r = await handler.Handle(new AbrirTurno(caja.Id, cajero.Id, 50m, UsuarioId), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AbrirTurno_CajaVigente_Ok()
    {
        var caja = Caja.Crear("Ventanilla 1", SucursalId, null,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var cajero = Personal.Crear("Luis", "Paz", "1101010104", "0999999999", SucursalId, esOficialCredito: false);
        var (cajas, personal, turnos, fecha, uow) = Mocks(caja, cajero, new DateOnly(2026, 6, 15));
        var handler = new AbrirTurnoHandler(cajas, personal, turnos, fecha, uow);

        var r = await handler.Handle(new AbrirTurno(caja.Id, cajero.Id, 50m, UsuarioId), CancellationToken.None);

        Assert.True(r.EsExitoso);
    }
}
