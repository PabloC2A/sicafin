using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Desktop.Controls.Accounting;

/// <summary>
/// Editor de asientos contables (equivale a
/// shared/accounting/view-journal-entry* + gl-account-display de Mifos).
/// Calcula totales y compara importes; esta igualdad no indica que se pueda guardar.
/// La validación del asiento pertenece al ViewModel y al backend.
/// </summary>
public sealed partial class JournalEntryTable : UserControl
{
    public static readonly StyledProperty<bool> ShowTotalsProperty =
        AvaloniaProperty.Register<JournalEntryTable, bool>(nameof(ShowTotals), true);

    public bool ShowTotals
    {
        get => GetValue(ShowTotalsProperty);
        set => SetValue(ShowTotalsProperty, value);
    }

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

    private string _balanceText = "Sin importes";
    public string BalanceText
    {
        get => _balanceText;
        private set => SetAndRaise(BalanceTextProperty, ref _balanceText, value);
    }

    private string _balanceKind = "pending";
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
        AddHandler(KeyDownEvent, AlNavegarEditor, RoutingStrategies.Tunnel);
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

    private void AlNavegarEditor(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Tab || (e.KeyModifiers & ~KeyModifiers.Shift) != KeyModifiers.None) return;
        var enfocado = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Control;
        var retrocede = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var agregar = this.FindControl<Button>("AddLineButton");
        var editores = this.GetVisualDescendants().OfType<Control>()
            .Where(c => c.IsEffectivelyVisible && c.IsEffectivelyEnabled &&
                (c.Classes.Contains("entry-code") || c.Classes.Contains("entry-debit") ||
                 c.Classes.Contains("entry-credit") || c is Button && c.Classes.Contains("row-action")))
            .ToList();
        if (retrocede && ReferenceEquals(enfocado, agregar))
        {
            e.Handled = Enfocar(editores.LastOrDefault(), e.KeyModifiers);
            return;
        }

        var actual = editores.IndexOf(enfocado!);
        if (actual < 0) return;
        var siguiente = actual + (retrocede ? -1 : 1);
        Control? destino = siguiente >= 0 && siguiente < editores.Count ? editores[siguiente]
            : siguiente == editores.Count ? agregar : null;
        e.Handled = Enfocar(destino, e.KeyModifiers);
    }

    private void AddLine()
    {
        if (Lines is null)
        {
            Lines = new AvaloniaList<JournalEntryLine>();
        }

        var nueva = new JournalEntryLine();
        Lines.Add(nueva);
        SubscribeLines(Lines);
        Recalculate();
        Dispatcher.UIThread.Post(() => Enfocar(CodigoDe(nueva)), DispatcherPriority.Loaded);
    }

    private void RemoveLine(JournalEntryLine? line)
    {
        if (line is null || Lines is not { } lineas) return;
        var indice = lineas.IndexOf(line);
        if (indice < 0) return;

        var enfocado = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (enfocado is Control control && ReferenceEquals(control.DataContext, line))
        {
            var vecina = indice + 1 < lineas.Count ? lineas[indice + 1] : indice > 0 ? lineas[indice - 1] : null;
            // Mueve el foco antes de que Avalonia retire el control de la partida eliminada.
            if (vecina is null || !Enfocar(CodigoDe(vecina)))
                Enfocar(this.FindControl<Button>("AddLineButton"));
        }

        line.PropertyChanged -= OnLineChanged;
        lineas.RemoveAt(indice);
        Recalculate();
    }

    private TextBox? CodigoDe(JournalEntryLine linea) => this.GetVisualDescendants().OfType<TextBox>()
        .FirstOrDefault(c => c.Classes.Contains("entry-code") && ReferenceEquals(c.DataContext, linea));

    private static bool Enfocar(Control? destino, KeyModifiers modificadores = KeyModifiers.None)
    {
        if (destino is null || !destino.Focus(NavigationMethod.Tab, modificadores)) return false;
        destino.BringIntoView();
        return true;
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
        var hasAmounts = debit != 0m || credit != 0m;
        BalanceText = !hasAmounts ? "Sin importes" : IsBalanced ? "Importes iguales" : "Importes diferentes";
        BalanceKind = !hasAmounts ? "pending" : IsBalanced ? "info" : "error";
    }
}
