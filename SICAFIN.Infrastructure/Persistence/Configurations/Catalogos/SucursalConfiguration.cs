using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class SucursalConfiguration : IEntityTypeConfiguration<Sucursal>
{
    public void Configure(EntityTypeBuilder<Sucursal> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Nombre).IsRequired().HasMaxLength(100);
        builder.Property(s => s.Codigo).IsRequired().HasMaxLength(20);
        builder.HasIndex(s => s.Codigo).IsUnique();
        builder.HasIndex(s => s.PadreId);
        builder.HasOne<Sucursal>().WithMany().HasForeignKey(s => s.PadreId).OnDelete(DeleteBehavior.Restrict);
        builder.OwnsOne(s => s.Direccion, d =>
        {
            d.Property(x => x.Calle).HasMaxLength(200);
            d.Property(x => x.Numero).HasMaxLength(20);
            d.Property(x => x.Ciudad).HasMaxLength(100);
            d.Property(x => x.Provincia).HasMaxLength(100);
        });
    }
}
