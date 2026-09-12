using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Catalogos;

internal sealed class PersonalConfiguration : IEntityTypeConfiguration<Personal>
{
    public void Configure(EntityTypeBuilder<Personal> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Nombres).IsRequired().HasMaxLength(100);
        builder.Property(p => p.Apellidos).IsRequired().HasMaxLength(100);
        builder.Property(p => p.Cedula).IsRequired().HasMaxLength(20);
        builder.HasIndex(p => p.Cedula).IsUnique();
        builder.Property(p => p.Celular).IsRequired().HasMaxLength(20);
        builder.HasIndex(p => p.Celular).IsUnique();
        builder.Property(p => p.Email).HasMaxLength(100);
        builder.Property(p => p.Puesto).HasMaxLength(100);
        builder.HasIndex(p => p.SucursalId);
        builder.HasOne<Sucursal>().WithMany().HasForeignKey(p => p.SucursalId).OnDelete(DeleteBehavior.Restrict);
    }
}
