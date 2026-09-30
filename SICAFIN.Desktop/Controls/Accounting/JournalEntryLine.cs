using CommunityToolkit.Mvvm.ComponentModel;

namespace SICAFIN.Desktop.Controls.Accounting;

/// <summary>
/// Línea editable de asiento contable (Debe o Haber).
/// </summary>
public sealed partial class JournalEntryLine : ObservableObject
{
    [ObservableProperty]
    private int _numero;

    [ObservableProperty]
    private string _accountCode = string.Empty;

    [ObservableProperty]
    private string _accountName = string.Empty;

    [ObservableProperty]
    private decimal? _debit;

    [ObservableProperty]
    private decimal? _credit;
}
