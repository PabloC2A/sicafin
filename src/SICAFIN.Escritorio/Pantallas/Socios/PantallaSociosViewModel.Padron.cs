using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaSociosViewModel
{
    internal const string PermisoConsultarPadron = "d3.consultar_socios";
    private const int IndicePestanaPadron = 4;
    private const int TamanoPaginaPadron = 8;

    private readonly Stack<string> _cursoresPadron = new();
    private string _cursorPadron = string.Empty;
    private string _siguienteCursorPadron = string.Empty;

    [ObservableProperty]
    public partial bool PuedeConsultarPadron { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneFilasPadron), nameof(MostrarPadronVacio))]
    public partial IReadOnlyList<SocioPadronResumen> FilasPadron { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarPadronVacio))]
    public partial bool PadronCargado { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeRetrocederPadron))]
    public partial int PaginaPadron { get; private set; } = 1;

    [ObservableProperty]
    public partial bool PuedeAvanzarPadron { get; private set; }

    public bool PuedeRetrocederPadron => PaginaPadron > 1;
    public bool TieneFilasPadron => FilasPadron.Count > 0;
    public bool MostrarPadronVacio => PadronCargado && !TieneFilasPadron;

    internal static bool SesionPuedeConsultarPadron(ContextoSesionCliente sesion) =>
        sesion.PuedeOperar(sesion.EsSecretario, PermisoConsultarPadron);

    private void ActualizarAccesoPadron(bool permitido)
    {
        if (PuedeConsultarPadron && !permitido)
        {
            CancelarConsultaActiva(ConsultarPadronCommand);
            LimpiarPadron();
        }

        PuedeConsultarPadron = permitido;
    }

    [RelayCommand]
    private Task ConsultarPadronAsync(string? direccion, CancellationToken ct)
    {
        if (!PuedeConsultarPadron || Ocupado)
        {
            return Task.CompletedTask;
        }

        var cursor = direccion switch
        {
            null => string.Empty,
            "Anterior" when _cursoresPadron.TryPeek(out var anterior) => anterior,
            "Siguiente" when PuedeAvanzarPadron => _siguienteCursorPadron,
            _ => null,
        };
        return cursor is null
            ? Task.CompletedTask
            : EjecutarConsultaAsync(
                () => PuedeConsultarPadron,
                token => LeerPaginaPadronAsync(cursor, token),
                respuesta => respuesta.Exito,
                respuesta => respuesta.Error,
                respuesta => MostrarPaginaPadron(respuesta, cursor, direccion),
                LimpiarPadron,
                () => TieneFilasPadron,
                "No se pudo consultar el padrón de socios.",
                ct);
    }

    private async Task<ConsultarSociosRespuesta> LeerPaginaPadronAsync(string cursor, CancellationToken ct)
    {
        using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>().ConsultarSociosAsync(
            new ConsultarSociosSolicitud { Cursor = cursor, TamanoPagina = TamanoPaginaPadron },
            deadline: Plazo(30), cancellationToken: ct);
        return await llamada.ResponseAsync;
    }

    private void MostrarPaginaPadron(ConsultarSociosRespuesta respuesta, string cursor, string? direccion)
    {
        switch (direccion)
        {
            case "Anterior":
                _cursoresPadron.Pop();
                break;
            case "Siguiente":
                _cursoresPadron.Push(_cursorPadron);
                break;
            default:
                _cursoresPadron.Clear();
                break;
        }

        _cursorPadron = cursor;
        _siguienteCursorPadron = respuesta.SiguienteCursor;
        FilasPadron = respuesta.Socios.ToArray();
        PaginaPadron = _cursoresPadron.Count + 1;
        PuedeAvanzarPadron = _siguienteCursorPadron.Length > 0;
        PadronCargado = true;
    }

    private void LimpiarPadron()
    {
        _cursoresPadron.Clear();
        _cursorPadron = string.Empty;
        _siguienteCursorPadron = string.Empty;
        FilasPadron = [];
        PaginaPadron = 1;
        PuedeAvanzarPadron = false;
        PadronCargado = false;
    }
}
