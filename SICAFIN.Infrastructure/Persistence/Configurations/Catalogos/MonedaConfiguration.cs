using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class MonedaConfiguration : IEntityTypeConfiguration<Moneda>
{
    public void Configure(EntityTypeBuilder<Moneda> builder)
    {
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Codigo).IsRequired().HasMaxLength(3);
        builder.HasIndex(m => m.Codigo).IsUnique();
        builder.Property(m => m.Nombre).IsRequired().HasMaxLength(60);
        builder.Property(m => m.Multiplo).HasPrecision(7, 4);
    }
}
