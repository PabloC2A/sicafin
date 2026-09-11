using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class EjecucionProcesoConfiguration : IEntityTypeConfiguration<EjecucionProceso>
{
    public void Configure(EntityTypeBuilder<EjecucionProceso> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.ProcesoId);
        builder.HasOne<ProcesoProgramado>().WithMany().HasForeignKey(e => e.ProcesoId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(e => e.Estado).HasConversion<string>().HasMaxLength(10);
        builder.Property(e => e.Error).HasMaxLength(500);
        builder.Property(e => e.Parametros).HasMaxLength(1000);
    }
}
