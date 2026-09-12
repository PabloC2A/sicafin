using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class ServicioExternoConfiguration : IEntityTypeConfiguration<ServicioExterno>
{
    public void Configure(EntityTypeBuilder<ServicioExterno> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Nombre).IsRequired().HasMaxLength(60);
        builder.HasIndex(s => s.Nombre).IsUnique();
        builder.Property(s => s.Tipo).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.Endpoint).IsRequired().HasMaxLength(500);
        builder.Property(s => s.Parametros).HasMaxLength(500);
        builder.OwnsMany(s => s.Propiedades, p =>
        {
            p.WithOwner().HasForeignKey("ServicioExternoId");
            p.Property<Guid>("Id");
            p.HasKey("Id");
            p.Property(x => x.Clave).IsRequired().HasMaxLength(60);
            p.Property(x => x.Valor).IsRequired().HasMaxLength(500);
        });
    }
}
