using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Clientes;

internal sealed class IdentificadorClienteConfiguration : IEntityTypeConfiguration<IdentificadorCliente>
{
    public void Configure(EntityTypeBuilder<IdentificadorCliente> b)
    {
        b.HasKey(i => i.Id);
        b.Property(i => i.Numero).IsRequired().HasMaxLength(30);
        b.Property(i => i.Descripcion).HasMaxLength(500);
        b.Property(i => i.TipoDocumento).HasConversion<string>().HasMaxLength(20);
        b.Property(i => i.Estado).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(i => new { i.TipoDocumento, i.Numero }).IsUnique();
        b.HasIndex(i => i.ClienteId);
        b.HasOne<Cliente>().WithMany(c => c.Identificadores).HasForeignKey(i => i.ClienteId).OnDelete(DeleteBehavior.Cascade);
    }
}
