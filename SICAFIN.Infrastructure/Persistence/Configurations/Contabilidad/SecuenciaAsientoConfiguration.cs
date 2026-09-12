using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Infrastructure.Persistence.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

internal sealed class SecuenciaAsientoConfiguration : IEntityTypeConfiguration<SecuenciaAsiento>
{
    public void Configure(EntityTypeBuilder<SecuenciaAsiento> builder)
    {
        builder.HasKey(s => s.Id);
    }
}
