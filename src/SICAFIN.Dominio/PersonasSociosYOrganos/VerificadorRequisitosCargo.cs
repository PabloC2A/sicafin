using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>Validaciones de los requisitos de un dignatario.</summary>
public sealed class VerificadorRequisitosCargo
{
    /// <summary>Exige una observación cuando se registra que un requisito no se cumple.</summary>
    public static Resultado ValidarObservacion(bool cumple, string? observacion) =>
        !cumple && string.IsNullOrWhiteSpace(observacion)
            ? Resultado.Fallo(Error.Funcional("E-GOB-OBSERVACION", "Ingrese una observación cuando el requisito no se cumple."))
            : Resultado.Exito();
}
