using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Ahorros;

internal sealed class SecuenciaCuentaFilaConfiguration : IEntityTypeConfiguration<SecuenciaCuentaFila>
{
    public void Configure(EntityTypeBuilder<SecuenciaCuentaFila> builder)
    {
        builder.HasKey(s => new { s.Tipo, s.SucursalId });
        builder.Property(s => s.Tipo).HasMaxLength(10);
    }
}
