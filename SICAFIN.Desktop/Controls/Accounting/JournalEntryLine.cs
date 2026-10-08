using System.Globalization;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Desktop.Presentation.Validation;

namespace SICAFIN.Desktop.Controls.Accounting;

/// <summary>Partida editable: conserva texto inválido sin enviarlo como importe anterior.</summary>
public sealed partial class JournalEntryLine : ValidatedObject
{
    [ObservableProperty] private int _numero;
    [ObservableProperty] private string _accountCode = string.Empty;
    [ObservableProperty] private string _accountName = string.Empty;
    [ObservableProperty] private decimal? _debit;
    [ObservableProperty] private decimal? _credit;
    [ObservableProperty] private string _debitText = string.Empty;
    [ObservableProperty] private string _creditText = string.Empty;
    private bool _actualizandoDesdeTexto;

    public string MontoPlaceholder { get; } = 0m.ToString("N2", CultureInfo.CurrentCulture);
    public string? ErrorLinea => string.IsNullOrWhiteSpace(AccountCode) && ((Debit ?? 0m) != 0m || (Credit ?? 0m) != 0m)
        ? "Complete el código de esta línea."
        : (Debit ?? 0m) > 0m && (Credit ?? 0m) > 0m ? "Use solo debe o solo haber en esta línea." : null;
    public bool TieneErrorLinea => ErrorLinea is not null;

    partial void OnAccountCodeChanged(string value) => NotificarErrorLinea();
    partial void OnDebitChanged(decimal? value)
    {
        if (!_actualizandoDesdeTexto) DebitText = Formatear(value);
        NotificarErrorLinea();
    }
    partial void OnCreditChanged(decimal? value)
    {
        if (!_actualizandoDesdeTexto) CreditText = Formatear(value);
        NotificarErrorLinea();
    }
    partial void OnDebitTextChanged(string value) => ActualizarImporte(value, nameof(DebitText), importe => Debit = importe);
    partial void OnCreditTextChanged(string value) => ActualizarImporte(value, nameof(CreditText), importe => Credit = importe);

    private static string Formatear(decimal? importe) => importe?.ToString("0.00##########################", CultureInfo.CurrentCulture) ?? string.Empty;

    private void ActualizarImporte(string texto, string propiedad, Action<decimal?> asignar)
    {
        decimal? importe = null;
        if (!string.IsNullOrWhiteSpace(texto))
        {
            if (!decimal.TryParse(texto, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor)
                || !TieneAgrupacionCorrecta(texto, valor))
            {
                AsignarError(propiedad, "Escriba un importe numérico válido.");
                _actualizandoDesdeTexto = true;
                try { asignar(null); }
                finally { _actualizandoDesdeTexto = false; }
                return;
            }
            importe = valor;
        }
        AsignarError(propiedad, importe < 0m ? "Use un importe no negativo."
            : importe is { } monto && Math.Round(monto, 2) != monto ? "Use máximo dos decimales." : null);
        _actualizandoDesdeTexto = true;
        try { asignar(importe); }
        finally { _actualizandoDesdeTexto = false; }
    }

    private static bool TieneAgrupacionCorrecta(string texto, decimal valor)
    {
        var formato = CultureInfo.CurrentCulture.NumberFormat;
        var entero = texto.Trim().Trim('+', '-').Trim().Split(formato.NumberDecimalSeparator)[0];
        // Evita interpretar un separador decimal ajeno como miles mal agrupados.
        return string.IsNullOrEmpty(formato.NumberGroupSeparator) || !entero.Contains(formato.NumberGroupSeparator, StringComparison.Ordinal)
            || entero == decimal.Truncate(Math.Abs(valor)).ToString("N0", CultureInfo.CurrentCulture);
    }

    protected override void AlCambiarError(string propiedad) => NotificarErrorLinea();

    private void NotificarErrorLinea()
    {
        OnPropertyChanged(nameof(ErrorLinea));
        OnPropertyChanged(nameof(TieneErrorLinea));
    }
}
