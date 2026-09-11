using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Clientes;

internal sealed class CargoClienteConfiguration : IEntityTypeConfiguration<CargoCliente>
{
    public void Configure(EntityTypeBuilder<CargoCliente> b)
    {
        b.HasKey(c => c.Id);
        b.Property(c => c.Nombre).IsRequired().HasMaxLength(100);
        b.Property(c => c.Monto).HasPrecision(19, 2);
        b.Property(c => c.MontoPagado).HasPrecision(19, 2);
        b.Property(c => c.MontoExonerado).HasPrecision(19, 2);
        b.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(c => c.ClienteId);
        b.OwnsMany(c => c.Abonos, a =>
        {
            a.WithOwner().HasForeignKey("CargoClienteId");
            a.Property<Guid>("Id");
            a.HasKey("Id");
            a.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
            a.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
            a.Property(x => x.Motivo).HasMaxLength(500);
            a.Property(x => x.Referencia).HasMaxLength(60);
            a.Property(x => x.Banco).HasMaxLength(100);
        });
    }
}
