using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RegulacionYLimites;

/// <summary>
/// Nivel de la jerarquía normativa aplicable a la prelación jurídica de la caja
/// (<c>reg_jerarquia_normativa</c>; SCRUM-36 Flujo 1a / CA-2).
/// </summary>
public sealed class JerarquiaNormativa
{
    public const int LongitudMaximaNombre = 200;
    public const int LongitudMaximaEjemplo = 2000;

    private JerarquiaNormativa(int nivel, string nombre, string ejemplo)
    {
        Nivel = nivel;
        Nombre = nombre;
        Ejemplo = ejemplo;
    }

    public int Nivel { get; }

    public string Nombre { get; }

    public string Ejemplo { get; }

    /// <summary>Crea un nivel de jerarquía normativa validando rango y longitud de campos.</summary>
    public static Resultado<JerarquiaNormativa> Crear(int nivel, string nombre, string ejemplo)
    {
        if (nivel < 0)
        {
            return Error.Funcional("E-REG-JERARQUIA-NIVEL", "El nivel de jerarquía normativa debe ser mayor o igual a cero.");
        }

        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Error.Funcional("E-REG-JERARQUIA-NOMBRE", "El nombre del nivel de jerarquía normativa es obligatorio.");
        }

        var nombreLimpio = nombre.Trim();
        if (nombreLimpio.Length > LongitudMaximaNombre)
        {
            return Error.Funcional("E-REG-JERARQUIA-NOMBRE", $"El nombre no puede superar {LongitudMaximaNombre} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(ejemplo))
        {
            return Error.Funcional("E-REG-JERARQUIA-EJEMPLO", "El ejemplo del nivel normativo es obligatorio.");
        }

        var ejemploLimpio = ejemplo.Trim();
        if (ejemploLimpio.Length > LongitudMaximaEjemplo)
        {
            return Error.Funcional("E-REG-JERARQUIA-EJEMPLO", $"El ejemplo no puede superar {LongitudMaximaEjemplo} caracteres.");
        }

        return new JerarquiaNormativa(nivel, nombreLimpio, ejemploLimpio);
    }

    /// <summary>Reconstruye un nivel de jerarquía normativa desde <c>reg_jerarquia_normativa</c>.</summary>
    public static JerarquiaNormativa Reconstruir(int nivel, string nombre, string ejemplo) =>
        new(nivel, nombre, ejemplo);
}
