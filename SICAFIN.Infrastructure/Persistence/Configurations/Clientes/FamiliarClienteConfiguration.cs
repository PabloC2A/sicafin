using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Clientes;

internal sealed class FamiliarClienteConfiguration : IEntityTypeConfiguration<FamiliarCliente>
{
    public void Configure(EntityTypeBuilder<FamiliarCliente> b)
    {
        b.HasKey(f => f.Id);
        b.Property(f => f.Nombres).IsRequired().HasMaxLength(100);
        b.Property(f => f.Apellidos).HasMaxLength(100);
        b.Property(f => f.Parentesco).HasConversion<string>().HasMaxLength(30);
        b.Property(f => f.Telefono).HasMaxLength(20);
        b.Property(f => f.Genero).HasConversion<string?>().HasMaxLength(20);
        b.Property(f => f.Ocupacion).HasMaxLength(100);
        b.Property(f => f.Observacion).HasMaxLength(500);
        b.HasIndex(f => f.ClienteId);
        b.HasOne<Cliente>().WithMany(c => c.Familiares).HasForeignKey(f => f.ClienteId).OnDelete(DeleteBehavior.Cascade);
    }
}
