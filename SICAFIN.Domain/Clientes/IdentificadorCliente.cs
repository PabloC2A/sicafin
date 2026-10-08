using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Traducción de m_client_identifier (ClientIdentifier.java).
/// Un cliente puede tener varios identificadores (cédula principal + RUC,
/// pasaporte, etc.). Unicidad global por (Tipo, Numero), igual que
/// unique_identifier_key de Fineract.
/// </summary>
public sealed class IdentificadorCliente : EntidadBase
{
    public Guid ClienteId { get; private set; }
    public TipoDocumento TipoDocumento { get; private set; }
    public string Numero { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public DateOnly? FechaEmision { get; private set; }
    public DateOnly? FechaVencimiento { get; private set; }
    public EstadoIdentificador Estado { get; private set; }

    private IdentificadorCliente() { }

    internal IdentificadorCliente(
        Guid clienteId,
        TipoDocumento tipoDocumento,
        string numero,
        string? descripcion = null,
        DateOnly? fechaEmision = null,
        DateOnly? fechaVencimiento = null)
    {
        if (clienteId == Guid.Empty)
            throw new DomainException("El cliente es obligatorio.");

        ValidarDocumento(numero, tipoDocumento);

        if (fechaEmision.HasValue && fechaVencimiento.HasValue && fechaVencimiento < fechaEmision)
            throw new DomainException("El vencimiento no puede ser anterior a la emisión.");

        ClienteId = clienteId;
        TipoDocumento = tipoDocumento;
        Numero = numero.Trim();
        Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        FechaEmision = fechaEmision;
        FechaVencimiento = fechaVencimiento;
        Estado = EstadoIdentificador.Activo;
    }

    public bool EstaActivo => Estado == EstadoIdentificador.Activo;

    internal void Actualizar(TipoDocumento tipo, string numero, string? descripcion, DateOnly? emision, DateOnly? vencimiento)
    {
        ValidarDocumento(numero, tipo);
        if (emision.HasValue && vencimiento.HasValue && vencimiento < emision)
            throw new DomainException("El vencimiento no puede ser anterior a la emisión.");
        TipoDocumento = tipo; Numero = numero.Trim();
        Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        FechaEmision = emision; FechaVencimiento = vencimiento;
        ModificadoEn = DateTime.UtcNow;
    }

    internal void Desactivar()
    {
        if (Estado == EstadoIdentificador.Inactivo)
            return;

        Estado = EstadoIdentificador.Inactivo;
        ModificadoEn = DateTime.UtcNow;
    }

    internal void Reactivar()
    {
        if (Estado == EstadoIdentificador.Activo)
            return;

        Estado = EstadoIdentificador.Activo;
        ModificadoEn = DateTime.UtcNow;
    }

    internal static void ValidarDocumento(string numero, TipoDocumento tipo)
    {
        if (string.IsNullOrWhiteSpace(numero))
            throw new DomainException("El número de documento es obligatorio.");

        var n = numero.Trim();

        switch (tipo)
        {
            case TipoDocumento.Cedula:
                if (!ValidadorCedula.EsValida(n))
                    throw new DomainException("La cédula ecuatoriana no es válida.");
                break;
            case TipoDocumento.Ruc:
                if (!ValidadorCedula.EsRucValido(n))
                    throw new DomainException("El RUC no es válido.");
                break;
            case TipoDocumento.Pasaporte:
                if (n.Length < 6 || n.Length > 20)
                    throw new DomainException("El pasaporte debe tener entre 6 y 20 caracteres.");
                break;
            default:
                throw new DomainException($"Tipo de documento '{tipo}' no válido.");
        }
    }
}
