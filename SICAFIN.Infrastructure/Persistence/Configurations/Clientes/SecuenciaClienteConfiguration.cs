using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Clientes;

internal sealed class SecuenciaClienteConfiguration : IEntityTypeConfiguration<SecuenciaCliente>
{
    public void Configure(EntityTypeBuilder<SecuenciaCliente> b)
    {
        b.HasKey(s => s.SucursalId);
    }
}
