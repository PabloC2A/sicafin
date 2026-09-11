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
using SICAFIN.Infrastructure.Accounting;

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
    public DbSet<MapeoContable> MapeosContables => Set<MapeoContable>();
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
    public DbSet<SolicitudReestructura> SolicitudesReestructura => Set<SolicitudReestructura>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<HistorialOficialCredito> HistorialOficiales => Set<HistorialOficialCredito>();
    public DbSet<VerificacionBuro> VerificacionesBuro => Set<VerificacionBuro>();

    public SicafinDbContext(DbContextOptions<SicafinDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Cliente>(b =>
        {
            b.HasKey(s => s.Id);
            b.Property(s => s.NumeroCliente).IsRequired().HasMaxLength(16);
            b.HasIndex(s => s.NumeroCliente).IsUnique();
            b.Property(s => s.NumeroDocumento).IsRequired().HasMaxLength(20);
            b.HasIndex(s => s.NumeroDocumento).IsUnique();
            b.Property(s => s.Nombres).IsRequired().HasMaxLength(100);
            b.Property(s => s.Apellidos).IsRequired().HasMaxLength(100);
            b.Property(s => s.TipoDocumento).HasConversion<string>().HasMaxLength(20);
            b.Property(s => s.Estado).HasConversion<string>().HasMaxLength(20);
            b.Property(s => s.Genero).HasConversion<string?>().HasMaxLength(20);
            b.Property(s => s.Telefono).HasMaxLength(20);
            b.Property(s => s.Email).HasMaxLength(100);
            b.Property(s => s.Celular).HasMaxLength(20);
            b.Property(s => s.Observaciones).HasMaxLength(500);
            b.Property(s => s.AprobadoPorUsuarioId).HasMaxLength(100);
            b.Property(s => s.RechazadoPorUsuarioId).HasMaxLength(100);
            b.Property(s => s.MotivoRechazo).HasMaxLength(500);
            b.Property(s => s.CerradoPorUsuarioId).HasMaxLength(100);
            b.Property(s => s.MotivoCierre).HasMaxLength(500);
            b.OwnsOne(s => s.Direccion, d =>
            {
                d.Property(x => x.Calle).HasMaxLength(200);
                d.Property(x => x.Numero).HasMaxLength(20);
                d.Property(x => x.Ciudad).HasMaxLength(100);
                d.Property(x => x.Provincia).HasMaxLength(100);
            });
            b.OwnsMany(s => s.HistorialEstados, h =>
            {
                h.WithOwner().HasForeignKey("ClienteId");
                h.Property<Guid>("Id");
                h.HasKey("Id");
                h.Property(x => x.EstadoAnterior).HasConversion<string>().HasMaxLength(20);
                h.Property(x => x.EstadoNuevo).HasConversion<string>().HasMaxLength(20);
                h.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
                h.Property(x => x.Motivo).HasMaxLength(500);
            });
            b.HasOne<Sucursal>().WithMany().HasForeignKey(s => s.SucursalId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<IdentificadorCliente>(b =>
        {
            b.HasKey(i => i.Id);
            b.Property(i => i.Numero).IsRequired().HasMaxLength(30);
            b.Property(i => i.Descripcion).HasMaxLength(500);
            b.Property(i => i.TipoDocumento).HasConversion<string>().HasMaxLength(20);
            b.Property(i => i.Estado).HasConversion<string>().HasMaxLength(20);
            // unique_identifier_key de Fineract: (tipo, numero) global.
            b.HasIndex(i => new { i.TipoDocumento, i.Numero }).IsUnique();
            b.HasIndex(i => i.ClienteId);
            b.HasOne<Cliente>().WithMany(c => c.Identificadores).HasForeignKey(i => i.ClienteId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DireccionCliente>(b =>
        {
            b.HasKey(d => d.Id);
            b.Property(d => d.Tipo).HasConversion<string>().HasMaxLength(20);
            b.Property(d => d.Calle).HasMaxLength(200);
            b.Property(d => d.Linea1).HasMaxLength(200);
            b.Property(d => d.Linea2).HasMaxLength(200);
            b.Property(d => d.Recinto).HasMaxLength(100);
            b.Property(d => d.Ciudad).IsRequired().HasMaxLength(100);
            b.Property(d => d.Provincia).IsRequired().HasMaxLength(100);
            b.Property(d => d.Pais).HasMaxLength(60);
            b.Property(d => d.CodigoPostal).HasMaxLength(20);
            b.Property(d => d.Observacion).HasMaxLength(500);
            b.HasIndex(d => d.ClienteId);
            b.HasOne<Cliente>().WithMany(c => c.Direcciones).HasForeignKey(d => d.ClienteId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FamiliarCliente>(b =>
        {
            b.HasKey(f => f.Id);
            b.Property(f => f.Nombres).IsRequired().HasMaxLength(100);
            b.Property(f => f.Apellidos).HasMaxLength(100);
            b.Property(f => f.Parentesco).HasConversion<string>().HasMaxLength(30);
            b.Property(f => f.Telefono).HasMaxLength(20);
            b.Property(f => f.Genero).HasConversion<string?>().HasMaxLength(20);
            b.Property(f => f.Ocupacion).HasMaxLength(100);
            b.Property(f => f.Observacion).HasMaxLength(500);
            b.HasIndex(f => f.ClienteId);
            b.HasOne<Cliente>().WithMany(c => c.Familiares).HasForeignKey(f => f.ClienteId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SecuenciaCliente>(b =>
        {
            b.HasKey(s => s.SucursalId);
        });

        modelBuilder.Entity<Usuario>(b =>
        {
            b.HasKey(u => u.Id);
            b.Property(u => u.Codigo).IsRequired().HasMaxLength(30);
            b.HasIndex(u => u.Codigo).IsUnique();
            b.Property(u => u.Nombres).IsRequired().HasMaxLength(100);
            b.Property(u => u.HashClave).IsRequired();
            b.Property(u => u.Salt).IsRequired();
            b.HasOne<Rol>().WithMany().HasForeignKey(u => u.RolId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Rol>(b =>
        {
            b.HasKey(r => r.Id);
            b.Property(r => r.Nombre).IsRequired().HasMaxLength(50);
            b.HasIndex(r => r.Nombre).IsUnique();
            b.Property(r => r.Descripcion).HasMaxLength(200);
            b.Property(r => r.Permisos).IsRequired().HasColumnType("TEXT");
        });

        modelBuilder.Entity<CuentaContable>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.Codigo).IsRequired().HasMaxLength(15);
            b.HasIndex(c => c.Codigo).IsUnique();
            b.Property(c => c.Nombre).IsRequired().HasMaxLength(100);
            b.Property(c => c.Descripcion).HasMaxLength(500);
            b.Property(c => c.Tipo).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<AsientoContable>(b =>
        {
            b.HasKey(a => a.Id);
            b.HasIndex(a => a.Numero).IsUnique();
            b.Property(a => a.Detalle).IsRequired().HasMaxLength(200);
            b.Property(a => a.Beneficiario).HasMaxLength(100);
            b.Property(a => a.Tipo).HasConversion<string>().HasMaxLength(20);
            b.Property(a => a.Estado).HasConversion<string>().HasMaxLength(20);
            b.Property(a => a.Origen).HasMaxLength(30);
            b.OwnsMany(a => a.Partidas, p =>
            {
                p.WithOwner().HasForeignKey("AsientoId");
                p.Property<Guid>("Id");
                p.HasKey("Id");
                p.Property(x => x.CuentaCodigo).IsRequired().HasMaxLength(15);
                p.Property(x => x.Descripcion).HasMaxLength(100);
            });
        });

        modelBuilder.Entity<PeriodoContable>(b =>
        {
            b.HasKey(p => p.Id);
            b.HasIndex(p => new { p.Anio, p.Mes }).IsUnique();
            b.Property(p => p.CerradoPor).HasMaxLength(100);
        });

        modelBuilder.Entity<MapeoContable>(b =>
        {
            b.HasKey(m => m.Id);
            b.HasIndex(m => new { m.ProductoId, m.Operacion }).IsUnique();
            b.Property(m => m.Operacion).IsRequired().HasMaxLength(20);
            b.Property(m => m.CuentaDebeCodigo).IsRequired().HasMaxLength(15);
            b.Property(m => m.CuentaHaberCodigo).IsRequired().HasMaxLength(15);
            b.Property(m => m.Descripcion).HasMaxLength(100);
        });

        modelBuilder.Entity<SecuenciaAsiento>(b =>
        {
            b.HasKey(s => s.Id);
        });

        modelBuilder.Entity<ConfiguracionSistema>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.Clave).IsRequired().HasMaxLength(60);
            b.HasIndex(c => c.Clave).IsUnique();
            b.Property(c => c.Valor).HasMaxLength(500);
            b.Property(c => c.Descripcion).HasMaxLength(200);
        });

        modelBuilder.Entity<MedioPago>(b =>
        {
            b.HasKey(m => m.Id);
            b.Property(m => m.Nombre).IsRequired().HasMaxLength(60);
            b.HasIndex(m => m.Nombre).IsUnique();
            b.Property(m => m.Descripcion).HasMaxLength(200);
        });

        modelBuilder.Entity<Cargo>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.Nombre).IsRequired().HasMaxLength(100);
            b.HasIndex(c => c.Nombre).IsUnique();
            b.Property(c => c.Monto).HasPrecision(19, 2);
            b.Property(c => c.AplicaA).HasConversion<string>().HasMaxLength(20);
            b.Property(c => c.Momento).HasConversion<string>().HasMaxLength(20);
            b.Property(c => c.Descripcion).HasMaxLength(200);
        });

        modelBuilder.Entity<Feriado>(b =>
        {
            b.HasKey(f => f.Id);
            b.Property(f => f.Nombre).IsRequired().HasMaxLength(100);
            b.HasIndex(f => f.Nombre).IsUnique();
            b.Property(f => f.Descripcion).HasMaxLength(200);
        });

        modelBuilder.Entity<Personal>(b =>
        {
            b.HasKey(p => p.Id);
            b.Property(p => p.Nombres).IsRequired().HasMaxLength(100);
            b.Property(p => p.Apellidos).IsRequired().HasMaxLength(100);
            b.Property(p => p.Cedula).IsRequired().HasMaxLength(20);
            b.HasIndex(p => p.Cedula).IsUnique();
            b.Property(p => p.Celular).IsRequired().HasMaxLength(20);
            b.HasIndex(p => p.Celular).IsUnique();
            b.Property(p => p.Email).HasMaxLength(100);
            b.Property(p => p.Puesto).HasMaxLength(100);
            b.HasIndex(p => p.SucursalId);
            b.HasOne<Sucursal>().WithMany().HasForeignKey(p => p.SucursalId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProductoAhorro>(b =>
        {
            b.HasKey(p => p.Id);
            b.Property(p => p.Nombre).IsRequired().HasMaxLength(100);
            b.HasIndex(p => p.Nombre).IsUnique();
            b.Property(p => p.Descripcion).HasMaxLength(200);
            b.Property(p => p.Tipo).HasConversion<string>().HasMaxLength(20);
            b.Property(p => p.TasaInteresAnual).HasPrecision(7, 2);
            b.Property(p => p.SaldoMinimoApertura).HasPrecision(19, 2);
        });

        modelBuilder.Entity<ProductoCredito>(b =>
        {
            b.HasKey(p => p.Id);
            b.Property(p => p.Nombre).IsRequired().HasMaxLength(100);
            b.HasIndex(p => p.Nombre).IsUnique();
            b.Property(p => p.Descripcion).HasMaxLength(200);
            b.Property(p => p.TasaInteresAnual).HasPrecision(7, 2);
            b.Property(p => p.TasaMoraAnual).HasPrecision(7, 2);
            b.Property(p => p.MontoMinimo).HasPrecision(19, 2);
            b.Property(p => p.MontoMaximo).HasPrecision(19, 2);
            b.Property(p => p.BaseMoraAnualDias).HasDefaultValue(365);
            b.Property(p => p.CoberturaMinimaPorcentaje).HasPrecision(5, 2);
        });

        modelBuilder.Entity<ProductoAporte>(b =>
        {
            b.HasKey(p => p.Id);
            b.Property(p => p.Nombre).IsRequired().HasMaxLength(100);
            b.HasIndex(p => p.Nombre).IsUnique();
            b.Property(p => p.Descripcion).HasMaxLength(200);
            b.Property(p => p.ValorNominal).HasPrecision(19, 2);
        });

        modelBuilder.Entity<Domain.Caja.Caja>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.Nombre).IsRequired().HasMaxLength(60);
            b.HasIndex(c => c.Nombre).IsUnique();
            b.Property(c => c.Descripcion).HasMaxLength(200);
            b.HasIndex(c => c.SucursalId);
            b.HasOne<Sucursal>().WithMany().HasForeignKey(c => c.SucursalId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TurnoCaja>(b =>
        {
            b.HasKey(t => t.Id);
            b.Property(t => t.AbiertoPor).IsRequired().HasMaxLength(100);
            b.Property(t => t.CerradoPor).HasMaxLength(100);
            b.Property(t => t.Estado).HasConversion<string>().HasMaxLength(20);
            b.Property(t => t.SaldoInicial).HasPrecision(19, 2);
            b.Property(t => t.SaldoSistema).HasPrecision(19, 2);
            b.Property(t => t.SaldoConteo).HasPrecision(19, 2);
            b.HasIndex(t => t.CajaId);
            b.HasOne<Domain.Caja.Caja>().WithMany().HasForeignKey(t => t.CajaId).OnDelete(DeleteBehavior.Restrict);
            b.OwnsMany(t => t.Movimientos, m =>
            {
                m.WithOwner().HasForeignKey("TurnoId");
                m.Property<Guid>("Id");
                m.HasKey("Id");
                m.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
                m.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
                m.Property(x => x.Descripcion).HasMaxLength(500);
            });
        });

        modelBuilder.Entity<CargoCliente>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.Nombre).IsRequired().HasMaxLength(100);
            b.Property(c => c.Monto).HasPrecision(19, 2);
            b.Property(c => c.MontoPagado).HasPrecision(19, 2);
            b.Property(c => c.MontoExonerado).HasPrecision(19, 2);
            b.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
            b.HasIndex(c => c.ClienteId);
            b.OwnsMany(c => c.Abonos, a =>
            {
                a.WithOwner().HasForeignKey("CargoClienteId");
                a.Property<Guid>("Id");
                a.HasKey("Id");
                a.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
                a.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
                a.Property(x => x.Motivo).HasMaxLength(500);
                a.Property(x => x.Referencia).HasMaxLength(60);
                a.Property(x => x.Banco).HasMaxLength(100);
            });
        });

        modelBuilder.Entity<SecuenciaCuentaFila>(b =>
        {
            b.HasKey(s => new { s.Tipo, s.SucursalId });
            b.Property(s => s.Tipo).HasMaxLength(10);
        });

        modelBuilder.Entity<CuentaAhorro>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.NumeroCuenta).IsRequired().HasMaxLength(16);
            b.HasIndex(c => c.NumeroCuenta).IsUnique();
            b.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
            b.Property(c => c.Saldo).HasPrecision(19, 2);
            b.Property(c => c.TasaPactada).HasPrecision(7, 2);
            b.HasIndex(c => c.ClienteId);
            b.OwnsMany(c => c.Movimientos, m =>
            {
                m.WithOwner().HasForeignKey("CuentaId");
                m.Property<Guid>("Id");
                m.HasKey("Id");
                m.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
                m.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
                m.Property(x => x.Descripcion).HasMaxLength(500);
                m.Property(x => x.Referencia).HasMaxLength(60);
                m.Property(x => x.Banco).HasMaxLength(100);
            });
        });

        modelBuilder.Entity<CuentaAporte>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.NumeroCuenta).IsRequired().HasMaxLength(16);
            b.HasIndex(c => c.NumeroCuenta).IsUnique();
            b.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
            b.Property(c => c.ValorNominal).HasPrecision(19, 2);
            b.Property(c => c.ExcedentePorPagar).HasPrecision(19, 2);
            b.HasIndex(c => c.ClienteId);
            b.Ignore(c => c.Total);
            b.OwnsMany(c => c.Movimientos, m =>
            {
                m.WithOwner().HasForeignKey("CuentaId");
                m.Property<Guid>("Id");
                m.HasKey("Id");
                m.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
                m.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
                m.Property(x => x.Referencia).HasMaxLength(60);
                m.Property(x => x.Banco).HasMaxLength(100);
            });
        });

        modelBuilder.Entity<Credito>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.NumeroCredito).IsRequired().HasMaxLength(16);
            b.HasIndex(c => c.NumeroCredito).IsUnique();
            b.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
            b.Property(c => c.MontoSolicitado).HasPrecision(19, 2);
            b.Property(c => c.MontoAprobado).HasPrecision(19, 2);
            b.Property(c => c.TasaAnual).HasPrecision(7, 2);
            b.Property(c => c.TasaMoraAnual).HasPrecision(7, 2);
            b.Property(c => c.AprobadoPor).HasMaxLength(100);
            b.Property(c => c.MotivoRechazo).HasMaxLength(500);
            b.Property(c => c.SaldoAFavor).HasPrecision(19, 2);
            b.Property(c => c.BaseMoraDias).HasDefaultValue(365);
            b.HasIndex(c => c.ClienteId);
            b.Ignore(c => c.SaldoCapital);
            b.OwnsMany(c => c.Cuotas, q =>
            {
                q.WithOwner().HasForeignKey("CreditoId");
                q.Property<Guid>("Id");
                q.HasKey("Id");
                q.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
                q.Ignore(x => x.Total);
                q.Ignore(x => x.SaldoCuota);
            });
            b.OwnsMany(c => c.CuotasRetiradas, q =>
            {
                q.WithOwner().HasForeignKey("CreditoId");
                q.Property<Guid>("Id");
                q.HasKey("Id");
            });
            b.OwnsMany(c => c.Garantes, g =>
            {
                g.WithOwner().HasForeignKey("CreditoId");
                g.Property<Guid>("Id");
                g.HasKey("Id");
                g.Property(x => x.Nombres).HasMaxLength(100);
                g.Property(x => x.Cedula).HasMaxLength(20);
                g.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
                g.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            });
            b.OwnsMany(c => c.Garantias, g =>
            {
                g.WithOwner().HasForeignKey("CreditoId");
                g.Property<Guid>("Id");
                g.HasKey("Id");
                g.Property(x => x.Descripcion).HasMaxLength(200);
            });
            b.OwnsMany(c => c.Transacciones, t =>
            {
                t.WithOwner().HasForeignKey("CreditoId");
                t.Property<Guid>("Id");
                t.HasKey("Id");
                t.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
                t.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
                t.Property(x => x.Referencia).HasMaxLength(60);
                t.Property(x => x.Banco).HasMaxLength(100);
            });
            b.OwnsMany(c => c.Cargos, x =>
            {
                x.WithOwner().HasForeignKey("CreditoId");
                x.Property<Guid>("Id");
                x.HasKey("Id");
                x.Property(y => y.Nombre).IsRequired().HasMaxLength(100);
                x.Property(y => y.Tipo).HasConversion<string>().HasMaxLength(30);
                x.Property(y => y.Momento).HasConversion<string>().HasMaxLength(20);
                x.Property(y => y.Estado).HasConversion<string>().HasMaxLength(20);
            });
        });

        modelBuilder.Entity<Sucursal>(b =>
        {
            b.HasKey(s => s.Id);
            b.Property(s => s.Nombre).IsRequired().HasMaxLength(100);
            b.Property(s => s.Codigo).IsRequired().HasMaxLength(20);
            b.HasIndex(s => s.Codigo).IsUnique();
            b.HasIndex(s => s.PadreId);
            b.HasOne<Sucursal>().WithMany().HasForeignKey(s => s.PadreId).OnDelete(DeleteBehavior.Restrict);
            b.OwnsOne(s => s.Direccion, d =>
            {
                d.Property(x => x.Calle).HasMaxLength(200);
                d.Property(x => x.Numero).HasMaxLength(20);
                d.Property(x => x.Ciudad).HasMaxLength(100);
                d.Property(x => x.Provincia).HasMaxLength(100);
            });
        });

        modelBuilder.Entity<Moneda>(b =>
        {
            b.HasKey(m => m.Id);
            b.Property(m => m.Codigo).IsRequired().HasMaxLength(3);
            b.HasIndex(m => m.Codigo).IsUnique();
            b.Property(m => m.Nombre).IsRequired().HasMaxLength(60);
            b.Property(m => m.Multiplo).HasPrecision(7, 4);
        });

        modelBuilder.Entity<Fondo>(b =>
        {
            b.HasKey(f => f.Id);
            b.Property(f => f.Nombre).IsRequired().HasMaxLength(60);
            b.HasIndex(f => f.Nombre).IsUnique();
            b.Property(f => f.Descripcion).HasMaxLength(200);
        });

        modelBuilder.Entity<GrupoImpuesto>(b =>
        {
            b.HasKey(g => g.Id);
            b.Property(g => g.Nombre).IsRequired().HasMaxLength(60);
            b.HasIndex(g => g.Nombre).IsUnique();
            b.Property(g => g.Descripcion).HasMaxLength(200);
            b.OwnsMany(g => g.Tramos, t =>
            {
                t.WithOwner().HasForeignKey("GrupoImpuestoId");
                t.Property<Guid>("Id");
                t.HasKey("Id");
                t.Property(x => x.Nombre).IsRequired().HasMaxLength(100);
                t.Property(x => x.Porcentaje).HasPrecision(5, 2);
                t.Property(x => x.CuentaDebeCodigo).IsRequired().HasMaxLength(30);
                t.Property(x => x.CuentaHaberCodigo).IsRequired().HasMaxLength(30);
            });
        });

        modelBuilder.Entity<CanastaMora>(b =>
        {
            b.HasKey(c => c.Id);
            b.Property(c => c.Codigo).IsRequired().HasMaxLength(20);
            b.HasIndex(c => c.Codigo).IsUnique();
            b.Property(c => c.Nombre).IsRequired().HasMaxLength(60);
            b.Property(c => c.Descripcion).HasMaxLength(200);
        });

        modelBuilder.Entity<RangoMora>(b =>
        {
            b.HasKey(r => r.Id);
            b.Property(r => r.Codigo).IsRequired().HasMaxLength(10);
            b.HasIndex(r => r.Codigo).IsUnique();
            b.Property(r => r.Nombre).IsRequired().HasMaxLength(100);
            b.Property(r => r.ProvisionPorcentaje).HasPrecision(5, 2);
            b.HasIndex(r => r.CanastaId);
            b.HasOne<CanastaMora>().WithMany().HasForeignKey(r => r.CanastaId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CalendarioLaboral>(b =>
        {
            b.HasKey(c => c.Id);
        });

        modelBuilder.Entity<ServicioExterno>(b =>
        {
            b.HasKey(s => s.Id);
            b.Property(s => s.Nombre).IsRequired().HasMaxLength(60);
            b.HasIndex(s => s.Nombre).IsUnique();
            b.Property(s => s.Tipo).HasConversion<string>().HasMaxLength(20);
            b.Property(s => s.Endpoint).IsRequired().HasMaxLength(500);
            b.Property(s => s.Parametros).HasMaxLength(500);
            b.OwnsMany(s => s.Propiedades, p =>
            {
                p.WithOwner().HasForeignKey("ServicioExternoId");
                p.Property<Guid>("Id");
                p.HasKey("Id");
                p.Property(x => x.Clave).IsRequired().HasMaxLength(60);
                p.Property(x => x.Valor).IsRequired().HasMaxLength(500);
            });
        });

        modelBuilder.Entity<ProcesoProgramado>(b =>
        {
            b.HasKey(p => p.Id);
            b.Property(p => p.Nombre).IsRequired().HasMaxLength(60);
            b.HasIndex(p => p.Nombre).IsUnique();
            b.Property(p => p.ExpresionCron).IsRequired().HasMaxLength(30);
            b.Property(p => p.Descripcion).HasMaxLength(200);
            b.OwnsMany(p => p.Parametros, x =>
            {
                x.WithOwner().HasForeignKey("ProcesoProgramadoId");
                x.Property<Guid>("Id");
                x.HasKey("Id");
                x.Property(y => y.Nombre).IsRequired().HasMaxLength(60);
                x.Property(y => y.Valor).IsRequired().HasMaxLength(500);
                x.Property(y => y.Descripcion).HasMaxLength(200);
            });
        });

        modelBuilder.Entity<EjecucionProceso>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => e.ProcesoId);
            b.HasOne<ProcesoProgramado>().WithMany().HasForeignKey(e => e.ProcesoId).OnDelete(DeleteBehavior.Restrict);
            b.Property(e => e.Estado).HasConversion<string>().HasMaxLength(10);
            b.Property(e => e.Error).HasMaxLength(500);
            b.Property(e => e.Parametros).HasMaxLength(1000);
        });

        modelBuilder.Entity<ResumenAnual>(b =>
        {
            b.HasKey(r => r.Id);
            b.HasIndex(r => new { r.Anio, r.CuentaCodigo, r.OficinaCodigo, r.MonedaCodigo }).IsUnique();
            b.Property(r => r.CuentaCodigo).IsRequired().HasMaxLength(30);
            b.Property(r => r.OficinaCodigo).IsRequired().HasMaxLength(10);
            b.Property(r => r.MonedaCodigo).IsRequired().HasMaxLength(3);
            b.Property(r => r.Debe).HasPrecision(19, 2);
            b.Property(r => r.Haber).HasPrecision(19, 2);
            b.Property(r => r.SaldoCierre).HasPrecision(19, 2);
        });

        modelBuilder.Entity<AuditoriaComando>(b =>
        {
            b.HasKey(a => a.Id);
            b.Property(a => a.UsuarioId).IsRequired().HasMaxLength(100);
            b.Property(a => a.Accion).IsRequired().HasMaxLength(100);
            b.Property(a => a.Entidad).IsRequired().HasMaxLength(100);
            b.Property(a => a.EntidadId).HasMaxLength(60);
            b.Property(a => a.Trama).HasMaxLength(2000);
            b.Property(a => a.AgenciaCodigo).HasMaxLength(10);
            b.Property(a => a.Error).HasMaxLength(500);
            b.HasIndex(a => new { a.FechaOperativa, a.Entidad });
            b.HasIndex(a => a.UsuarioId);
        });

        modelBuilder.Entity<CierreContable>(b =>
        {
            b.HasKey(c => c.Id);
            b.HasIndex(c => new { c.SucursalId, c.FechaCierre }).IsUnique();
            b.Property(c => c.CerradoPor).IsRequired().HasMaxLength(100);
            b.Property(c => c.Comentario).HasMaxLength(500);
        });

        modelBuilder.Entity<MapeoMedioPagoCuenta>(b =>
        {
            b.HasKey(m => m.Id);
            b.HasIndex(m => m.MedioPagoId).IsUnique();
            b.Property(m => m.CuentaCodigo).IsRequired().HasMaxLength(15);
        });

        modelBuilder.Entity<MapeoProductoCanasta>(b =>
        {
            b.HasKey(m => m.Id);
            b.HasIndex(m => m.ProductoCreditoId).IsUnique();
        });

        modelBuilder.Entity<EtiquetaMoraCredito>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => e.CreditoId).IsUnique();
            b.Property(e => e.RangoCodigo).IsRequired().HasMaxLength(10);
        });

        modelBuilder.Entity<PausaMora>(b =>
        {
            b.HasKey(p => p.Id);
            b.Property(p => p.Motivo).IsRequired().HasMaxLength(500);
            b.HasIndex(p => p.CreditoId);
        });

        modelBuilder.Entity<ProvisionCartera>(b =>
        {
            b.HasKey(p => p.Id);
            b.HasIndex(p => new { p.Anio, p.Mes, p.CreditoId }).IsUnique();
            b.Property(p => p.RangoCodigo).IsRequired().HasMaxLength(10);
            b.Property(p => p.Base).HasPrecision(19, 2);
            b.Property(p => p.Monto).HasPrecision(19, 2);
        });

        modelBuilder.Entity<SolicitudReestructura>(b =>
        {
            b.HasKey(s => s.Id);
            b.Property(s => s.Motivo).IsRequired().HasMaxLength(500);
            b.Property(s => s.SolicitadoPor).IsRequired().HasMaxLength(100);
            b.Property(s => s.AprobadoPor).HasMaxLength(100);
            b.Property(s => s.MotivoRechazo).HasMaxLength(500);
            b.Property(s => s.Tipo).HasConversion<string>().HasMaxLength(20);
            b.Property(s => s.Estado).HasConversion<string>().HasMaxLength(20);
            b.HasIndex(s => s.CreditoId);
        });

        modelBuilder.Entity<Notificacion>(b =>
        {
            b.HasKey(n => n.Id);
            b.Property(n => n.Mensaje).IsRequired().HasMaxLength(500);
            b.Property(n => n.Tipo).HasConversion<string>().HasMaxLength(30);
            b.HasIndex(n => new { n.SucursalId, n.Leida });
            b.HasIndex(n => n.Fecha);
        });

        modelBuilder.Entity<HistorialOficialCredito>(b =>
        {
            b.HasKey(h => h.Id);
            b.Property(h => h.Motivo).IsRequired().HasMaxLength(500);
            b.HasIndex(h => h.CreditoId);
        });

        modelBuilder.Entity<VerificacionBuro>(b =>
        {
            b.HasKey(v => v.Id);
            b.Property(v => v.Fuente).IsRequired().HasMaxLength(60);
            b.Property(v => v.RespuestaJson).HasMaxLength(2000);
            b.HasIndex(v => v.CreditoId);
        });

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
