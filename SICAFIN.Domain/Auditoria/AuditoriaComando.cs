using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Auditoria;

/// <summary>
/// Libro de auditoría (equiv. m_portfolio_command_source de Fineract, simplificado
/// para caja de una sola instalación): quién hizo qué, con qué trama, desde dónde
/// y si resultó o falló. Solo-insert, sin edición.
/// </summary>
public sealed class AuditoriaComando : EntidadBase
{
    public string UsuarioId { get; private set; } = null!;
    public string Accion { get; private set; } = null!;
    public string Entidad { get; private set; } = null!;
    public string? EntidadId { get; private set; }
    public string? Trama { get; private set; }
    public string? AgenciaCodigo { get; private set; }
    public DateOnly FechaOperativa { get; private set; }
    public bool Exitoso { get; private set; }
    public string? Error { get; private set; }

    private AuditoriaComando() { }

    public static AuditoriaComando Registrar(
        string usuarioId,
        string accion,
        string entidad,
        DateOnly fechaOperativa,
        bool exitoso,
        string? entidadId = null,
        string? trama = null,
        string? agenciaCodigo = null,
        string? error = null)
    {
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario de auditoría es obligatorio.");
        if (string.IsNullOrWhiteSpace(accion))
            throw new DomainException("La acción auditada es obligatoria.");
        if (string.IsNullOrWhiteSpace(entidad))
            throw new DomainException("La entidad auditada es obligatoria.");
        if (!exitoso && string.IsNullOrWhiteSpace(error))
            throw new DomainException("El fallo auditado exige el error.");
        if (exitoso && !string.IsNullOrWhiteSpace(error))
            throw new DomainException("El éxito auditado no lleva error.");

        return new AuditoriaComando
        {
            UsuarioId = usuarioId.Trim(),
            Accion = accion.Trim(),
            Entidad = entidad.Trim(),
            FechaOperativa = fechaOperativa,
            Exitoso = exitoso,
            EntidadId = string.IsNullOrWhiteSpace(entidadId) ? null : entidadId.Trim(),
            Trama = string.IsNullOrWhiteSpace(trama) ? null : trama.Trim(),
            AgenciaCodigo = string.IsNullOrWhiteSpace(agenciaCodigo) ? null : agenciaCodigo.Trim().ToUpperInvariant(),
            Error = string.IsNullOrWhiteSpace(error) ? null : error.Trim()
        };
    }
}
