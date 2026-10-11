using System.Globalization;
using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

public sealed class CuentaContable : EntidadBase
{
    public string Codigo { get; private set; } = null!;
    public string Nombre { get; private set; } = null!;
    public TipoCuenta Tipo { get; private set; }
    public int Nivel { get; private set; }
    public bool Posteable { get; private set; }
    public string? Descripcion { get; private set; }
    public bool Activa { get; private set; }

    /// <summary>
    /// ¿Admite asientos manuales? (<c>manualEntriesAllowed</c> de Fineract). Se apaga en las cuentas que mueve una
    /// operación (control de ahorros, fondos de caja) para que un asiento a mano no deje el libro distinto de las
    /// libretas. Solo la consulta el asiento manual: los que genera una operación no pasan por aquí.
    /// </summary>
    public bool PermiteAsientoManual { get; private set; } = true;

    private CuentaContable() { }

    public static CuentaContable Crear(
        string codigo, string nombre, bool posteable, string? descripcion = null, bool permiteAsientoManual = true)
    {
        if (!EsCodigoValido(codigo))
            throw new DomainException(
                "El código debe ser numérico punteado SEPS (ej: 2.1.01.35.05), segmentos de 1 a 3 dígitos, tipo 1 a 7.");

        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre de la cuenta es obligatorio.");

        codigo = Normalizar(codigo);
        var segmentos = codigo.Split('.');

        return new CuentaContable
        {
            Codigo = codigo,
            Nombre = nombre.Trim(),
            Tipo = (TipoCuenta)int.Parse(segmentos[0], CultureInfo.InvariantCulture),
            Nivel = segmentos.Length,
            Posteable = posteable,
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            Activa = true,
            PermiteAsientoManual = permiteAsientoManual
        };
    }

    public static string Normalizar(string codigo) => codigo.Trim().TrimEnd('.');

    public static bool EsCodigoValido(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return false;

        var segmentos = Normalizar(codigo).Split('.');
        if (segmentos.Length is < 1 or > 6)
            return false;

        foreach (var s in segmentos)
        {
            if (s.Length is < 1 or > 3 || !s.All(char.IsDigit))
                return false;
        }

        return int.Parse(segmentos[0], CultureInfo.InvariantCulture) is >= 1 and <= 7;
    }

    public string CodigoPadre()
    {
        var i = Codigo.LastIndexOf('.');
        return i < 0 ? string.Empty : Codigo[..i];
    }

    public void ActualizarNombre(string nombre, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre de la cuenta es obligatorio.");

        Nombre = nombre.Trim();
        if (descripcion is not null)
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        ModificadoEn = DateTime.UtcNow;
    }

    public void PermitirAsientoManual(bool permite)
    {
        PermiteAsientoManual = permite;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Desactiva la cuenta (<c>disabled</c> de Fineract). Con movimientos también se puede: la historia queda y solo
    /// se deja de asentar. Que no esté asignada a un mapeo lo comprueba quien la desactiva.
    /// </summary>
    public void Desactivar()
    {
        Activa = false;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Reactivar()
    {
        Activa = true;
        ModificadoEn = DateTime.UtcNow;
    }
}
