using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence.Configurations.Clientes;

internal sealed class ClienteConfiguration : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> b)
    {
        b.HasKey(s => s.Id);
        b.Property(s => s.NumeroCliente).IsRequired().HasMaxLength(16);
        b.HasIndex(s => s.NumeroCliente).IsUnique();
        b.Property(s => s.NumeroDocumento).IsRequired().HasMaxLength(20);
        b.HasIndex(s => s.NumeroDocumento).IsUnique();
        b.Property(s => s.Nombres).IsRequired().HasMaxLength(100);
        b.Property(s => s.Apellidos).IsRequired().HasMaxLength(100);
        b.HasIndex(s => new { s.Apellidos, s.Nombres, s.Id });
        b.HasIndex(s => new { s.FechaIngreso, s.Estado });
        b.Property(s => s.TipoDocumento).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.Estado).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.Genero).HasConversion<string?>().HasMaxLength(20);
        b.Property(s => s.Telefono).HasMaxLength(20);
        b.Property(s => s.Email).HasMaxLength(100);
        b.Property(s => s.Celular).HasMaxLength(20);
        b.Property(s => s.Observaciones).HasMaxLength(500);
        b.Property(s => s.AprobadoPorUsuarioId).HasMaxLength(100);
        b.Property(s => s.RechazadoPorUsuarioId).HasMaxLength(100);
        b.Property(s => s.MotivoRechazo).HasMaxLength(500);
        b.Property(s => s.CerradoPorUsuarioId).HasMaxLength(100);
        b.Property(s => s.MotivoCierre).HasMaxLength(500);

        b.OwnsOne(s => s.Direccion, d =>
        {
            d.Property(x => x.Calle).HasMaxLength(200);
            d.Property(x => x.Numero).HasMaxLength(20);
            d.Property(x => x.Ciudad).HasMaxLength(100);
            d.Property(x => x.Provincia).HasMaxLength(100);
        });

        b.OwnsMany(s => s.HistorialEstados, h =>
        {
            h.WithOwner().HasForeignKey("ClienteId");
            h.Property<Guid>("Id");
            h.HasKey("Id");
            h.Property(x => x.EstadoAnterior).HasConversion<string>().HasMaxLength(20);
            h.Property(x => x.EstadoNuevo).HasConversion<string>().HasMaxLength(20);
            h.Property(x => x.UsuarioId).IsRequired().HasMaxLength(100);
            h.Property(x => x.Motivo).HasMaxLength(500);
        });

        b.HasOne<Sucursal>().WithMany().HasForeignKey(s => s.SucursalId).OnDelete(DeleteBehavior.Restrict);
    }
}
