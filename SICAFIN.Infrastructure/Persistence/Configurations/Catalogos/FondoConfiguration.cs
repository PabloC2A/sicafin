using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class FondoConfiguration : IEntityTypeConfiguration<Fondo>
{
    public void Configure(EntityTypeBuilder<Fondo> builder)
    {
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Nombre).IsRequired().HasMaxLength(60);
        builder.HasIndex(f => f.Nombre).IsUnique();
        builder.Property(f => f.Descripcion).HasMaxLength(200);
    }
}
