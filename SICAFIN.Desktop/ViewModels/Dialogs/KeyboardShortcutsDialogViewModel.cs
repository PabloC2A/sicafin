using System.Collections.ObjectModel;
using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

public sealed partial class KeyboardShortcutItem : ObservableObject
{
    public string Action { get; }
    public string Title { get; }
    [ObservableProperty] private string _gesture;
    public KeyboardShortcutItem(string action, string title, string gesture) { Action = action; Title = title; _gesture = gesture; }
}

public sealed partial class KeyboardShortcutsDialogViewModel : ViewModelBase
{
    private readonly IKeyboardShortcutService service;
    private readonly NavigationStore navigation;
    public ObservableCollection<KeyboardShortcutItem> Items { get; } = [];
    [ObservableProperty] private bool _enterAdvances;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private KeyboardShortcutItem? _recordingItem;
    public KeyboardShortcutsDialogViewModel(NavigationStore navigation, IKeyboardShortcutService service)
    {
        this.navigation = navigation; this.service = service; EnterAdvances = service.EnterAdvances;
        foreach (var (action,title) in new[] { ("Search","Búsqueda global"), ("Socios","Consultar socios"), ("Caja","Ventanilla"), ("Cobro","Cobrar cuota"), ("Help","Teclado y atajos") })
            Items.Add(new(action,title,service.Bindings[action]));
    }
    [RelayCommand] private void Record(KeyboardShortcutItem item) { RecordingItem = item; Message = "Pulsa la combinación para " + item.Title + ". Escape cancela la captura."; }
    public void Capture(Key key, KeyModifiers modifiers)
    {
        if (RecordingItem is null) return;
        if (key == Key.Escape) { RecordingItem = null; Message = string.Empty; return; }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return;
        RecordingItem.Gesture = new KeyGesture(key, modifiers).ToString(); RecordingItem = null;
        Message = "Combinación capturada. Guarda para aplicar; se comprobarán los conflictos.";
    }
    [RelayCommand] private void Save()
    {
        RecordingItem = null;
        var error = service.Save(Items.ToDictionary(i => i.Action, i => i.Gesture), EnterAdvances);
        Message = error ?? "Preferencias guardadas en este equipo.";
    }
    [RelayCommand] private void Restore()
    {
        foreach(var item in Items) item.Gesture = KeyboardShortcutService.Defaults[item.Action];
        EnterAdvances = false; RecordingItem = null; Message = "Valores predeterminados restaurados. Guarda para aplicarlos.";
    }
    [RelayCommand] private void Close() => navigation.CloseModal();
}