using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Dtos;

public sealed record CambioEstadoDto(
    string EstadoAnterior,
    string EstadoNuevo,
    DateTime FechaCambio,
    string UsuarioId,
    string? Motivo);

public sealed record IdentificadorDto(
    Guid Id,
    string TipoDocumento,
    string Numero,
    string? Descripcion,
    DateOnly? FechaEmision,
    DateOnly? FechaVencimiento,
    string Estado);

public sealed record DireccionClienteDto(
    Guid Id,
    string Tipo,
    string? Calle,
    string? Linea1,
    string? Linea2,
    string? Recinto,
    string Ciudad,
    string Provincia,
    string Pais,
    string? CodigoPostal,
    bool EsActiva,
    string? Observacion)
{
    public bool EsPersistida => Id != Guid.Empty;
    public bool PermiteDesactivar { get; init; } = true;
}

public sealed record FamiliarDto(
    Guid Id,
    string Nombres,
    string? Apellidos,
    string NombreCompleto,
    string Parentesco,
    string? Telefono,
    DateOnly? FechaNacimiento,
    int? Edad,
    string? Genero,
    bool EsDependiente,
    string? Ocupacion);

public sealed record ClienteDto(
    Guid Id,
    string NumeroCliente,
    string NumeroDocumento,
    string TipoDocumento,
    string Nombres,
    string Apellidos,
    string NombreCompleto,
    DateOnly? FechaNacimiento,
    string? Genero,
    string Estado,
    string? Calle,
    string? Numero,
    string? Ciudad,
    string? Provincia,
    string? Telefono,
    string? Email,
    string? Celular,
    Guid SucursalId,
    Guid? OficialId,
    DateOnly FechaIngreso,
    string? Observaciones,
    DateTime? FechaAprobacion,
    string? AprobadoPorUsuarioId,
    DateTime? FechaRechazo,
    string? RechazadoPorUsuarioId,
    string? MotivoRechazo,
    DateTime? FechaCierre,
    string? CerradoPorUsuarioId,
    string? MotivoCierre,
    IReadOnlyList<CambioEstadoDto> Historial,
    IReadOnlyList<IdentificadorDto> Identificadores,
    IReadOnlyList<DireccionClienteDto> Direcciones,
    IReadOnlyList<FamiliarDto> Familiares,
    DateTime CreadoEn)
{
    // Precondiciones de las transiciones de Cliente (fuente: el agregado de dominio).
    public bool EstaActivo => Estado == nameof(EstadoCliente.Activo);
    public bool EstaSuspendido => Estado == nameof(EstadoCliente.Suspendido);
    public bool PuedeAprobarse => Estado == nameof(EstadoCliente.Pendiente);
    public bool PuedeSuspenderse => EstaActivo;
    public bool PuedeReactivarse => EstaSuspendido;
    public bool PuedeCerrarse => EstaActivo || EstaSuspendido;
    public bool PuedeRetirarse => EstaActivo || EstaSuspendido;
}
