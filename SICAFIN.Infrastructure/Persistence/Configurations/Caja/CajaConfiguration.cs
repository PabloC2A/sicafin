using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Caja;

internal sealed class CajaConfiguration : IEntityTypeConfiguration<Domain.Caja.Caja>
{
    public void Configure(EntityTypeBuilder<Domain.Caja.Caja> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Nombre).IsRequired().HasMaxLength(60);
        builder.HasIndex(c => c.Nombre).IsUnique();
        builder.Property(c => c.Descripcion).HasMaxLength(200);
        builder.HasIndex(c => c.SucursalId);
        builder.HasOne<Sucursal>().WithMany().HasForeignKey(c => c.SucursalId).OnDelete(DeleteBehavior.Restrict);
    }
}
