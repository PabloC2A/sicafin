using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Creditos;

internal sealed class DevengoInteresMensualConfiguration : IEntityTypeConfiguration<DevengoInteresMensual>
{
    public void Configure(EntityTypeBuilder<DevengoInteresMensual> b)
    {
        b.HasKey(p => p.Id);
        b.HasIndex(p => new { p.CreditoId, p.Anio, p.Mes }).IsUnique();
        b.Property(p => p.Monto).HasPrecision(19, 2);
    }
}
