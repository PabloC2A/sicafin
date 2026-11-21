using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Creditos;

internal sealed class CreditoConfiguration : IEntityTypeConfiguration<Credito>
{
    public void Configure(EntityTypeBuilder<Credito> b)
    {
        b.HasKey(c => c.Id);
        b.Property(c => c.NumeroCredito).IsRequired().HasMaxLength(16);
        b.HasIndex(c => c.NumeroCredito).IsUnique();
        b.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
        b.Property(c => c.MontoSolicitado).HasPrecision(19, 2);
        b.Property(c => c.MontoAprobado).HasPrecision(19, 2);
        b.Property(c => c.ProvisionAcumulada).HasPrecision(19, 2);
        b.Property(c => c.TasaAnual).HasPrecision(7, 2);
        b.Property(c => c.TasaMoraAnual).HasPrecision(7, 2);
        b.Property(c => c.AprobadoPor).HasMaxLength(100);
        b.Property(c => c.RechazadoPor).HasMaxLength(100);
        b.Property(c => c.MotivoRechazo).HasMaxLength(500);
        b.Property(c => c.SaldoAFavor).HasPrecision(19, 2);
        b.Property(c => c.ModificadoEn).IsConcurrencyToken();
        b.Property(c => c.BaseMoraDias).HasDefaultValue(365);
        b.Property(c => c.CoberturaMinimaPorcentaje).HasPrecision(5, 2);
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
    }
}
