using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Clientes.Eventos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// F-D6 Cierre: invariantes contables, dividendo con rastro, fecha valor,
/// clave, notificaciones, auditoría y eventos del ciclo de vida.
/// </summary>
public sealed class FD6CierreTests
{
    [Fact]
    public void Mapeo_DebeIgualHaber_Lanza()
    {
        Assert.Throws<DomainException>(() => MapeoContable.Crear(
            Guid.Empty, "DECR", "1.1.01.05.05", "1.1.01.05.05"));
    }

    [Fact]
    public async Task DesactivarCuenta_ConMovimientos_Rechaza()
    {
        var cuenta = CuentaContable.Crear("1.1.01.05.05", "Efectivo", posteable: true);
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(cuenta);
        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.TieneMovimientosAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new DesactivarCuentaContableHandler(cuentas, asientos, uow);

        var r = await handler.Handle(new DesactivarCuentaContable("1.1.01.05.05", "ADMIN"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.True(cuenta.Activa);
    }

    [Fact]
    public void PagarDividendo_DejaMovimientoDePago()
    {
        var cuenta = CuentaAporte.Abrir("APO-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 10m, new DateOnly(2026, 1, 5));
        cuenta.AcreditarDividendo(25m, "CAJERO1", 2025);

        var monto = cuenta.PagarDividendo("CAJERO1");

        Assert.Equal(25m, monto);
        Assert.Equal(0m, cuenta.ExcedentePorPagar);
        Assert.Contains(cuenta.Movimientos,
            m => m.Tipo == TipoMovimientoAporte.PagoDividendo && m.Total == 25m);
    }

    [Fact]
    public void Movimiento_FechaValor_PorDefectoHoyYAdmiteRetroactiva()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 2m, new DateOnly(2026, 1, 5));

        cuenta.Depositar(100m, "CAJERO1");
        cuenta.Retirar(10m, "CAJERO1", fechaValor: new DateOnly(2026, 1, 6));

        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), cuenta.Movimientos[0].FechaValor);
        Assert.Equal(new DateOnly(2026, 1, 6), cuenta.Movimientos[1].FechaValor);
    }

    [Fact]
    public void CambiarClave_Desbloquea()
    {
        var usuario = Usuario.Crear("cajero1", "María López", "HASH", "SALT", Guid.CreateVersion7());
        usuario.Bloquear("Prueba");

        usuario.CambiarClave("HASH2", "SALT2");

        Assert.False(usuario.Bloqueado);
        Assert.Equal(0, usuario.IntentosFallidos);
    }

    [Fact]
    public void Auditoria_ExitoConErrorYFalloSinError_Lanzan()
    {
        Assert.Throws<DomainException>(() => AuditoriaComando.Registrar(
            "ADMIN", "X.Crear", "X", new DateOnly(2026, 1, 5), true, error: "ups"));
        Assert.Throws<DomainException>(() => AuditoriaComando.Registrar(
            "ADMIN", "X.Crear", "X", new DateOnly(2026, 1, 5), false));
    }

    [Fact]
    public void CuotaVencida_DiasNegativos_Lanza()
    {
        Assert.Throws<DomainException>(() => Notificacion.CuotaVencida(
            Guid.CreateVersion7(), "CRE-01-000001", -1, new DateOnly(2026, 1, 5)));
    }

    [Fact]
    public void SuspenderYRetirar_EmitenDesactivado_YCerrarDesdeSuspendido()
    {
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula,
            "María", "López", Guid.CreateVersion7(), new DateOnly(2026, 1, 5), "ADMIN");
        cliente.Aprobar("ADMIN");

        cliente.Suspender("ADMIN");
        Assert.Contains(cliente.Eventos, e => e is ClienteDesactivado);

        cliente.Cerrar("ADMIN");
        Assert.Equal(EstadoCliente.Cerrado, cliente.Estado);
    }
}
