using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

public class CalendarioLaboralConfiguration : IEntityTypeConfiguration<CalendarioLaboral>
{
    public void Configure(EntityTypeBuilder<CalendarioLaboral> builder)
    {
        builder.HasKey(c => c.Id);
    }
}
