using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class ProcesoProgramadoConfiguration : IEntityTypeConfiguration<ProcesoProgramado>
{
    public void Configure(EntityTypeBuilder<ProcesoProgramado> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Nombre).IsRequired().HasMaxLength(60);
        builder.HasIndex(p => p.Nombre).IsUnique();
        builder.Property(p => p.ExpresionCron).IsRequired().HasMaxLength(30);
        builder.Property(p => p.Descripcion).HasMaxLength(200);
        builder.OwnsMany(p => p.Parametros, x =>
        {
            x.WithOwner().HasForeignKey("ProcesoProgramadoId");
            x.Property<Guid>("Id");
            x.HasKey("Id");
            x.Property(y => y.Nombre).IsRequired().HasMaxLength(60);
            x.Property(y => y.Valor).IsRequired().HasMaxLength(500);
            x.Property(y => y.Descripcion).HasMaxLength(200);
        });
    }
}
