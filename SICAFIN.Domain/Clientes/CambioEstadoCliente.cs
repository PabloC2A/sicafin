using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Registra cada cambio de estado de un cliente para auditoría completa.
/// </summary>
public sealed class CambioEstadoCliente : ValueObject
{
    public EstadoCliente EstadoAnterior { get; private init; }
    public EstadoCliente EstadoNuevo { get; private init; }
    public DateTime FechaCambio { get; private init; }
    public string UsuarioId { get; private init; } = null!;
    public string? Motivo { get; private init; }

    public CambioEstadoCliente(
        EstadoCliente estadoAnterior,
        EstadoCliente estadoNuevo,
        string usuarioId,
        string? motivo = null)
    {
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El ID del usuario es obligatorio.");

        EstadoAnterior = estadoAnterior;
        EstadoNuevo = estadoNuevo;
        UsuarioId = usuarioId;
        Motivo = motivo?.Trim();
        FechaCambio = DateTime.UtcNow;
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return EstadoAnterior;
        yield return EstadoNuevo;
        yield return FechaCambio;
        yield return UsuarioId;
        yield return Motivo;
    }

    public override string ToString()
    {
        return $"{EstadoAnterior} → {EstadoNuevo} por {UsuarioId} el {FechaCambio:yyyy-MM-dd HH:mm:ss}";
    }
}
