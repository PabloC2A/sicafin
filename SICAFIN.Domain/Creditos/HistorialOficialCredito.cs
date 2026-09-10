using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Trazabilidad de cartera por oficial (equiv. LoanOfficerAssignmentHistory):
/// quién tenía el crédito, quién lo toma, por qué y quién lo movió.
/// Solo-insert, la foto vigente vive en Credito.OficialId.
/// </summary>
public sealed class HistorialOficialCredito : EntidadBase
{
    public Guid CreditoId { get; private set; }
    public Guid? OficialAnteriorId { get; private set; }
    public Guid? OficialNuevoId { get; private set; }
    public DateOnly Fecha { get; private set; }
    public string Motivo { get; private set; } = null!;

    private HistorialOficialCredito() { }

    public static HistorialOficialCredito Crear(
        Guid creditoId, Guid? anteriorId, Guid? nuevoId, DateOnly fecha, string motivo, string usuarioId)
    {
        if (creditoId == Guid.Empty)
            throw new DomainException("El crédito es obligatorio.");
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("El motivo es obligatorio.");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");
        if (anteriorId == nuevoId)
            throw new DomainException("El oficial no cambia.");

        return new HistorialOficialCredito
        {
            CreditoId = creditoId,
            OficialAnteriorId = anteriorId == Guid.Empty ? null : anteriorId,
            OficialNuevoId = nuevoId == Guid.Empty ? null : nuevoId,
            Fecha = fecha,
            Motivo = motivo.Trim(),
            CreadoPor = usuarioId.Trim()
        };
    }
}
