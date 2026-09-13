using FluentValidation.Resources;

namespace SICAFIN.Application.Common.Validaciones;

/// <summary>
/// Gestor centralizado de localización de mensajes de FluentValidation para SICAFIN.
/// Sobrescribe los mensajes predeterminados en español e inglés sin dependencias externas.
/// </summary>
public sealed class SicafinLanguageManager : LanguageManager
{
    public SicafinLanguageManager()
    {
        // Español base y regional (es-EC)
        AddTranslation("es", "NotNullValidator", "El campo '{PropertyName}' es obligatorio.");
        AddTranslation("es", "NotEmptyValidator", "El campo '{PropertyName}' no puede estar vacío.");
        AddTranslation("es", "PrecisionScaleValidator", "'{PropertyName}' no debe exceder {ExpectedPrecision} dígitos en total, de los cuales máximo {ExpectedScale} pueden ser decimales.");
        AddTranslation("es", "InclusiveBetweenValidator", "'{PropertyName}' debe encontrarse entre {From} y {To}.");
        AddTranslation("es", "ExclusiveBetweenValidator", "'{PropertyName}' debe encontrarse estrictamente entre {From} y {To}.");
        AddTranslation("es", "GreaterThanValidator", "'{PropertyName}' debe ser estrictamente mayor que {ComparisonValue}.");
        AddTranslation("es", "GreaterThanOrEqualValidator", "'{PropertyName}' debe ser mayor o igual a {ComparisonValue}.");
        AddTranslation("es", "LessThanValidator", "'{PropertyName}' debe ser estrictamente menor que {ComparisonValue}.");
        AddTranslation("es", "LessThanOrEqualValidator", "'{PropertyName}' debe ser menor o igual a {ComparisonValue}.");
        AddTranslation("es", "LengthValidator", "'{PropertyName}' debe tener entre {MinLength} y {MaxLength} caracteres.");
        AddTranslation("es", "MaximumLengthValidator", "'{PropertyName}' no puede exceder {MaxLength} caracteres.");
        AddTranslation("es", "MinimumLengthValidator", "'{PropertyName}' debe contener al menos {MinLength} caracteres.");
        AddTranslation("es", "EmailValidator", "'{PropertyName}' no contiene un formato de correo electrónico válido.");
        AddTranslation("es", "EnumValidator", "'{PropertyName}' tiene un rango de valores no admitido.");

        AddTranslation("es-EC", "NotNullValidator", "El campo '{PropertyName}' es obligatorio.");
        AddTranslation("es-EC", "NotEmptyValidator", "El campo '{PropertyName}' no puede estar vacío.");
        AddTranslation("es-EC", "PrecisionScaleValidator", "'{PropertyName}' no debe exceder {ExpectedPrecision} dígitos en total, de los cuales máximo {ExpectedScale} pueden ser decimales.");
        AddTranslation("es-EC", "InclusiveBetweenValidator", "'{PropertyName}' debe encontrarse entre {From} y {To}.");
        AddTranslation("es-EC", "GreaterThanValidator", "'{PropertyName}' debe ser estrictamente mayor que {ComparisonValue}.");
        AddTranslation("es-EC", "GreaterThanOrEqualValidator", "'{PropertyName}' debe ser mayor o igual a {ComparisonValue}.");
        AddTranslation("es-EC", "EmailValidator", "'{PropertyName}' no contiene un formato de correo electrónico válido.");
        AddTranslation("es-EC", "EnumValidator", "'{PropertyName}' tiene un rango de valores no admitido.");

        // Inglés
        AddTranslation("en", "NotNullValidator", "'{PropertyName}' is required.");
        AddTranslation("en", "NotEmptyValidator", "'{PropertyName}' must not be empty.");
        AddTranslation("en-US", "NotNullValidator", "'{PropertyName}' is required.");
        AddTranslation("en-US", "NotEmptyValidator", "'{PropertyName}' must not be empty.");
    }
}
