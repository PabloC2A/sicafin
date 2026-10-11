using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Fase 7: cierra Rol, Personal, SolicitudReestructura y CargoCliente.
/// </summary>
public sealed class Fase7CoberturaTests
{
    // --- Rol ---

    [Fact]
    public void Rol_Crear_Validaciones_Lanza()
    {
        Assert.Contains("El nombre del rol es obligatorio", Assert.Throws<DomainException>(() => Rol.Crear("  ", [Permisos.ClientesConsultar])).Message);
        Assert.Contains("El rol debe tener al menos un permiso", Assert.Throws<DomainException>(() => Rol.Crear("Cajero", [])).Message);
        Assert.Contains("El rol debe tener al menos un permiso", Assert.Throws<DomainException>(() => Rol.Crear("Cajero", ["   "])).Message);
        Assert.Contains("El permiso 'PERMISO_INEXISTENTE_X' no existe en el catálogo", Assert.Throws<DomainException>(() => Rol.Crear("Cajero", ["PERMISO_INEXISTENTE_X"])).Message);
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
        Assert.Contains("Los nombres son obligatorios", Assert.Throws<DomainException>(() => Personal.Crear("  ", "Torres", "1101010104", "0999999999", suc, true)).Message);
        Assert.Contains("Los apellidos son obligatorios", Assert.Throws<DomainException>(() => Personal.Crear("Ana", "  ", "1101010104", "0999999999", suc, true)).Message);
        Assert.Contains("El celular es obligatorio", Assert.Throws<DomainException>(() => Personal.Crear("Ana", "Torres", "1101010104", "  ", suc, true)).Message);
        Assert.Contains("La sucursal es obligatoria", Assert.Throws<DomainException>(() => Personal.Crear("Ana", "Torres", "1101010104", "0999999999", Guid.Empty, true)).Message);
        Assert.Contains("El correo no tiene un formato válido", Assert.Throws<DomainException>(() => Personal.Crear("Ana", "Torres", "1101010104", "0999999999", suc, true, email: "sin-arroba")).Message);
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
        Assert.Contains("El usuario es obligatorio", Assert.Throws<DomainException>(() => p.EnlazarUsuario(Guid.Empty)).Message);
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
        Assert.Contains("El crédito es obligatorio", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.Empty,
            TipoReestructura.ExtensionPlazo, 3, 0, null, "M", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("Los meses no pueden ser negativos", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, -1, 0, null, "M", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("La extensión exige meses extra", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 0, 0, null, "M", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("La gracia exige meses de gracia", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.PeriodoGracia, 0, 0, null, "M", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("La tasa debe estar entre", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 3, 0, 150m, "M", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("El motivo es obligatorio", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 3, 0, null, "  ", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("El solicitante es obligatorio", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 3, 0, null, "M", "  ", new DateOnly(2026, 2, 1))).Message);
    }

    [Fact]
    public void Reestructura_Aprobar_SinAprobador_Lanza()
    {
        var s = NuevaSolicitud();
        Assert.Contains("El aprobador es obligatorio", Assert.Throws<DomainException>(() => s.Aprobar("  ", new DateOnly(2026, 2, 2))).Message);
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
        Assert.Contains("El motivo del rechazo es obligatorio", Assert.Throws<DomainException>(() => s.Rechazar("  ", "GERENTE1")).Message);
        Assert.Contains("El usuario que rechaza es obligatorio", Assert.Throws<DomainException>(() => s.Rechazar("Motivo", "  ")).Message);
        s.Aprobar("GERENTE1", new DateOnly(2026, 2, 2));
        Assert.Contains("Solo se rechazan solicitudes pendientes", Assert.Throws<DomainException>(() => s.Rechazar("Tarde", "GERENTE1")).Message);
    }

    [Fact]
    public void Reestructura_MarcarAplicada_Errores_Lanza()
    {
        var s = NuevaSolicitud();
        Assert.Contains("Solo se aplican solicitudes aprobadas", Assert.Throws<DomainException>(() => s.MarcarAplicada("GERENTE1")).Message);
        s.Aprobar("GERENTE1", new DateOnly(2026, 2, 2));
        Assert.Contains("El usuario que aplica es obligatorio", Assert.Throws<DomainException>(() => s.MarcarAplicada("  ")).Message);
    }

    // --- CargoCliente ---

    private static CargoCliente NuevoCargo(decimal monto = 50m) =>
        CargoCliente.Aplicar(Guid.CreateVersion7(), Guid.CreateVersion7(), "Afiliación", monto, false);

    [Fact]
    public void Cargo_Aplicar_Validaciones_Lanza()
    {
        Assert.Contains("El cliente es obligatorio", Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.Empty,
            Guid.CreateVersion7(), "X", 10m, false)).Message);
        Assert.Contains("El cargo del catálogo es obligatorio", Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.Empty, "X", 10m, false)).Message);
        Assert.Contains("El nombre del cargo es obligatorio", Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.CreateVersion7(), "  ", 10m, false)).Message);
        Assert.Contains("El monto debe ser mayor a cero", Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.CreateVersion7(), "X", 0m, false)).Message);
        Assert.Contains("El monto admite máximo", Assert.Throws<DomainException>(() => CargoCliente.Aplicar(Guid.CreateVersion7(),
            Guid.CreateVersion7(), "X", 10.001m, false)).Message);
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
        Assert.Contains("El cargo está Pagado; no admite pagos", Assert.Throws<DomainException>(() => c.Pagar(1m, Guid.CreateVersion7(), "CAJERO1")).Message);
        Assert.Contains("El cargo está Pagado; no admite exoneración", Assert.Throws<DomainException>(() => c.Exonerar(1m, "M", Guid.CreateVersion7(), "CAJERO1")).Message);
    }

    [Fact]
    public void Cargo_Exonerar_MontoCero_Lanza()
    {
        var c = NuevoCargo();
        Assert.Contains("La exoneración debe estar entre", Assert.Throws<DomainException>(() => c.Exonerar(0m, "M", Guid.CreateVersion7(), "CAJERO1")).Message);
    }

    [Fact]
    public void Cargo_Anular_Errores_Lanza()
    {
        var pagado = NuevoCargo(10m);
        pagado.Pagar(10m, Guid.CreateVersion7(), "CAJERO1");
        Assert.Contains("El cargo está Pagado; no se puede anular", Assert.Throws<DomainException>(() => pagado.Anular("M")).Message);
        var abonado = NuevoCargo();
        abonado.Pagar(10m, Guid.CreateVersion7(), "CAJERO1");
        Assert.Contains("El cargo tiene abonos; no se puede anular", Assert.Throws<DomainException>(() => abonado.Anular("M")).Message);
        Assert.Contains("La anulación exige motivo", Assert.Throws<DomainException>(() => NuevoCargo().Anular("  ")).Message);
    }
}
