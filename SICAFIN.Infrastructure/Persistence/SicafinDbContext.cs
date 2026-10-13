using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence.Contabilidad;
using SICAFIN.Infrastructure.Persistence.Interceptors;

namespace SICAFIN.Infrastructure.Persistence;

public sealed class SicafinDbContext : DbContext
{
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<IdentificadorCliente> IdentificadoresCliente => Set<IdentificadorCliente>();
    public DbSet<DireccionCliente> DireccionesCliente => Set<DireccionCliente>();
    public DbSet<FamiliarCliente> FamiliaresCliente => Set<FamiliarCliente>();
    public DbSet<Sucursal> Sucursales => Set<Sucursal>();
    public DbSet<SecuenciaCliente> SecuenciasCliente => Set<SecuenciaCliente>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<CuentaContable> CuentasContables => Set<CuentaContable>();
    public DbSet<AsientoContable> AsientosContables => Set<AsientoContable>();
    public DbSet<PeriodoContable> PeriodosContables => Set<PeriodoContable>();
    public DbSet<MapeoRolProducto> MapeosRolProducto => Set<MapeoRolProducto>();
    public DbSet<MapeoRolCredito> MapeosRolCredito => Set<MapeoRolCredito>();
    public DbSet<MapeoRolAporte> MapeosRolAporte => Set<MapeoRolAporte>();
    public DbSet<MapeoActividadFinanciera> MapeosActividadFinanciera => Set<MapeoActividadFinanciera>();
    public DbSet<SecuenciaAsiento> SecuenciasAsiento => Set<SecuenciaAsiento>();
    public DbSet<ConfiguracionSistema> Configuraciones => Set<ConfiguracionSistema>();
    public DbSet<MedioPago> MediosPago => Set<MedioPago>();
    public DbSet<Cargo> Cargos => Set<Cargo>();
    public DbSet<Feriado> Feriados => Set<Feriado>();
    public DbSet<Personal> Personal => Set<Personal>();
    public DbSet<ProductoAhorro> ProductosAhorro => Set<ProductoAhorro>();
    public DbSet<ProductoCredito> ProductosCredito => Set<ProductoCredito>();
    public DbSet<ProductoAporte> ProductosAporte => Set<ProductoAporte>();
    public DbSet<Domain.Caja.Caja> Cajas => Set<Domain.Caja.Caja>();
    public DbSet<TurnoCaja> TurnosCaja => Set<TurnoCaja>();
    public DbSet<CargoCliente> CargosCliente => Set<CargoCliente>();
    public DbSet<CargoCuentaAhorro> CargosCuentaAhorro => Set<CargoCuentaAhorro>();
    public DbSet<SecuenciaCuentaFila> SecuenciasCuenta => Set<SecuenciaCuentaFila>();
    public DbSet<CuentaAhorro> CuentasAhorro => Set<CuentaAhorro>();
    public DbSet<CuentaAporte> CuentasAporte => Set<CuentaAporte>();
    public DbSet<Credito> Creditos => Set<Credito>();
    public DbSet<Moneda> Monedas => Set<Moneda>();
    public DbSet<Fondo> Fondos => Set<Fondo>();
    public DbSet<GrupoImpuesto> GruposImpuestos => Set<GrupoImpuesto>();
    public DbSet<CanastaMora> CanastasMora => Set<CanastaMora>();
    public DbSet<RangoMora> RangosMora => Set<RangoMora>();
    public DbSet<CalendarioLaboral> Calendario => Set<CalendarioLaboral>();
    public DbSet<ServicioExterno> ServiciosExternos => Set<ServicioExterno>();
    public DbSet<ProcesoProgramado> ProcesosProgramados => Set<ProcesoProgramado>();
    public DbSet<EjecucionProceso> EjecucionesProceso => Set<EjecucionProceso>();
    public DbSet<ResumenAnual> ResumenesAnuales => Set<ResumenAnual>();
    public DbSet<AuditoriaComando> AuditoriaComandos => Set<AuditoriaComando>();
    public DbSet<CierreContable> CierresContables => Set<CierreContable>();
    public DbSet<MapeoMedioPagoCuenta> MapeosMedioPagoCuenta => Set<MapeoMedioPagoCuenta>();
    public DbSet<MapeoProductoCanasta> MapeosProductoCanasta => Set<MapeoProductoCanasta>();
    public DbSet<EtiquetaMoraCredito> EtiquetasMora => Set<EtiquetaMoraCredito>();
    public DbSet<PausaMora> PausasMora => Set<PausaMora>();
    public DbSet<ProvisionCartera> ProvisionesCartera => Set<ProvisionCartera>();
    public DbSet<DevengoInteresMensual> DevengosInteres => Set<DevengoInteresMensual>();
    public DbSet<SolicitudReestructura> SolicitudesReestructura => Set<SolicitudReestructura>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<HistorialOficialCredito> HistorialOficiales => Set<HistorialOficialCredito>();
    public DbSet<VerificacionBuro> VerificacionesBuro => Set<VerificacionBuro>();

    public SicafinDbContext(DbContextOptions<SicafinDbContext> options) : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);

        var coreOptions = optionsBuilder.Options.FindExtension<Microsoft.EntityFrameworkCore.Infrastructure.CoreOptionsExtension>();
        var interceptoresExistentes = coreOptions?.Interceptors;

        if (interceptoresExistentes is null || !interceptoresExistentes.Any(i => i is IntegridadContableInterceptor))
            optionsBuilder.AddInterceptors(new IntegridadContableInterceptor());

        if (interceptoresExistentes is null || !interceptoresExistentes.Any(i => i is InmutabilidadFinancieraInterceptor))
            optionsBuilder.AddInterceptors(new InmutabilidadFinancieraInterceptor());
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SicafinDbContext).Assembly);
    }

    public override int SaveChanges()
    {
        ActualizarAuditoria();
        return base.SaveChanges();
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ActualizarAuditoria();
        return await base.SaveChangesAsync(cancellationToken);
    }

    private void ActualizarAuditoria()
    {
        foreach (var entry in ChangeTracker.Entries<Domain.Common.EntidadBase>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.RegistrarCreacion();
                    break;
                case EntityState.Modified:
                    entry.Entity.RegistrarModificacion();
                    break;
            }
        }
    }
}
