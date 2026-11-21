using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Seguridad;

internal sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Codigo).IsRequired().HasMaxLength(30);
        builder.HasIndex(u => u.Codigo).IsUnique();
        builder.Property(u => u.Nombres).IsRequired().HasMaxLength(100);
        builder.Property(u => u.HashClave).IsRequired();
        builder.Property(u => u.Salt).IsRequired();
        builder.Property(u => u.IntentosFallidos).IsConcurrencyToken();
        builder.Property(u => u.RevisionSeguridad).HasDefaultValue(Guid.Empty).IsConcurrencyToken();
        builder.HasOne<Rol>().WithMany().HasForeignKey(u => u.RolId).OnDelete(DeleteBehavior.Restrict);
    }
}
