using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Ventanilla: caja física y turnos con cierre contado.
/// </summary>
public sealed class CajaTurnoTests
{
    private static readonly Guid CajaId = Guid.CreateVersion7();
    private static readonly Guid PersonalId = Guid.CreateVersion7();
    private const string Usuario = "CAJERO1";

    private static TurnoCaja AbrirTurno(decimal fondo = 100m) =>
        TurnoCaja.Abrir(CajaId, PersonalId, fondo, Usuario);

    [Fact]
    public void AperturaUtcYFechaValorOperativaSeConservanPorSeparado()
    {
        var aperturaUtc = new DateTime(2025, 5, 14, 4, 30, 0, DateTimeKind.Utc);
        var fechaOperativa = new DateOnly(2025, 5, 13);
        var turno = TurnoCaja.Abrir(CajaId, PersonalId, 100m, Usuario,
            aperturaEn: aperturaUtc, fechaOperativa: fechaOperativa);
        Assert.Equal(aperturaUtc, turno.AperturaEn);
        Assert.Equal(fechaOperativa, Assert.Single(turno.Movimientos).FechaValor);
        var cierreUtc = aperturaUtc.AddMinutes(30);
        turno.Cerrar(100m, Usuario, cierreUtc);
        Assert.Equal(cierreUtc, turno.CierreEn);
    }

    [Fact]
    public void CierreAnteriorAAperturaNoCambiaElTurno()
    {
        var aperturaUtc = new DateTime(2025, 5, 13, 17, 0, 0, DateTimeKind.Utc);
        var turno = TurnoCaja.Abrir(CajaId, PersonalId, 100m, Usuario, aperturaEn: aperturaUtc);
        turno.LimpiarEventos();
        Assert.Throws<DomainException>(() => turno.Cerrar(100m, Usuario, aperturaUtc.AddMinutes(-1)));
        Assert.True(turno.EstaAbierto); Assert.Null(turno.CierreEn);
        Assert.Null(turno.SaldoConteo); Assert.Empty(turno.Eventos);
    }

    [Fact]
    public void Abrir_EmiteEventoYSaldo()
    {
        var turno = AbrirTurno();

        Assert.True(turno.EstaAbierto);
        Assert.Equal(100m, turno.SaldoSistema);
        Assert.Single(turno.Movimientos);
        Assert.IsType<SICAFIN.Domain.Caja.Eventos.TurnoAbierto>(Assert.Single(turno.Eventos));
    }

    [Fact]
    public void Abrir_OperadorPorDefecto_EsQuienAbre_YExplicito_PermiteSupervisor()
    {
        var propio = AbrirTurno();
        Assert.Equal(Usuario, propio.OperadorUsuario);
        Assert.True(propio.PerteneceA(Usuario));

        var porSupervisor = TurnoCaja.Abrir(CajaId, PersonalId, 100m, "SUPERVISOR1", operadorUsuario: Usuario);
        Assert.Equal("SUPERVISOR1", porSupervisor.AbiertoPor);
        Assert.Equal(Usuario, porSupervisor.OperadorUsuario);
        Assert.True(porSupervisor.PerteneceA(Usuario));
        Assert.False(porSupervisor.PerteneceA("SUPERVISOR1"));
    }

    [Fact]
    public void Salida_SinFondos_Lanza()
    {
        var turno = AbrirTurno(fondo: 10m);

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            turno.RegistrarMovimiento(TipoMovimientoCaja.Salida, 50m, Usuario));
    }

    [Fact]
    public void Movimiento_EnCerrado_Lanza()
    {
        var turno = AbrirTurno();
        turno.Cerrar(100m, Usuario);

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            turno.RegistrarMovimiento(TipoMovimientoCaja.Entrada, 10m, Usuario));
    }

    [Fact]
    public void Cerrar_CalculaDiferencia()
    {
        var turno = AbrirTurno(fondo: 100m);
        turno.RegistrarMovimiento(TipoMovimientoCaja.Entrada, 50m, Usuario, "Depósito");
        turno.RegistrarMovimiento(TipoMovimientoCaja.Salida, 20m, Usuario, "Retiro");
        turno.LimpiarEventos();

        turno.Cerrar(128m, Usuario);

        Assert.Equal(130m, turno.SaldoSistema);
        Assert.Equal(-2m, turno.Diferencia);
        var evento = Assert.IsType<SICAFIN.Domain.Caja.Eventos.TurnoCerrado>(Assert.Single(turno.Eventos));
        Assert.Equal(-2m, evento.Diferencia);
    }

    [Fact]
    public void Ajuste_SinDescripcion_Lanza()
    {
        var turno = AbrirTurno();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            turno.RegistrarMovimiento(TipoMovimientoCaja.Ajuste, -5m, Usuario));
    }

    [Fact]
    public void Caja_SinVigencia_SiempreVigente()
    {
        var caja = Caja.Crear("Ventanilla 1", Guid.CreateVersion7());

        Assert.True(caja.EstaVigenteEn(new DateOnly(2026, 1, 1)));
        Assert.True(caja.EstaVigenteEn(new DateOnly(2030, 12, 31)));
    }

    [Fact]
    public void Caja_VigenciaInvertida_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => Caja.Crear(
            "Ventanilla 1", Guid.CreateVersion7(), null,
            new DateOnly(2026, 12, 31), new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void Caja_FueraDeVigencia_NoVigente()
    {
        var caja = Caja.Crear("Ventanilla 1", Guid.CreateVersion7(), null,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        Assert.True(caja.EstaVigenteEn(new DateOnly(2026, 6, 15)));
        Assert.False(caja.EstaVigenteEn(new DateOnly(2027, 1, 5)));
        Assert.False(caja.EstaVigenteEn(new DateOnly(2025, 12, 31)));
    }

    private static readonly Guid SucursalId = Guid.CreateVersion7();

    [Fact]
    public void Caja_Crear_NombreOSucursalVacia_Lanza()
    {
        Assert.Contains("El nombre de la caja es obligatorio", Assert.Throws<DomainException>(() => Caja.Crear("  ", SucursalId)).Message);
        Assert.Contains("La sucursal es obligatoria", Assert.Throws<DomainException>(() => Caja.Crear("Ventanilla", Guid.Empty)).Message);
    }

    [Fact]
    public void Caja_DesactivarYReactivar_Eventos()
    {
        var caja = Caja.Crear("Ventanilla 1", SucursalId);
        caja.Desactivar("Mantenimiento");
        Assert.False(caja.Activa);

        caja.Desactivar(); // idempotente, no duplica evento
        Assert.Single(caja.Eventos.OfType<SICAFIN.Domain.Caja.Eventos.CajaDesactivada>());

        caja.Reactivar();
        caja.Reactivar(); // idempotente, no duplica evento
        Assert.True(caja.Activa);
        Assert.Single(caja.Eventos.OfType<SICAFIN.Domain.Caja.Eventos.CajaReactivada>());
    }
}
