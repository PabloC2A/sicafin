using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Caja;

/// <summary>
/// La ventanilla física:
/// el cajón de dinero donde el cajero recibe y entrega efectivo.
/// Sin vigencia no opera: la apertura de turno exige fecha dentro del rango.
/// </summary>
public sealed class Caja : AgregadoRaiz
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public Guid SucursalId { get; private set; }
    public bool Activa { get; private set; } = true;
    public DateOnly? VigenteDesde { get; private set; }
    public DateOnly? VigenteHasta { get; private set; }

    private Caja() { }

    public static Caja Crear(
        string nombre,
        Guid sucursalId,
        string? descripcion = null,
        DateOnly? vigenteDesde = null,
        DateOnly? vigenteHasta = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre de la caja es obligatorio.");
        if (sucursalId == Guid.Empty)
            throw new DomainException("La sucursal es obligatoria.");

        var caja = new Caja
        {
            Nombre = nombre.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            SucursalId = sucursalId,
            Activa = true
        };
        caja.DefinirVigencia(vigenteDesde, vigenteHasta);

        caja.AgregarEvento(new Eventos.CajaCreada(caja.Id, caja.Nombre, caja.SucursalId));
        return caja;
    }

    public void Desactivar(string? motivo = null)
    {
        if (!Activa)
            return;

        Activa = false;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CajaDesactivada(Id, Nombre, motivo?.Trim()));
    }

    public void Reactivar()
    {
        if (Activa)
            return;

        Activa = true;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.CajaReactivada(Id, Nombre));
    }

    private void DefinirVigencia(DateOnly? desde, DateOnly? hasta)
    {
        if (desde.HasValue && hasta.HasValue && hasta.Value < desde.Value)
            throw new DomainException("El fin de vigencia no puede ser anterior al inicio.");

        VigenteDesde = desde;
        VigenteHasta = hasta;
        ModificadoEn = DateTime.UtcNow;
    }

    public bool EstaVigenteEn(DateOnly fecha)
    {
        if (VigenteDesde.HasValue && fecha < VigenteDesde.Value)
            return false;
        if (VigenteHasta.HasValue && fecha > VigenteHasta.Value)
            return false;
        return true;
    }
}
