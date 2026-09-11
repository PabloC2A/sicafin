using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Clientes;

internal sealed class DireccionClienteConfiguration : IEntityTypeConfiguration<DireccionCliente>
{
    public void Configure(EntityTypeBuilder<DireccionCliente> b)
    {
        b.HasKey(d => d.Id);
        b.Property(d => d.Tipo).HasConversion<string>().HasMaxLength(20);
        b.Property(d => d.Calle).HasMaxLength(200);
        b.Property(d => d.Linea1).HasMaxLength(200);
        b.Property(d => d.Linea2).HasMaxLength(200);
        b.Property(d => d.Recinto).HasMaxLength(100);
        b.Property(d => d.Ciudad).IsRequired().HasMaxLength(100);
        b.Property(d => d.Provincia).IsRequired().HasMaxLength(100);
        b.Property(d => d.Pais).HasMaxLength(60);
        b.Property(d => d.CodigoPostal).HasMaxLength(20);
        b.Property(d => d.Observacion).HasMaxLength(500);
        b.HasIndex(d => d.ClienteId);
        b.HasOne<Cliente>().WithMany(c => c.Direcciones).HasForeignKey(d => d.ClienteId).OnDelete(DeleteBehavior.Cascade);
    }
}
