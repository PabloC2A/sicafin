using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.TiposCompartidos;

/// <summary>
/// Ente regulador o emisor de catálogos externos oficiales (<c>reg_ente_regulador</c>;
/// SCRUM-36 / CU-D13.5).
/// </summary>
public sealed class EnteRegulador
{
    public const int LongitudMaximaTexto = 200;

    private EnteRegulador(Guid enteId, string codigo, string nombre)
    {
        EnteId = enteId;
        Codigo = codigo;
        Nombre = nombre;
    }

    public Guid EnteId { get; }

    public string Codigo { get; }

    public string Nombre { get; }

    /// <summary>Crea un ente regulador validando invariantes físicas y normalizando su código.</summary>
    public static Resultado<EnteRegulador> Crear(Guid enteId, string codigo, string nombre)
    {
        if (enteId == Guid.Empty)
        {
            return Error.Funcional("E-REG-ENTE-INVALIDO", "El identificador del ente regulador es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(codigo))
        {
            return Error.Funcional("E-REG-ENTE-CODIGO", "El código del ente regulador es obligatorio.");
        }

        var codigoNormalizado = codigo.Trim().ToUpperInvariant();
        if (codigoNormalizado.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-REG-ENTE-CODIGO", $"El código del ente regulador no puede superar {LongitudMaximaTexto} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Error.Funcional("E-REG-ENTE-NOMBRE", "El nombre del ente regulador es obligatorio.");
        }

        var nombreNormalizado = nombre.Trim();
        if (nombreNormalizado.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-REG-ENTE-NOMBRE", $"El nombre del ente regulador no puede superar {LongitudMaximaTexto} caracteres.");
        }

        return new EnteRegulador(enteId, codigoNormalizado, nombreNormalizado);
    }

    /// <summary>Reconstruye un ente regulador previamente persistido en <c>reg_ente_regulador</c>.</summary>
    public static EnteRegulador Reconstruir(Guid enteId, string codigo, string nombre) =>
        new(enteId, codigo, nombre);
}
