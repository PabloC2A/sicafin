using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class GrupoImpuestoConfiguration : IEntityTypeConfiguration<GrupoImpuesto>
{
    public void Configure(EntityTypeBuilder<GrupoImpuesto> builder)
    {
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Nombre).IsRequired().HasMaxLength(60);
        builder.HasIndex(g => g.Nombre).IsUnique();
        builder.Property(g => g.Descripcion).HasMaxLength(200);
        builder.OwnsMany(g => g.Tramos, t =>
        {
            t.WithOwner().HasForeignKey("GrupoImpuestoId");
            t.Property<Guid>("Id");
            t.HasKey("Id");
            t.Property(x => x.Nombre).IsRequired().HasMaxLength(100);
            t.Property(x => x.Porcentaje).HasPrecision(5, 2);
            t.Property(x => x.CuentaDebeCodigo).IsRequired().HasMaxLength(30);
            t.Property(x => x.CuentaHaberCodigo).IsRequired().HasMaxLength(30);
        });
    }
}
