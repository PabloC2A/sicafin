using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Seguridad;

internal sealed class RolConfiguration : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Nombre).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => r.Nombre).IsUnique();
        builder.Property(r => r.Descripcion).HasMaxLength(200);
        builder.Property(r => r.Permisos).IsRequired().HasColumnType("TEXT");
    }
}
