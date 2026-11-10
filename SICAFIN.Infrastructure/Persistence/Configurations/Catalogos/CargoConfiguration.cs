using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class CargoConfiguration : IEntityTypeConfiguration<Cargo>
{
    public void Configure(EntityTypeBuilder<Cargo> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Nombre).IsRequired().HasMaxLength(100);
        builder.HasIndex(c => c.Nombre).IsUnique();
        builder.Property(c => c.Monto).HasPrecision(19, 2);
        builder.Property(c => c.TipoCalculo).HasConversion<string>().HasMaxLength(30)
            .HasDefaultValue(TipoCalculoCargo.Fijo);
        builder.Property(c => c.CuentaIngresoCodigo).HasMaxLength(30);
        builder.Property(c => c.AplicaA).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Momento).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Descripcion).HasMaxLength(200);
    }
}
