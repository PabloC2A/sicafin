namespace SICAFIN.Desktop.Presentation.Lifecycle;

public interface IBusyState
{
    bool IsBusy { get; }
    string BusyMessage { get; }
}
