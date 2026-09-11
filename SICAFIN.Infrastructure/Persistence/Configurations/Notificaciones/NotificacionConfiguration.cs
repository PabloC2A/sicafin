using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Notificaciones;

internal sealed class NotificacionConfiguration : IEntityTypeConfiguration<Notificacion>
{
    public void Configure(EntityTypeBuilder<Notificacion> builder)
    {
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Mensaje).IsRequired().HasMaxLength(500);
        builder.Property(n => n.Tipo).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(n => new { n.SucursalId, n.Leida });
        builder.HasIndex(n => n.Fecha);
    }
}
