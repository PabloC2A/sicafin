using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Desktop.Controls.Accounting;

/// <summary>
/// Editor de asientos contables (equivale a
/// shared/accounting/view-journal-entry* + gl-account-display de Mifos).
/// Calcula totales Debe/Haber, diferencia y balanceo (Debe = Haber,
/// regla <c>EstaBalanceado</c> del dominio SICAFIN).
/// </summary>
public sealed partial class JournalEntryTable : UserControl
{
    public static readonly StyledProperty<IList<JournalEntryLine>?> LinesProperty =
        AvaloniaProperty.Register<JournalEntryTable, IList<JournalEntryLine>?>(nameof(Lines));

    public static readonly DirectProperty<JournalEntryTable, decimal> TotalDebitProperty =
        AvaloniaProperty.RegisterDirect<JournalEntryTable, decimal>(
            nameof(TotalDebit), o => o.TotalDebit);

    public static readonly DirectProperty<JournalEntryTable, decimal> TotalCreditProperty =
        AvaloniaProperty.RegisterDirect<JournalEntryTable, decimal>(
            nameof(TotalCredit), o => o.TotalCredit);

    public static readonly DirectProperty<JournalEntryTable, decimal> DifferenceProperty =
        AvaloniaProperty.RegisterDirect<JournalEntryTable, decimal>(
            nameof(Difference), o => o.Difference);

    public static readonly DirectProperty<JournalEntryTable, bool> IsBalancedProperty =
        AvaloniaProperty.RegisterDirect<JournalEntryTable, bool>(
            nameof(IsBalanced), o => o.IsBalanced);

    public static readonly DirectProperty<JournalEntryTable, string> BalanceTextProperty =
        AvaloniaProperty.RegisterDirect<JournalEntryTable, string>(
            nameof(BalanceText), o => o.BalanceText);

    public static readonly DirectProperty<JournalEntryTable, string> BalanceKindProperty =
        AvaloniaProperty.RegisterDirect<JournalEntryTable, string>(
            nameof(BalanceKind), o => o.BalanceKind);

    public IList<JournalEntryLine>? Lines
    {
        get => GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    private decimal _totalDebit;
    public decimal TotalDebit
    {
        get => _totalDebit;
        private set => SetAndRaise(TotalDebitProperty, ref _totalDebit, value);
    }

    private decimal _totalCredit;
    public decimal TotalCredit
    {
        get => _totalCredit;
        private set => SetAndRaise(TotalCreditProperty, ref _totalCredit, value);
    }

    private decimal _difference;
    public decimal Difference
    {
        get => _difference;
        private set => SetAndRaise(DifferenceProperty, ref _difference, value);
    }

    private bool _isBalanced = true;
    public bool IsBalanced
    {
        get => _isBalanced;
        private set => SetAndRaise(IsBalancedProperty, ref _isBalanced, value);
    }

    private string _balanceText = "Balanceado";
    public string BalanceText
    {
        get => _balanceText;
        private set => SetAndRaise(BalanceTextProperty, ref _balanceText, value);
    }

    private string _balanceKind = "success";
    public string BalanceKind
    {
        get => _balanceKind;
        private set => SetAndRaise(BalanceKindProperty, ref _balanceKind, value);
    }

    public JournalEntryTable()
    {
        AddLineCommand = new RelayCommand(AddLine);
        RemoveLineCommand = new RelayCommand<JournalEntryLine>(RemoveLine);
        InitializeComponent();
        Recalculate();
    }

    public ICommand AddLineCommand { get; }

    public ICommand RemoveLineCommand { get; }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LinesProperty)
        {
            UnsubscribeLines(change.GetOldValue<IList<JournalEntryLine>?>());
            SubscribeLines(Lines);
            Recalculate();
        }
    }

    private void AddLine()
    {
        if (Lines is null)
        {
            Lines = new AvaloniaList<JournalEntryLine>();
        }

        Lines.Add(new JournalEntryLine());
        SubscribeLines(Lines);
        Recalculate();
    }

    private void RemoveLine(JournalEntryLine? line)
    {
        if (line is not null && Lines?.Contains(line) == true)
        {
            line.PropertyChanged -= OnLineChanged;
            Lines.Remove(line);
            Recalculate();
        }
    }

    private void SubscribeLines(IList<JournalEntryLine>? lines)
    {
        if (lines is INotifyCollectionChanged observable)
        {
            observable.CollectionChanged -= OnLinesCollectionChanged;
            observable.CollectionChanged += OnLinesCollectionChanged;
        }

        if (lines is null)
        {
            return;
        }

        foreach (var line in lines)
        {
            line.PropertyChanged -= OnLineChanged;
            line.PropertyChanged += OnLineChanged;
        }
    }

    private void UnsubscribeLines(IList<JournalEntryLine>? lines)
    {
        if (lines is INotifyCollectionChanged observable)
        {
            observable.CollectionChanged -= OnLinesCollectionChanged;
        }

        if (lines is null)
        {
            return;
        }

        foreach (var line in lines)
        {
            line.PropertyChanged -= OnLineChanged;
        }
    }

    private void OnLinesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (var item in e.NewItems)
            {
                if (item is JournalEntryLine line)
                {
                    line.PropertyChanged -= OnLineChanged;
                    line.PropertyChanged += OnLineChanged;
                }
            }
        }

        if (e.OldItems is not null)
        {
            foreach (var item in e.OldItems)
            {
                if (item is JournalEntryLine line)
                {
                    line.PropertyChanged -= OnLineChanged;
                }
            }
        }

        Recalculate();
    }

    private void OnLineChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(JournalEntryLine.Debit)
            || e.PropertyName == nameof(JournalEntryLine.Credit))
        {
            Recalculate();
        }
    }

    private void Recalculate()
    {
        decimal debit = 0m;
        decimal credit = 0m;
        var numero = 0;

        if (Lines is IEnumerable enumerable)
        {
            foreach (var item in enumerable)
            {
                if (item is JournalEntryLine line)
                {
                    numero++;
                    if (line.Numero != numero)
                    {
                        line.Numero = numero;
                    }

                    debit += line.Debit ?? 0m;
                    credit += line.Credit ?? 0m;
                }
            }
        }

        TotalDebit = debit;
        TotalCredit = credit;
        Difference = debit - credit;
        IsBalanced = debit == credit;
        BalanceText = IsBalanced ? "Balanceado" : "Descuadrado";
        BalanceKind = IsBalanced ? "success" : "error";
    }
}
