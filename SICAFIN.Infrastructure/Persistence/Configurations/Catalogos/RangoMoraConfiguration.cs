using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class RangoMoraConfiguration : IEntityTypeConfiguration<RangoMora>
{
    public void Configure(EntityTypeBuilder<RangoMora> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Codigo).IsRequired().HasMaxLength(10);
        builder.HasIndex(r => r.Codigo).IsUnique();
        builder.Property(r => r.Nombre).IsRequired().HasMaxLength(100);
        builder.Property(r => r.ProvisionPorcentaje).HasPrecision(5, 2);
        builder.HasIndex(r => r.CanastaId);
        builder.HasOne<CanastaMora>().WithMany().HasForeignKey(r => r.CanastaId).OnDelete(DeleteBehavior.Restrict);
    }
}
