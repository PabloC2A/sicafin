using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Aportes;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Aportes;

internal sealed class CuentaAporteConfiguration : IEntityTypeConfiguration<CuentaAporte>
{
    public void Configure(EntityTypeBuilder<CuentaAporte> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.NumeroCuenta).IsRequired().HasMaxLength(16);
        builder.HasIndex(c => c.NumeroCuenta).IsUnique();
        builder.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.ValorNominal).HasPrecision(19, 2);
        builder.Property(c => c.ExcedentePorPagar).HasPrecision(19, 2);
        builder.HasIndex(c => c.ClienteId);
        builder.Ignore(c => c.Total);
        builder.OwnsMany(c => c.Movimientos, m =>
        {
            m.WithOwner().HasForeignKey("CuentaId");
            m.Property<Guid>("Id");
            m.HasKey("Id");
            m.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
            m.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
            m.Property(x => x.Referencia).HasMaxLength(60);
            m.Property(x => x.Banco).HasMaxLength(100);
        });
    }
}
