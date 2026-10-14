using NSubstitute;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Repositorios contables configurados como en producción para las pruebas que mueven dinero:
/// período abierto para cualquier mes y cuenta posteable y activa para cualquier código. La contabilización es estricta (sin asiento no hay movimiento), así que estas
/// pruebas no pueden depender de repositorios sin configurar.
/// </summary>
internal static class ContabilidadPruebas
{
    public static IPeriodoRepositorio Periodos()
    {
        var periodos = Substitute.For<IPeriodoRepositorio>();
        periodos.ObtenerAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => PeriodoContable.Crear((int)call[0]!, (int)call[1]!));
        return periodos;
    }

    /// <summary>
    /// Roles de ahorro completos para cualquier producto y canal: la configuración que haría el contador para un producto
    /// nuevo. Las pruebas que quieren un producto sin roles usan <see cref="MapeosRol"/> vacío.
    /// </summary>
    public static IMapeoRolProductoRepositorio RolesDeAhorroCompletos()
    {
        var roles = Substitute.For<IMapeoRolProductoRepositorio>();
        roles.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<RolContableAhorro>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => MapeoRolProducto.Crear((Guid)call[0]!, (RolContableAhorro)call[1]!,
                CuentaDePrueba((RolContableAhorro)call[1]!)));
        return roles;
    }

    /// <summary>
    /// Roles de crédito completos para cualquier producto y canal: la configuración que haría el contador para un producto
    /// nuevo. Las pruebas que quieren un producto sin roles usan <see cref="MapeosRolCredito"/> vacío.
    /// </summary>
    public static IMapeoRolCreditoRepositorio RolesDeCreditoCompletos()
    {
        var roles = Substitute.For<IMapeoRolCreditoRepositorio>();
        roles.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<RolContableCredito>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => MapeoRolCredito.Crear((Guid)call[0]!, (RolContableCredito)call[1]!,
                SICAFIN.Tests.Soporte.PlanContablePrueba.RolesCredito
                    .FirstOrDefault(r => r.Rol == (RolContableCredito)call[1]!).CuentaCodigo ?? "1.1.01.05.05"));
        return roles;
    }

    /// <summary>
    /// Producto de ahorro con todos los roles menos los indicados. Sirve para probar que una operación exige justamente el
    /// rol que dice exigir: el doble permisivo de <see cref="RolesDeAhorroCompletos"/> contesta lo que se le pida.
    /// </summary>
    public static IMapeoRolProductoRepositorio RolesDeAhorroSin(params RolContableAhorro[] faltantes)
    {
        var roles = Substitute.For<IMapeoRolProductoRepositorio>();
        roles.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<RolContableAhorro>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => faltantes.Contains((RolContableAhorro)call[1]!)
                ? null
                : MapeoRolProducto.Crear((Guid)call[0]!, (RolContableAhorro)call[1]!,
                    CuentaDePrueba((RolContableAhorro)call[1]!)));
        return roles;
    }

    /// <summary>Producto de crédito con todos los roles menos los indicados (ver <see cref="RolesDeAhorroSin"/>).</summary>
    public static IMapeoRolCreditoRepositorio RolesDeCreditoSin(params RolContableCredito[] faltantes)
    {
        var roles = Substitute.For<IMapeoRolCreditoRepositorio>();
        roles.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<RolContableCredito>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => faltantes.Contains((RolContableCredito)call[1]!)
                ? null
                : MapeoRolCredito.Crear((Guid)call[0]!, (RolContableCredito)call[1]!,
                    SICAFIN.Tests.Soporte.PlanContablePrueba.RolesCredito
                        .FirstOrDefault(r => r.Rol == (RolContableCredito)call[1]!).CuentaCodigo ?? "1.1.01.05.05"));
        return roles;
    }

    /// <summary>Mapeos de rol de crédito configurados; cualquier combinación no listada no tiene cuenta (se rechaza).</summary>
    public static IMapeoRolCreditoRepositorio MapeosRolCredito(params MapeoRolCredito[] existentes)
    {
        var mapeos = Substitute.For<IMapeoRolCreditoRepositorio>();
        mapeos.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<RolContableCredito>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => existentes.FirstOrDefault(m =>
                m.ProductoCreditoId == (Guid)call[0]! &&
                m.Rol == (RolContableCredito)call[1]! &&
                m.MedioPagoId == (Guid)call[2]!));
        return mapeos;
    }

    private static string CuentaDePrueba(RolContableAhorro rol) =>
        SICAFIN.Tests.Soporte.PlanContablePrueba.RolesAhorro.FirstOrDefault(r => r.Rol == rol).CuentaCodigo ?? "1.1.01.05.05";

    /// <summary>Mapeos de rol configurados; cualquier combinación no listada no tiene cuenta (se rechaza).</summary>
    public static IMapeoRolProductoRepositorio MapeosRol(params MapeoRolProducto[] existentes)
    {
        var mapeos = Substitute.For<IMapeoRolProductoRepositorio>();
        mapeos.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<RolContableAhorro>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => existentes.FirstOrDefault(m =>
                m.ProductoId == (Guid)call[0]! &&
                m.Rol == (RolContableAhorro)call[1]! &&
                m.MedioPagoId == (Guid)call[2]!));
        return mapeos;
    }

    /// <summary>Cuentas de actividades financieras configuradas; las no listadas no tienen cuenta (se rechaza).</summary>
    public static IMapeoActividadFinancieraRepositorio Actividades(params MapeoActividadFinanciera[] existentes)
    {
        var actividades = Substitute.For<IMapeoActividadFinancieraRepositorio>();
        actividades.ObtenerAsync(Arg.Any<ActividadFinanciera>(), Arg.Any<CancellationToken>())
            .Returns(call => existentes.FirstOrDefault(m => m.Actividad == (ActividadFinanciera)call[0]!));
        return actividades;
    }

    /// <summary>Numeración de asientos consecutiva y positiva (un asiento válido exige número mayor que cero).</summary>
    public static IAsientoRepositorio Asientos()
    {
        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.SiguienteNumeroAsync(Arg.Any<CancellationToken>())
            .Returns(1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        return asientos;
    }

    public static ICuentaContableRepositorio Plan()
    {
        var plan = Substitute.For<ICuentaContableRepositorio>();
        plan.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => CuentaContable.Crear((string)call[0]!, "Cuenta", true));
        return plan;
    }
}
