using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Cuenta contable de una actividad financiera de la organización (equiv. FinancialActivityAccount de Fineract).
/// Es global: no depende de ningún producto, y hay una sola cuenta por actividad.
/// </summary>
public sealed class MapeoActividadFinanciera : EntidadBase
{
    public ActividadFinanciera Actividad { get; private set; }
    public string CuentaCodigo { get; private set; } = null!;

    private MapeoActividadFinanciera() { }

    public static MapeoActividadFinanciera Crear(ActividadFinanciera actividad, string cuentaCodigo)
    {
        if (!Enum.IsDefined(actividad))
            throw new DomainException($"La actividad financiera '{actividad}' no es válida.");

        return new MapeoActividadFinanciera
        {
            Actividad = actividad,
            CuentaCodigo = NormalizarCuenta(cuentaCodigo)
        };
    }

    /// <summary>Cambia la cuenta de la actividad. Solo afecta a operaciones futuras.</summary>
    public void CambiarCuenta(string cuentaCodigo) => CuentaCodigo = NormalizarCuenta(cuentaCodigo);

    private static string NormalizarCuenta(string cuentaCodigo)
    {
        if (!CuentaContable.EsCodigoValido(cuentaCodigo))
            throw new DomainException($"La cuenta '{cuentaCodigo}' no es válida.");

        return CuentaContable.Normalizar(cuentaCodigo);
    }
}
