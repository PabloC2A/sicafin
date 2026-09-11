using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class MapeoProductoCanastaConfiguration : IEntityTypeConfiguration<MapeoProductoCanasta>
{
    public void Configure(EntityTypeBuilder<MapeoProductoCanasta> builder)
    {
        builder.HasKey(m => m.Id);
        builder.HasIndex(m => m.ProductoCreditoId).IsUnique();
    }
}
