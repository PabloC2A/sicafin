using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Contabilidad;

/// <summary>Reglas de las cuentas del catálogo contable institucional.</summary>
public static class CuentaContable
{
    /// <summary>Valida si una cuenta puede recibir movimientos según su jerarquía y el catálogo.</summary>
    public static Resultado ValidarMovimiento(string? codigo, bool tieneSubcuentas)
        => ValidarCodigoYMovimiento(codigo, movimiento: true, tieneSubcuentas);

    /// <summary>Valida el código y, cuando corresponde, la admisión de movimientos.</summary>
    public static Resultado ValidarCodigoYMovimiento(string? codigo, bool movimiento, bool tieneSubcuentas)
    {
        if (string.IsNullOrWhiteSpace(codigo) || codigo.Length > 200 ||
            codigo[0] is < '1' or > '9' || codigo.Any(static caracter => caracter != '.' && !char.IsAsciiDigit(caracter)))
        {
            return Error.Funcional("E-CON-CODIGO", "Ingrese un código contable válido.");
        }

        var codigoCanonico = codigo.Replace(".", string.Empty, StringComparison.Ordinal);
        if (codigoCanonico.StartsWith("2302", StringComparison.Ordinal) ||
            codigoCanonico.StartsWith("2303", StringComparison.Ordinal) ||
            codigoCanonico.StartsWith("2304", StringComparison.Ordinal))
        {
            return Error.Funcional("E-CON-010", "La caja solo realiza cobros y pagos por obligaciones propias.");
        }

        if (codigoCanonico.StartsWith("2690", StringComparison.Ordinal) ||
            codigoCanonico.StartsWith("2990", StringComparison.Ordinal) ||
            codigoCanonico.StartsWith("2903", StringComparison.Ordinal))
        {
            return Error.Funcional("E-CON-010", "La caja no habilita cuentas de fondos de terceros o en administración.");
        }

        if (codigoCanonico.StartsWith("1401", StringComparison.Ordinal) ||
            codigoCanonico.StartsWith("1403", StringComparison.Ordinal) ||
            codigoCanonico.StartsWith("210110", StringComparison.Ordinal) ||
            codigoCanonico.StartsWith("2102", StringComparison.Ordinal) ||
            codigoCanonico.StartsWith("2103", StringComparison.Ordinal) ||
            codigoCanonico.StartsWith("3101", StringComparison.Ordinal) ||
            codigoCanonico.StartsWith("3103", StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-CON-010",
                "Cuenta prohibida para cajas comunales y de ahorro por disposición regulatoria (JPRF-F-2025-0154 Art. 316).");
        }

        if (codigoCanonico[0] == '6' && !codigoCanonico.StartsWith("6404", StringComparison.Ordinal))
        {
            return Error.Funcional("E-CON-010", "La caja solo puede activar la cuenta de control 6404 del grupo 6.");
        }

        if (!movimiento)
        {
            return Resultado.Exito();
        }

        return tieneSubcuentas
            ? Error.Funcional("E-CON-012", "Una cuenta con subcuentas no acepta movimientos. Seleccione una cuenta hoja.")
            : Resultado.Exito();
    }
}
