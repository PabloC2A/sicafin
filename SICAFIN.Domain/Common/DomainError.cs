namespace SICAFIN.Domain.Common;

public sealed record DomainError(string Codigo, string Mensaje)
{
    public static DomainError NotFound(string entidad, object id)
        => new("NOT_FOUND", $"{entidad} con id '{id}' no encontrado.");

    public static DomainError Invalid(string mensaje)
        => new("INVALID", mensaje);

    public static DomainError Conflict(string mensaje)
        => new("CONFLICT", mensaje);

    public static DomainError BusinessRule(string mensaje)
        => new("BUSINESS_RULE", mensaje);

    public static DomainError Forbidden(string mensaje)
        => new("FORBIDDEN", mensaje);
}
