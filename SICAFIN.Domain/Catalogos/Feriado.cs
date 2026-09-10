using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción mínima de m_holiday (Holiday): rango de fechas no laborables.
/// Sin offices M2M (mono-oficina), sin batch processed, sin status complejo:
/// Activo = vigente. Si TrasladaVencimientoA tiene valor, los vencimientos
/// que caigan dentro del rango se mueven a esa fecha (lo usará Créditos).
/// </summary>
public sealed class Feriado : EntidadBase
{
    public string Nombre { get; private set; } = null!;
    public DateOnly Desde { get; private set; }
    public DateOnly Hasta { get; private set; }
    public DateOnly? TrasladaVencimientoA { get; private set; }
    public string? Descripcion { get; private set; }
    public bool Activo { get; private set; } = true;

    private Feriado() { }

    public static Feriado Crear(
        string nombre,
        DateOnly desde,
        DateOnly hasta,
        DateOnly? trasladaVencimientoA = null,
        string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del feriado es obligatorio.");
        if (hasta < desde)
            throw new DomainException("La fecha fin no puede ser anterior al inicio.");
        if (trasladaVencimientoA.HasValue && trasladaVencimientoA.Value <= hasta)
            throw new DomainException("El traslado de vencimientos debe ser posterior al fin del feriado.");

        return new Feriado
        {
            Nombre = nombre.Trim(),
            Desde = desde,
            Hasta = hasta,
            TrasladaVencimientoA = trasladaVencimientoA,
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            Activo = true
        };
    }

    public bool Contiene(DateOnly fecha) => Activo && fecha >= Desde && fecha <= Hasta;

    public void Desactivar()
    {
        Activo = false;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Reactivar()
    {
        Activo = true;
        ModificadoEn = DateTime.UtcNow;
    }
}
