using System.Threading.Tasks;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Desktop.Controls.Wizard;

/// <summary>
/// Asistente lineal (equivale a client-stepper + shared/steppers de Mifos).
/// Uso:
/// <code>
/// &lt;wizard:StepperWizard FinishCommand="{Binding GuardarCommand}"&gt;
///     &lt;wizard:StepperWizard.Steps&gt;
///         &lt;wizard:WizardStep Title="Datos generales"&gt;...&lt;/wizard:WizardStep&gt;
///         &lt;wizard:WizardStep Title="Dirección"&gt;...&lt;/wizard:WizardStep&gt;
///     &lt;/wizard:StepperWizard.Steps&gt;
/// &lt;/wizard:StepperWizard&gt;
/// </code>
/// </summary>
public sealed partial class StepperWizard : UserControl
{
    public static readonly StyledProperty<int> CurrentStepIndexProperty =
        AvaloniaProperty.Register<StepperWizard, int>(nameof(CurrentStepIndex), 0);

    public static readonly StyledProperty<System.Func<int, bool>?> StepValidatorProperty =
        AvaloniaProperty.Register<StepperWizard, System.Func<int, bool>?>(nameof(StepValidator));

    public static readonly StyledProperty<System.Func<int, Task<bool>>?> StepValidatorAsyncProperty =
        AvaloniaProperty.Register<StepperWizard, System.Func<int, Task<bool>>?>(nameof(StepValidatorAsync));
    public System.Func<int, Task<bool>>? StepValidatorAsync
    {
        get => GetValue(StepValidatorAsyncProperty);
        set => SetValue(StepValidatorAsyncProperty, value);
    }
    private bool _validating;

    public static readonly StyledProperty<string> BackTextProperty =
        AvaloniaProperty.Register<StepperWizard, string>(nameof(BackText), "Atrás");

    public static readonly StyledProperty<string> NextTextProperty =
        AvaloniaProperty.Register<StepperWizard, string>(nameof(NextText), "Siguiente");

    public static readonly StyledProperty<string> FinishTextProperty =
        AvaloniaProperty.Register<StepperWizard, string>(nameof(FinishText), "Finalizar");

    public static readonly StyledProperty<object?> FinishParameterProperty =
        AvaloniaProperty.Register<StepperWizard, object?>(nameof(FinishParameter));

    public static readonly StyledProperty<ICommand?> FinishCommandProperty =
        AvaloniaProperty.Register<StepperWizard, ICommand?>(nameof(FinishCommand));

    public static readonly StyledProperty<string> CancelTextProperty =
        AvaloniaProperty.Register<StepperWizard, string>(nameof(CancelText), "Cancelar");

    public static readonly StyledProperty<ICommand?> CancelCommandProperty =
        AvaloniaProperty.Register<StepperWizard, ICommand?>(nameof(CancelCommand));

    public static readonly StyledProperty<bool> ShowCancelButtonProperty =
        AvaloniaProperty.Register<StepperWizard, bool>(nameof(ShowCancelButton), true);

    public static readonly StyledProperty<string> EmptyTitleProperty =
        AvaloniaProperty.Register<StepperWizard, string>(nameof(EmptyTitle), "Sin pasos");

    public static readonly StyledProperty<string> EmptyMessageProperty =
        AvaloniaProperty.Register<StepperWizard, string>(nameof(EmptyMessage), "No se definieron pasos para este asistente.");

    public static readonly DirectProperty<StepperWizard, object?> CurrentStepProperty =
        AvaloniaProperty.RegisterDirect<StepperWizard, object?>(
            nameof(CurrentStep), o => o.CurrentStep);

    public static readonly DirectProperty<StepperWizard, object?> CurrentStepContentProperty =
        AvaloniaProperty.RegisterDirect<StepperWizard, object?>(
            nameof(CurrentStepContent), o => o.CurrentStepContent);

    public static readonly DirectProperty<StepperWizard, string> CounterTextProperty =
        AvaloniaProperty.RegisterDirect<StepperWizard, string>(
            nameof(CounterText), o => o.CounterText);

    public static readonly DirectProperty<StepperWizard, string> CurrentStepTitleProperty =
        AvaloniaProperty.RegisterDirect<StepperWizard, string>(nameof(CurrentStepTitle), o => o.CurrentStepTitle);
    public static readonly DirectProperty<StepperWizard, int> StepCountProperty =
        AvaloniaProperty.RegisterDirect<StepperWizard, int>(nameof(StepCount), o => o.StepCount);
    public static readonly DirectProperty<StepperWizard, int> ProgressValueProperty =
        AvaloniaProperty.RegisterDirect<StepperWizard, int>(nameof(ProgressValue), o => o.ProgressValue);
    private string _currentStepTitle = string.Empty;
    public string CurrentStepTitle { get => _currentStepTitle; private set => SetAndRaise(CurrentStepTitleProperty, ref _currentStepTitle, value); }
    private int _stepCount = 1;
    public int StepCount { get => _stepCount; private set => SetAndRaise(StepCountProperty, ref _stepCount, value); }
    private int _progressValue;
    public int ProgressValue { get => _progressValue; private set => SetAndRaise(ProgressValueProperty, ref _progressValue, value); }

    public int CurrentStepIndex
    {
        get => GetValue(CurrentStepIndexProperty);
        set => SetValue(CurrentStepIndexProperty, value);
    }

    /// <summary>
    /// Validador del paso actual (recibe el índice 0-based, devuelve si se puede
    /// avanzar). Típicamente <c>{Binding ValidadorPaso}</c> donde el VM expone
    /// <c>Func&lt;int, bool&gt;</c>. Si falla, no se avanza: el VM ya pinta sus
    /// errores inline con la validación de Fase 1. Null = avance libre (Mifos
    /// linear-stepper bloquea igual por defecto).
    /// </summary>
    public System.Func<int, bool>? StepValidator
    {
        get => GetValue(StepValidatorProperty);
        set => SetValue(StepValidatorProperty, value);
    }

    public string BackText
    {
        get => GetValue(BackTextProperty);
        set => SetValue(BackTextProperty, value);
    }

    public string NextText
    {
        get => GetValue(NextTextProperty);
        set => SetValue(NextTextProperty, value);
    }

    public string FinishText
    {
        get => GetValue(FinishTextProperty);
        set => SetValue(FinishTextProperty, value);
    }

    public object? FinishParameter
    {
        get => GetValue(FinishParameterProperty);
        set => SetValue(FinishParameterProperty, value);
    }

    public ICommand? FinishCommand
    {
        get => GetValue(FinishCommandProperty);
        set => SetValue(FinishCommandProperty, value);
    }

    public string CancelText
    {
        get => GetValue(CancelTextProperty);
        set => SetValue(CancelTextProperty, value);
    }

    public ICommand? CancelCommand
    {
        get => GetValue(CancelCommandProperty);
        set => SetValue(CancelCommandProperty, value);
    }

    public bool ShowCancelButton
    {
        get => GetValue(ShowCancelButtonProperty);
        set => SetValue(ShowCancelButtonProperty, value);
    }

    public string EmptyTitle
    {
        get => GetValue(EmptyTitleProperty);
        set => SetValue(EmptyTitleProperty, value);
    }

    public string EmptyMessage
    {
        get => GetValue(EmptyMessageProperty);
        set => SetValue(EmptyMessageProperty, value);
    }

    public IList<object> Steps { get; } = new AvaloniaList<object>();

    public AvaloniaList<WizardStepHeader> StepHeaders { get; } = new();

    public ICommand GoToStepCommand { get; }

    public ICommand BackCommand { get; }

    public ICommand NextCommand { get; }

    private object? _currentStep;
    public object? CurrentStep
    {
        get => _currentStep;
        private set => SetAndRaise(CurrentStepProperty, ref _currentStep, value);
    }

    private object? _currentStepContent;
    public object? CurrentStepContent
    {
        get => _currentStepContent;
        private set => SetAndRaise(CurrentStepContentProperty, ref _currentStepContent, value);
    }

    private string _counterText = string.Empty;
    public string CounterText
    {
        get => _counterText;
        private set => SetAndRaise(CounterTextProperty, ref _counterText, value);
    }

    public StepperWizard()
    {
        GoToStepCommand = new AsyncRelayCommand<int>(GoToStepAsync);
        BackCommand = new RelayCommand(GoPrevious, () => !_validating && CurrentStepIndex > 0 && Steps.Count > 0);
        NextCommand = new AsyncRelayCommand(GoNextAsync, () => !_validating && CurrentStepIndex < Steps.Count - 1);

        InitializeComponent();

        if (Steps is INotifyCollectionChanged observable)
        {
            observable.CollectionChanged += OnStepsChanged;
        }

        RefreshWizardState();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            UpdateResponsiveState();
        }
        if (change.Property == CurrentStepIndexProperty || change.Property == ShowCancelButtonProperty || change.Property == IsVerticalProperty)
        {
            RefreshWizardState();
        }
    }

    private void OnStepsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (var item in e.NewItems)
            {
                if (item is WizardStep step && !step.IsSet(DataContextProperty))
                    step.Bind(DataContextProperty, new Avalonia.Data.Binding("DataContext") { Source = this });
                if (item is AvaloniaObject ao)
                {
                    ao.PropertyChanged -= OnStepPropertyChanged;
                    ao.PropertyChanged += OnStepPropertyChanged;
                }
            }
        }

        if (e.OldItems is not null)
        {
            foreach (var item in e.OldItems)
            {
                if (item is AvaloniaObject ao)
                {
                    ao.PropertyChanged -= OnStepPropertyChanged;
                }
            }
        }

        if (CurrentStepIndex >= Steps.Count)
        {
            SetCurrentValue(CurrentStepIndexProperty, System.Math.Max(0, Steps.Count - 1));
        }

        RefreshWizardState();
    }

    private void OnStepPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if(e.Property == WizardStep.ValidationStateProperty) ActualizarValidacionPasos();
        // XAML asigna Title/Content después de agregar el paso a Steps:
        // refrescar para tomar los valores finales.
        if (e.Property == WizardStep.TitleProperty || e.Property == ContentControl.ContentProperty)
        {
            RefreshWizardState();
        }
    }

    private async Task GoToStepAsync(int index)
    {
        if (_validating || index < 0 || index >= Steps.Count) return;
        var actual = CurrentStepIndex;
        if (index <= actual || (index == actual + 1 && await PasoActualValidoAsync()))
            if (actual == CurrentStepIndex) CurrentStepIndex = index;
    }
    private void GoPrevious()
    {
        if (!_validating && CurrentStepIndex > 0) CurrentStepIndex--;
    }
    private Task GoNextAsync() => GoToStepAsync(CurrentStepIndex + 1);
    private async Task<bool> PasoActualValidoAsync()
    {
        if (_validating || StepValidator?.Invoke(CurrentStepIndex) == false) return false;
        _validating = true;
        (BackCommand as RelayCommand)?.NotifyCanExecuteChanged();
        try { return StepValidatorAsync is null || await StepValidatorAsync(CurrentStepIndex); }
        finally
        {
            _validating = false;
            (BackCommand as RelayCommand)?.NotifyCanExecuteChanged();
            (NextCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
        }
    }

    private void RefreshWizardState()
    {
        var count = Steps.Count;
        var index = System.Math.Clamp(CurrentStepIndex, 0, System.Math.Max(0, count - 1));

        StepHeaders.Clear();
        for (var i = 0; i < count; i++)
        {
            var title = Steps[i] is WizardStep step && !string.IsNullOrWhiteSpace(step.Title)
                ? step.Title
                : $"Paso {i + 1}";
            StepHeaders.Add(new WizardStepHeader(
                i,
                title,
                i == index,
                i < index,
                i < index ? "✓" : (i + 1).ToString(CultureInfo.InvariantCulture)) { CanNavigate = i <= index + 1 });
        }

        CurrentStep = count > 0 ? Steps[index] : null;
        // Se muestra el WizardStep completo (no solo su Content): así el
        // contenido conserva padre lógico y hereda el DataContext de la vista.
        // Extraer .Content lo dejaba huérfano y los botones morían (sin comando).
        CurrentStepContent = IsVertical ? null : CurrentStep;
        RefreshVerticalSteps();
        CounterText = count > 0 ? $"Paso {index + 1} de {count}" : string.Empty;

        CurrentStepTitle = count > 0 ? StepHeaders[index].Title : string.Empty;
        StepCount = System.Math.Max(1, count);
        ProgressValue = count > 0 ? index + 1 : 0;
        var header = this.FindControl<Border>("HeaderPanel");
        if (header is not null) header.IsVisible = count > 0 && !IsVertical;
        UpdateResponsiveState();

        var empty = this.FindControl<Controls.Primitives.EmptyState>("EmptyPanel");
        if (empty is not null)
        {
            empty.IsVisible = count == 0;
        }

        var back = this.FindControl<Button>("BackButton");
        if (back is not null)
        {
            back.IsVisible = index > 0;
        }

        var next = this.FindControl<Button>("NextButton");
        if (next is not null)
        {
            next.IsVisible = count > 0 && index < count - 1;
        }

        var finish = this.FindControl<Button>("FinishButton");
        if (finish is not null)
        {
            finish.IsVisible = count > 0 && index == count - 1;
        }

        var cancel = this.FindControl<Button>("CancelButton");
        if (cancel is not null)
        {
            cancel.IsVisible = ShowCancelButton;
        }

        (BackCommand as RelayCommand)?.NotifyCanExecuteChanged();
        (NextCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
    }

    private void UpdateResponsiveState()
    {
        PseudoClasses.Set(":compact", Bounds.Width < System.Math.Max(680, Steps.Count * 220));
        var small = Bounds.Width < 480;
        PseudoClasses.Set(":small", small);
        var cancel = this.FindControl<Button>("CancelButton");
        if (cancel is not null)
        {
            DockPanel.SetDock(cancel, small ? Dock.Bottom : Dock.Left);
            cancel.Margin = small ? new Thickness(0, 12, 0, 0) : new Thickness(0, 0, 16, 0);
        }
    }

    public sealed record WizardStepHeader(int Index, string Title, bool IsCurrent, bool IsCompleted, string Badge)
    {
        public bool CanNavigate { get; init; } = true;
        public string StatusText => IsCurrent ? "Paso actual" : IsCompleted ? "Completado" : "Pendiente";
        public string AccessibleName => $"Paso {Index + 1}: {Title}. {StatusText}";
    }
}
