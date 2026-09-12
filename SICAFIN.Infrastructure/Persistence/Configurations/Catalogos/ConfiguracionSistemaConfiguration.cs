using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class ConfiguracionSistemaConfiguration : IEntityTypeConfiguration<ConfiguracionSistema>
{
    public void Configure(EntityTypeBuilder<ConfiguracionSistema> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Clave).IsRequired().HasMaxLength(60);
        builder.HasIndex(c => c.Clave).IsUnique();
        builder.Property(c => c.Valor).HasMaxLength(500);
        builder.Property(c => c.Descripcion).HasMaxLength(200);
    }
}
