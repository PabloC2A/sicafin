using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Ahorros;

internal sealed class ProductoAhorroConfiguration : IEntityTypeConfiguration<ProductoAhorro>
{
    public void Configure(EntityTypeBuilder<ProductoAhorro> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Nombre).IsRequired().HasMaxLength(100);
        builder.HasIndex(p => p.Nombre).IsUnique();
        builder.Property(p => p.Descripcion).HasMaxLength(200);
        builder.Property(p => p.Tipo).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.TipoContabilidad).HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(TipoContabilidadAhorro.Caja);
        builder.Property(p => p.TasaInteresAnual).HasPrecision(7, 3);
        builder.Property(p => p.SaldoMinimoApertura).HasPrecision(19, 2);
        builder.OwnsMany(p => p.TramosTasa, t =>
        {
            t.WithOwner().HasForeignKey("ProductoAhorroId");
            t.Property<Guid>("Id");
            t.HasKey("Id");
            t.Property(x => x.Desde).HasPrecision(19, 2);
            t.Property(x => x.Hasta).HasPrecision(19, 2);
            t.Property(x => x.Tasa).HasPrecision(7, 3);
        });
        builder.OwnsMany(p => p.Cargos, c =>
        {
            c.WithOwner().HasForeignKey("ProductoAhorroId");
            c.Property<Guid>("Id");
            c.HasKey("Id");
            c.HasIndex("ProductoAhorroId", nameof(CargoDeProducto.CargoId)).IsUnique();
        });
    }
}
