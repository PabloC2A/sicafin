using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.ContabilidadYNomina;

/// <summary>Datos de una versión de un concepto de nómina.</summary>
public sealed record ConceptoNomina(
    string Codigo, string Nombre, string Tipo, string Calculo, long? Porcentaje,
    Guid CuentaDebeId, Guid CuentaHaberId, Guid? ArticuloId, DateOnly VigenteDesde)
{
    /// <summary>Valida la base de cálculo y las cuentas de la versión.</summary>
    public Resultado Validar()
    {
        if (string.IsNullOrWhiteSpace(Codigo) || Codigo.Length > 200 ||
            string.IsNullOrWhiteSpace(Nombre) || Nombre.Length > 200 ||
            Tipo is not ("INGRESO" or "DESCUENTO" or "APORTE_PATRONAL" or "PROVISION") ||
            Calculo is not ("FIJO" or "PORCENTAJE" or "MANUAL") ||
            (Calculo == "PORCENTAJE") != Porcentaje.HasValue ||
            Porcentaje is < -999_999_999 or > 999_999_999 ||
            CuentaDebeId == Guid.Empty || CuentaHaberId == Guid.Empty || CuentaDebeId == CuentaHaberId)
        {
            return Error.Funcional("E-CON-NOMINA", "Revise el concepto de nómina, su forma de cálculo y las cuentas contables.");
        }

        return Resultado.Exito();
    }
}
