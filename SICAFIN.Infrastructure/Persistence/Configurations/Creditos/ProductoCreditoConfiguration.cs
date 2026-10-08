using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Creditos;

internal sealed class ProductoCreditoConfiguration : IEntityTypeConfiguration<ProductoCredito>
{
    public void Configure(EntityTypeBuilder<ProductoCredito> b)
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
        b.Property(p => p.DevengaInteres);
    }
}
