using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Fase 7: cierra Rol, Personal, SolicitudReestructura, Money y CargoCliente.
/// </summary>
public sealed class Fase7CoberturaTests
{
    // --- Rol ---

    [Fact]
    public void Rol_Crear_Validaciones_Lanza()
    {
        Assert.Throws<DomainException>(() => Rol.Crear("  ", [Permisos.ClientesConsultar]));
        Assert.Throws<DomainException>(() => Rol.Crear("Cajero", []));
        Assert.Throws<DomainException>(() => Rol.Crear("Cajero", ["   "]));
        Assert.Throws<DomainException>(() => Rol.Crear("Cajero", ["PERMISO_INEXISTENTE_X"]));
    }

    [Fact]
    public void Rol_TienePermiso_YDesactivar()
    {
        var rol = Rol.Crear("Cajero", [Permisos.ClientesConsultar, Permisos.AhorrosOperar], "desc");
        Assert.True(rol.TienePermiso(Permisos.ClientesConsultar));
        Assert.True(rol.TienePermiso("clientes.consultar"));
        Assert.False(rol.TienePermiso(Permisos.CreditosAprobar));
        rol.Desactivar();
        Assert.False(rol.Activo);
        Assert.False(rol.TienePermiso(Permisos.ClientesConsultar));
    }

    // --- Personal ---

    private static Personal NuevoEmpleado() =>
        Personal.Crear("Ana", "Torres", "1101010104", "0999999999", Guid.CreateVersion7(), true);

    [Fact]
    public void Personal_Crear_Validaciones_Lanza()
    {
        var suc = Guid.CreateVersion7();
        Assert.Throws<DomainException>(() => Personal.Crear("  ", "Torres", "1101010104", "0999999999", suc, true));
        Assert.Throws<DomainException>(() => Personal.Crear("Ana", "  ", "1101010104", "0999999999", suc, true));
        Assert.Throws<DomainException>(() => Personal.Crear("Ana", "Torres", "1101010104", "  ", suc, true));
        Assert.Throws<DomainException>(() => Personal.Crear("Ana", "Torres", "1101010104", "0999999999", Guid.Empty, true));
        Assert.Throws<DomainException>(() => Personal.Crear("Ana", "Torres", "1101010104", "0999999999", suc, true, email: "sin-arroba"));
    }

    [Fact]
    public void Personal_EnlazarYDesenlazar_Ok()
    {
        var p = NuevoEmpleado();
        var uid = Guid.CreateVersion7();
        p.EnlazarUsuario(uid);
        Assert.Equal(uid, p.UsuarioId);
        p.DesenlazarUsuario();
        Assert.Null(p.UsuarioId);
        Assert.Throws<DomainException>(() => p.EnlazarUsuario(Guid.Empty));
    }

    [Fact]
    public void Personal_Reactivar_YDesactivarIdempotente()
    {
        var p = NuevoEmpleado();
        p.Desactivar("Salida");
        Assert.False(p.Activo);
        p.Desactivar();
        p.Reactivar();
        Assert.True(p.Activo);
    }

    // --- SolicitudReestructura ---

    private static SolicitudReestructura NuevaSolicitud() =>
        SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            3, 0, null, "Apoyo", "OFICIAL1", new DateOnly(2026, 2, 1));

    [Fact]
    public void Reestructura_Solicitar_Validaciones_Lanza()
    {
        Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.Empty,
            TipoReestructura.ExtensionPlazo, 3, 0, null, "M", "O", new DateOnly(2026, 2, 1)));
        Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, -1, 0, null, "M", "O", new DateOnly(2026, 2, 1)));
        Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 0, 0, null, "M", "O", new DateOnly(2026, 2, 1)));
        Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.PeriodoGracia, 0, 0, null, "M", "O", new DateOnly(2026, 2, 1)));
        Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 3, 0, 150m, "M", "O", new DateOnly(2026, 2, 1)));
        Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 3, 0, null, "  ", "O", new DateOnly(2026, 2, 1)));
        Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 3, 0, null, "M", "  ", new DateOnly(2026, 2, 1)));
    }

    [Fact]
    public void Reestructura_Aprobar_SinAprobador_Lanza()
    {
        var s = NuevaSolicitud();
        Assert.Throws<DomainException>(() => s.Aprobar("  ", new DateOnly(2026, 2, 2)));
    }

    [Fact]
    public void Reestructura_Rechazar_OkConMotivo()
    {
        var s = NuevaSolicitud();
        s.Rechazar("Sin sustento", "GERENTE1");
        Assert.Equal(EstadoSolicitudReestructura.Rechazada, s.Estado);
        Assert.Equal("Sin sustento", s.MotivoRechazo);
        Assert.Equal("GERENTE1", s.ModificadoPor);
    }

    [Fact]
    public void Reestructura_Rechazar_Errores_Lanza()
    {
        var s = NuevaSolicitud();
        Assert.Throws<DomainException>(() => s.Rechazar("  ", "GERENTE1"));
        Assert.Throws<DomainException>(() => s.Rechazar("Motivo", "  "));
        s.Aprobar("GERENTE1", new DateOnly(2026, 2, 2));
        Assert.Throws<DomainException>(() => s.Rechazar("Tarde", "GERENTE1"));
    }

    [Fact]
    public void Reestructura_MarcarAplicada_Errores_Lanza()
    {
        var s = NuevaSolicitud();
        Assert.Throws<DomainException>(() => s.MarcarAplicada("GERENTE1"));
        s.Aprobar("GERENTE1", new DateOnly(2026, 2, 2));
        Assert.Throws<DomainException>(() => s.MarcarAplicada("  "));
    }

    // --- Money ---

    [Fact]
    public void Money_Comparaciones_YFormato()
    {
        var a = Money.De(100m);
        var b = Money.De(200m);
        Assert.True(a.EsMenorQue(b));
        Assert.False(b.EsMenorQue(a));
        Assert.True(b.EsMayorOIgualQue(a));
        Assert.True(a.EsMayorOIgualQue(Money.De(100m)));
        Assert.True(Money.De(5m).EsPositivo);
        Assert.False(Money.Cero.EsPositivo);
        Assert.Equal(Money.De(7m), Money.DesdeDecimal(7m));
        Assert.StartsWith("USD ", a.ToString());
        Assert.Contains("100", a.ToString());
        Assert.True(a < b);
        Assert.True(b > a);
        Assert.True(a <= Money.De(100m));
        Assert.True(b >= a);
        Assert.True(a != b);
        Assert.False(a != Money.De(100m));
        Assert.Equal(a.GetHashCode(), Money.De(100m).GetHashCode());
        Assert.True(a.CompareTo(null) > 0);
    }

    // --- CargoCliente ---

    private static CargoCliente NuevoCargo(decimal monto = 50m) =>
        CargoCliente.Aplicar(Guid.CreateVersion7(), Guid.CreateVersion7(), "Afiliación", monto, false);

    [Fact]
    public void Cargo_Aplicar_Validaciones_Lanza()
    {
        Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.Empty,
            Guid.CreateVersion7(), "X", 10m, false));
        Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.Empty, "X", 10m, false));
        Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.CreateVersion7(), "  ", 10m, false));
        Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.CreateVersion7(), "X", 0m, false));
        Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.CreateVersion7(), "X", 10.001m, false));
    }

    [Fact]
    public void Cargo_Abonos_Expuestos()
    {
        var c = NuevoCargo();
        c.Pagar(20m, Guid.CreateVersion7(), "CAJERO1");
        Assert.Single(c.Abonos);
        Assert.Equal(30m, c.SaldoPendiente);
    }

    [Fact]
    public void Cargo_PagarEnPagado_Lanza()
    {
        var c = NuevoCargo(10m);
        c.Pagar(10m, Guid.CreateVersion7(), "CAJERO1");
        Assert.Equal(EstadoCargoCliente.Pagado, c.Estado);
        Assert.Throws<DomainException>(() => c.Pagar(1m, Guid.CreateVersion7(), "CAJERO1"));
        Assert.Throws<DomainException>(() => c.Exonerar(1m, "M", Guid.CreateVersion7(), "CAJERO1"));
    }

    [Fact]
    public void Cargo_Exonerar_MontoCero_Lanza()
    {
        var c = NuevoCargo();
        Assert.Throws<DomainException>(() => c.Exonerar(0m, "M", Guid.CreateVersion7(), "CAJERO1"));
    }

    [Fact]
    public void Cargo_Anular_Errores_Lanza()
    {
        var pagado = NuevoCargo(10m);
        pagado.Pagar(10m, Guid.CreateVersion7(), "CAJERO1");
        Assert.Throws<DomainException>(() => pagado.Anular("M"));
        var abonado = NuevoCargo();
        abonado.Pagar(10m, Guid.CreateVersion7(), "CAJERO1");
        Assert.Throws<DomainException>(() => abonado.Anular("M"));
        Assert.Throws<DomainException>(() => NuevoCargo().Anular("  "));
    }
}
