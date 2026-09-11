using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class CanastaMoraConfiguration : IEntityTypeConfiguration<CanastaMora>
{
    public void Configure(EntityTypeBuilder<CanastaMora> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Codigo).IsRequired().HasMaxLength(20);
        builder.HasIndex(c => c.Codigo).IsUnique();
        builder.Property(c => c.Nombre).IsRequired().HasMaxLength(60);
        builder.Property(c => c.Descripcion).HasMaxLength(200);
    }
}
