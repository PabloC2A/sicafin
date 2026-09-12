namespace SICAFIN.Desktop.Navigation;

public interface IBusyState
{
    bool IsBusy { get; }
    string BusyMessage { get; }
}
