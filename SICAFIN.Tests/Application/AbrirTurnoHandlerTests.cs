using NSubstitute;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Application;

public sealed class AbrirTurnoHandlerTests
{
    private static IRolRepositorio RolesOperativos()
    {
        var roles = Substitute.For<IRolRepositorio>();
        roles.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Rol.Crear("Operación", [Permisos.AhorrosOperar]));
        return roles;
    }

    [Fact]
    public async Task UsuarioVinculadoConRolDeConsulta_NoAbreTurnoQueNoPuedeOperar()
    {
        var caja = Caja.Crear("Ventanilla libre", SucursalId);
        var cajero = CajeroConUsuario();
        var (cajas, personal, turnos, fecha, uow, usuarios) = Mocks(caja, cajero, new(2026, 11, 17));
        var roles = Substitute.For<IRolRepositorio>();
        roles.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Rol.Crear("Consulta", [Permisos.ClientesConsultar]));
        var r = await new AbrirTurnoHandler(cajas, personal, turnos, fecha, uow, usuarios, roles)
            .Handle(new AbrirTurno(caja.Id, cajero.Id, 50m, UsuarioId), CancellationToken.None);
        Assert.False(r.EsExitoso);
        Assert.Contains("no tiene permiso", Assert.Single(r.Errores).Mensaje);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task OperadorConTurnoEnOtraCaja_NoAbreUnSegundoTurno()
    {
        var caja = Caja.Crear("Ventanilla libre", SucursalId);
        var cajero = CajeroConUsuario();
        var (cajas, personal, turnos, fecha, uow, usuarios) = Mocks(caja, cajero, new(2026, 11, 17));
        turnos.ListarAsync(null, true, Arg.Any<CancellationToken>()).Returns([
            TurnoCaja.Abrir(Guid.NewGuid(), cajero.Id, 100m, "cajero1")]);
        var r = await new AbrirTurnoHandler(cajas, personal, turnos, fecha, uow, usuarios, RolesOperativos())
            .Handle(new AbrirTurno(caja.Id, cajero.Id, 50m, UsuarioId), CancellationToken.None);
        Assert.False(r.EsExitoso);
        Assert.Contains("cajero1", Assert.Single(r.Errores).Mensaje);
        await turnos.DidNotReceive().AgregarAsync(Arg.Any<TurnoCaja>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UsuarioVinculadoBloqueado_NoDejaUnTurnoInoperable()
    {
        var caja = Caja.Crear("Ventanilla libre", SucursalId);
        var cajero = CajeroConUsuario();
        var (cajas, personal, turnos, fecha, uow, usuarios) = Mocks(caja, cajero, new(2026, 11, 17));
        var cuenta = Usuario.Crear("cajero1", "Mariana Ponce", "hash", "salt", Guid.NewGuid());
        cuenta.Bloquear("Revisión de acceso");
        usuarios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(cuenta);
        var r = await new AbrirTurnoHandler(cajas, personal, turnos, fecha, uow, usuarios, RolesOperativos())
            .Handle(new AbrirTurno(caja.Id, cajero.Id, 50m, UsuarioId), CancellationToken.None);
        Assert.False(r.EsExitoso);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private const string UsuarioId = "GERENTE1";

    private static (ICajaRepositorio Cajas, IPersonalRepositorio Personal, ITurnoCajaRepositorio Turnos, IFechaOperativa
        Fecha, IUnitOfWork Uow, IUsuarioRepositorio Usuarios)
        Mocks(Caja caja, Personal cajero, DateOnly hoy)
    {
        var cajas = Substitute.For<ICajaRepositorio>();
        cajas.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(caja);

        var personal = Substitute.For<IPersonalRepositorio>();
        personal.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(cajero);

        var turnos = Substitute.For<ITurnoCajaRepositorio>();

        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(hoy);
        fecha.Ahora.Returns(hoy.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Local));

        var uow = Substitute.For<IUnitOfWork>();

        var usuarios = Substitute.For<IUsuarioRepositorio>();
        var rolId = Guid.CreateVersion7();
        usuarios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Usuario.Crear("cajero1", "Cajero Uno", "hash", "salt", rolId));
        return (cajas, personal, turnos, fecha, uow, usuarios);
    }

    private static Personal CajeroConUsuario()
    {
        var cajero = Personal.Crear("Luis", "Paz", "1101010104", "0999999999", SucursalId, esOficialCredito: false);
        cajero.EnlazarUsuario(Guid.CreateVersion7());
        return cajero;
    }

    [Fact]
    public async Task AbrirTurno_CajaVencida_BusinessRule()
    {
        var caja = Caja.Crear("Ventanilla 1", SucursalId, null,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var cajero = CajeroConUsuario();
        var (cajas, personal, turnos, fecha, uow, usuarios) = Mocks(caja, cajero, new DateOnly(2027, 1, 5));
        var handler = new AbrirTurnoHandler(cajas, personal, turnos, fecha, uow, usuarios, RolesOperativos());

        var r = await handler.Handle(new AbrirTurno(caja.Id, cajero.Id, 50m, UsuarioId), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AbrirTurno_CajaVigente_Ok_YOperadorEsElCajero()
    {
        var caja = Caja.Crear("Ventanilla 1", SucursalId, null,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var cajero = CajeroConUsuario();
        var (cajas, personal, turnos, fecha, uow, usuarios) = Mocks(caja, cajero, new DateOnly(2026, 6, 15));
        TurnoCaja? creado = null;
        turnos.AgregarAsync(Arg.Any<TurnoCaja>(), Arg.Any<CancellationToken>())
            .Returns(call => { creado = call.Arg<TurnoCaja>(); return Task.CompletedTask; });
        var handler = new AbrirTurnoHandler(cajas, personal, turnos, fecha, uow, usuarios, RolesOperativos());

        // Abre el supervisor (GERENTE1), pero el operador debe ser el cajero.
        var r = await handler.Handle(new AbrirTurno(caja.Id, cajero.Id, 50m, UsuarioId), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.NotNull(creado);
        Assert.Equal(UsuarioId, creado.AbiertoPor);
        Assert.Equal("cajero1", creado.OperadorUsuario);
        Assert.True(creado.PerteneceA("cajero1"));
        Assert.False(creado.PerteneceA(UsuarioId));
        Assert.Equal(fecha.Ahora.ToUniversalTime(), creado.AperturaEn);
        Assert.Equal(fecha.Hoy, Assert.Single(creado.Movimientos).FechaValor);
    }

    [Fact]
    public async Task AbrirTurno_CajeroSinUsuarioEnlazado_OperaQuienAbre()
    {
        var caja = Caja.Crear("Ventanilla 1", SucursalId, null,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var cajero = Personal.Crear("Luis", "Paz", "1101010104", "0999999999", SucursalId, esOficialCredito: false);
        var (cajas, personal, turnos, fecha, uow, usuarios) = Mocks(caja, cajero, new DateOnly(2026, 6, 15));
        TurnoCaja? creado = null;
        turnos.AgregarAsync(Arg.Any<TurnoCaja>(), Arg.Any<CancellationToken>())
            .Returns(call => { creado = call.Arg<TurnoCaja>(); return Task.CompletedTask; });
        var handler = new AbrirTurnoHandler(cajas, personal, turnos, fecha, uow, usuarios, RolesOperativos());

        var r = await handler.Handle(new AbrirTurno(caja.Id, cajero.Id, 50m, UsuarioId), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.NotNull(creado);
        Assert.Equal(UsuarioId, creado.OperadorUsuario);
    }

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
        fecha.Hoy.Returns(DateOnly.FromDateTime(DateTime.Now));
        var usuarios = Substitute.For<IUsuarioRepositorio>();
        var handler = new AbrirTurnoHandler(cajas, personal, turnos, fecha, uow, usuarios, RolesOperativos());

        var resultado = await handler.Handle(new AbrirTurno(caja.Id, cajero.Id, 50m, UsuarioId), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
