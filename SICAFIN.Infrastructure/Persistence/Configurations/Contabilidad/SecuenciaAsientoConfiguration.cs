using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Infrastructure.Accounting;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Contabilidad;

public class SecuenciaAsientoConfiguration : IEntityTypeConfiguration<SecuenciaAsiento>
{
    public void Configure(EntityTypeBuilder<SecuenciaAsiento> builder)
    {
        builder.HasKey(s => s.Id);
    }
}
