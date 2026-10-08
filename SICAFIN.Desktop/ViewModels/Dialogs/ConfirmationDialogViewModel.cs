using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

public sealed class ConfirmationDialogViewModel : ViewModelBase
{
    private readonly NavigationStore navigationStore;
    private readonly ICommand confirmCommand;

    public ConfirmationDialogViewModel(
        NavigationStore navigationStore,
        string title,
        string message,
        string confirmText,
        ICommand confirmCommand,
        IEnumerable<ConfirmationDetail>? details = null,
        bool isDanger = false)
    {
        this.navigationStore = navigationStore;
        this.confirmCommand = confirmCommand;
        Title = title;
        Message = message;
        ConfirmText = confirmText;
        Details = details?.ToArray() ?? [];
        IsDanger = isDanger;
        CancelCommand = new RelayCommand(navigationStore.CloseModal);
        ConfirmCommand = new RelayCommand(Confirm, () => confirmCommand.CanExecute(null));
    }

    public string Title { get; }
    public string Message { get; }
    public string ConfirmText { get; }
    public IReadOnlyList<ConfirmationDetail> Details { get; }
    public bool IsDanger { get; }
    public bool IsStandard => !IsDanger;
    public IRelayCommand CancelCommand { get; }
    public IRelayCommand ConfirmCommand { get; }

    private void Confirm()
    {
        navigationStore.CloseModal();
        confirmCommand.Execute(null);
    }
}

public sealed record ConfirmationDetail(string Label, string Value);
