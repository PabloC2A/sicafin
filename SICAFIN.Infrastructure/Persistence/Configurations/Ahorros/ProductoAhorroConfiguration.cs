using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Ahorros;

internal sealed class ProductoAhorroConfiguration : IEntityTypeConfiguration<ProductoAhorro>
{
    public void Configure(EntityTypeBuilder<ProductoAhorro> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Nombre).IsRequired().HasMaxLength(ProductoAhorro.LongitudMaximaNombre);
        builder.HasIndex(p => p.Nombre).IsUnique();
        builder.Property(p => p.NombreCorto).IsRequired().HasMaxLength(ProductoAhorro.LongitudMaximaNombreCorto);
        builder.HasIndex(p => p.NombreCorto).IsUnique();
        builder.Property(p => p.Descripcion).HasMaxLength(ProductoAhorro.LongitudMaximaDescripcion);
        builder.Property(p => p.Tipo).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.TipoContabilidad).HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(TipoContabilidadAhorro.Caja);
        builder.Property(p => p.TasaInteresAnual).HasPrecision(7, 3);
        builder.OwnsOne(p => p.Terminos, TerminosAhorroMapeo.Terminos);
        builder.OwnsOne(p => p.Inactividad, TerminosAhorroMapeo.Inactividad);
        builder.OwnsMany(p => p.Cargos, c =>
        {
            c.WithOwner().HasForeignKey("ProductoAhorroId");
            c.Property<Guid>("Id");
            c.HasKey("Id");
            c.HasIndex("ProductoAhorroId", nameof(CargoDeProducto.CargoId)).IsUnique();
        });
    }
}
