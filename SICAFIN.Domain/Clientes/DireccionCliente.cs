using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Traducción de m_address + m_client_address (Address.java + ClientAddress.java).
/// Se colapsan ambas tablas en una sola entidad: mismos datos (calle, líneas,
/// recinto, ciudad/cantón, provincia, país, postal, lat/long, tipo, activa),
/// sin tabla puente. Regla: una sola dirección activa por tipo.
/// </summary>
public sealed class DireccionCliente : EntidadBase
{
    public Guid ClienteId { get; private set; }
    public TipoDireccion Tipo { get; private set; }
    public string? Calle { get; private set; }
    public string? Linea1 { get; private set; }
    public string? Linea2 { get; private set; }
    public string? Recinto { get; private set; }
    public string Ciudad { get; private set; } = null!;
    public string Provincia { get; private set; } = null!;
    public string Pais { get; private set; } = "Ecuador";
    public string? CodigoPostal { get; private set; }
    public decimal? Latitud { get; private set; }
    public decimal? Longitud { get; private set; }
    public bool EsActiva { get; private set; } = true;
    public string? Observacion { get; private set; }

    private DireccionCliente() { }

    public DireccionCliente(
        Guid clienteId,
        TipoDireccion tipo,
        string ciudad,
        string provincia,
        string? calle = null,
        string? linea1 = null,
        string? linea2 = null,
        string? recinto = null,
        string? pais = null,
        string? codigoPostal = null,
        decimal? latitud = null,
        decimal? longitud = null,
        string? observacion = null)
    {
        if (clienteId == Guid.Empty)
            throw new DomainException("El cliente es obligatorio.");
        if (string.IsNullOrWhiteSpace(ciudad))
            throw new DomainException("La ciudad/cantón es obligatoria.");
        if (string.IsNullOrWhiteSpace(provincia))
            throw new DomainException("La provincia es obligatoria.");

        ClienteId = clienteId;
        Tipo = tipo;
        Ciudad = ciudad.Trim();
        Provincia = provincia.Trim();
        Calle = string.IsNullOrWhiteSpace(calle) ? null : calle.Trim();
        Linea1 = string.IsNullOrWhiteSpace(linea1) ? null : linea1.Trim();
        Linea2 = string.IsNullOrWhiteSpace(linea2) ? null : linea2.Trim();
        Recinto = string.IsNullOrWhiteSpace(recinto) ? null : recinto.Trim();
        if (!string.IsNullOrWhiteSpace(pais))
            Pais = pais.Trim();
        CodigoPostal = string.IsNullOrWhiteSpace(codigoPostal) ? null : codigoPostal.Trim();
        Latitud = latitud;
        Longitud = longitud;
        Observacion = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();
        EsActiva = true;
    }

    internal void Actualizar(TipoDireccion tipo, string ciudad, string provincia, string? calle, string? recinto, string? pais, string? postal, string? observacion, string? numero = null, bool actualizarNumero = false)
    {
        if (string.IsNullOrWhiteSpace(ciudad) || string.IsNullOrWhiteSpace(provincia))
            throw new DomainException("Ciudad y provincia son obligatorias.");
        if (actualizarNumero) Linea1 = numero;
        Tipo = tipo; Ciudad = ciudad.Trim(); Provincia = provincia.Trim();
        Calle = string.IsNullOrWhiteSpace(calle) ? null : calle.Trim();
        Recinto = string.IsNullOrWhiteSpace(recinto) ? null : recinto.Trim();
        Pais = string.IsNullOrWhiteSpace(pais) ? "Ecuador" : pais.Trim();
        CodigoPostal = string.IsNullOrWhiteSpace(postal) ? null : postal.Trim();
        Observacion = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();
        ModificadoEn = DateTime.UtcNow;
    }

    public void Desactivar()
    {
        EsActiva = false;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Reactivar()
    {
        EsActiva = true;
        ModificadoEn = DateTime.UtcNow;
    }

    public override string ToString()
    {
        List<string> partes = [];
        if (!string.IsNullOrWhiteSpace(Calle)) partes.Add(Calle);
        if (!string.IsNullOrWhiteSpace(Linea1)) partes.Add(Linea1);
        if (!string.IsNullOrWhiteSpace(Recinto)) partes.Add(Recinto);
        partes.Add(Ciudad);
        partes.Add(Provincia);
        return string.Join(", ", partes);
    }
}
