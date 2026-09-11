using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Auditoria;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Auditoria;

internal sealed class AuditoriaComandoConfiguration : IEntityTypeConfiguration<AuditoriaComando>
{
    public void Configure(EntityTypeBuilder<AuditoriaComando> builder)
    {
        builder.HasKey(a => a.Id);
        builder.Property(a => a.UsuarioId).IsRequired().HasMaxLength(100);
        builder.Property(a => a.Accion).IsRequired().HasMaxLength(100);
        builder.Property(a => a.Entidad).IsRequired().HasMaxLength(100);
        builder.Property(a => a.EntidadId).HasMaxLength(60);
        builder.Property(a => a.Trama).HasMaxLength(2000);
        builder.Property(a => a.AgenciaCodigo).HasMaxLength(10);
        builder.Property(a => a.Error).HasMaxLength(500);
        builder.HasIndex(a => new { a.FechaOperativa, a.Entidad });
        builder.HasIndex(a => a.UsuarioId);
    }
}
