using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    private GrupoGuia? _guiaActiva;

    [ObservableProperty]
    public partial bool MostrarAyudaEscritorio { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloAyuda), nameof(MostrarListaAyuda))]
    [NotifyPropertyChangedFor(nameof(AyudaPuedeRetroceder), nameof(AyudaPuedeAvanzar))]
    [NotifyPropertyChangedFor(nameof(AnclaPasoAsistente), nameof(NombreObjetivoPasoAsistente), nameof(RegionPasoAsistente))]
    public partial bool MostrarGuiaAyuda { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloPasoAyuda), nameof(DetallePasoAyuda), nameof(ProgresoAyuda))]
    [NotifyPropertyChangedFor(nameof(NumeroPasoAyuda), nameof(AyudaPuedeRetroceder), nameof(AyudaPuedeAvanzar))]
    [NotifyPropertyChangedFor(nameof(AnclaPasoAsistente), nameof(NombreObjetivoPasoAsistente), nameof(RegionPasoAsistente))]
    public partial int PasoAyuda { get; private set; } = -1;

    [ObservableProperty]
    public partial IPantalla? PantallaGuiaAyuda { get; private set; }

    public string TituloAyuda => MostrarGuiaAyuda ? _guiaActiva?.Titulo ?? "Asistente" : "Asistente de SICAFIN";
    public bool MostrarListaAyuda => !MostrarGuiaAyuda;
    public string TituloPasoAyuda => PasoActual?.Titulo ?? string.Empty;
    public string DetallePasoAyuda => PasoActual?.Explicacion ?? string.Empty;
    public int NumeroPasoAyuda => MostrarGuiaAyuda ? PasoAyuda + 1 : 0;
    public int TotalPasosAyuda => _guiaActiva?.Pasos.Count ?? 0;
    public string ProgresoAyuda => TotalPasosAyuda > 0 ? $"Paso {NumeroPasoAyuda} de {TotalPasosAyuda}" : string.Empty;
    public bool AyudaPuedeRetroceder => MostrarGuiaAyuda && PasoAyuda > 0;
    public bool AyudaPuedeAvanzar => MostrarGuiaAyuda && PasoAyuda + 1 < TotalPasosAyuda;
    public string? AnclaPasoAsistente => MostrarGuiaAyuda ? PasoActual?.Ancla : null;
    public string? NombreObjetivoPasoAsistente => MostrarGuiaAyuda ? PasoActual?.NombreObjetivo ?? PasoActual?.Titulo : null;
    public string RegionPasoAsistente => PasoActual switch
    {
        { TipoPantalla: not null } => "Contenido",
        { Ancla: "BotonInicioBarraLateral" } => "Lateral",
        { } => "Cabecera",
        _ => "Contenido",
    };

    public ICommand? ComandoGuiaPagina => MostrarPantallaActiva && PantallaActiva is { } pantalla
        && PuedeMostrarAyudaPara(pantalla) && BuscarGuia(GuiasEscritorio.IdGuiaPantalla(pantalla.GetType())) is not null
            ? AbrirGuiaPantallaActivaCommand
            : null;

    private PasoGuia? PasoActual => _guiaActiva is { } grupo && PasoAyuda >= 0 && PasoAyuda < grupo.Pasos.Count
        ? grupo.Pasos[PasoAyuda]
        : null;

    private bool PuedeAbrirAsistente => EstaAutenticado && !SesionBloqueada && !MostrarDialogoConexion
        && !MostrarBusquedaGlobal && Volatile.Read(ref _liberado) == 0;

    private bool PuedeMostrarAyudaPara(IPantalla pantalla) =>
        EstaAutenticado && _contextoGuias is { } contexto
        && RegistroDescriptoresPantallas.Obtener(pantalla.GetType()) is { ModuloMenu: not ModuloMenuSuperior.Ninguno }
        && Pantallas.Any(autorizada => ReferenceEquals(autorizada, pantalla))
        && RegistroDescriptoresPantallas.PuedeAcceder(pantalla, contexto);

    [RelayCommand]
    private void AbrirAsistente()
    {
        if (!PuedeAbrirAsistente)
        {
            return;
        }

        MostrarGuiaAyuda = false;
        _guiaActiva = null;
        PasoAyuda = -1;
        PantallaGuiaAyuda = null;
        ActualizarMenuAsistente();
        MostrarAyudaEscritorio = true;
    }

    [RelayCommand]
    private void AbrirGuiaPantallaActiva()
    {
        if (PuedeAbrirAsistente && ComandoGuiaPagina is not null && PantallaActiva is { } pantalla)
        {
            AbrirGrupo(BuscarGuia(GuiasEscritorio.IdGuiaPantalla(pantalla.GetType())));
        }
    }

    [RelayCommand]
    private void RetrocederPasoAyuda()
    {
        if (PuedeAbrirAsistente && AyudaPuedeRetroceder)
        {
            MostrarPaso(PasoAyuda - 1);
        }
    }

    [RelayCommand]
    private void AvanzarPasoAyuda()
    {
        if (PuedeAbrirAsistente && AyudaPuedeAvanzar)
        {
            MostrarPaso(PasoAyuda + 1);
        }
    }

    [RelayCommand]
    private void FinalizarGuiaAsistente()
    {
        if (PuedeAbrirAsistente && MostrarGuiaAyuda && !AyudaPuedeAvanzar && _guiaActiva is { } grupo)
        {
            _progresoGuias.Visitar(IdProgreso(grupo), PasoAyuda, finalizado: true);
            AbrirAsistente();
        }
    }

    private void AbrirGrupo(GrupoGuia? grupo)
    {
        if (!PuedeAbrirAsistente || grupo is null || grupo.Pasos.Count == 0)
        {
            return;
        }

        var progreso = _progresoGuias.Obtener(IdProgreso(grupo));
        _guiaActiva = grupo;
        MostrarGuiaAyuda = true;
        var pasoInicial = progreso.Finalizado ? 0 : Math.Clamp(progreso.UltimoPaso, 0, grupo.Pasos.Count - 1);
        MostrarPaso(pasoInicial);
        if (_guiaActiva is not null)
        {
            MostrarAyudaEscritorio = true;
        }
    }

    private void MostrarPaso(int indice)
    {
        if (_guiaActiva is not { } grupo || indice < 0 || indice >= grupo.Pasos.Count)
        {
            return;
        }

        var paso = grupo.Pasos[indice];
        if (paso.TipoPantalla is { } tipo)
        {
            var pantalla = Pantallas.FirstOrDefault(p => p.GetType() == tipo && PuedeMostrarAyudaPara(p));
            if (pantalla is null)
            {
                CerrarAyuda();
                return;
            }

            if (!ReferenceEquals(pantalla, PantallaActiva) || !MostrarPantallaActiva)
            {
                AbrirPantalla(pantalla);
            }
            PantallaGuiaAyuda = pantalla;
        }
        else
        {
            PantallaGuiaAyuda = null;
        }

        // AbrirPantalla puede provocar una consulta inicial y una desconexión.
        if (!PuedeAbrirAsistente || !ReferenceEquals(_guiaActiva, grupo))
        {
            return;
        }

        PasoAyuda = indice;
        NotificarPasoAsistente();
        _progresoGuias.Visitar(IdProgreso(grupo), indice);
    }

    private void NotificarPasoAsistente()
    {
        // El mismo índice puede pertenecer a una guía diferente.
        OnPropertyChanged(nameof(TituloAyuda));
        OnPropertyChanged(nameof(TituloPasoAyuda));
        OnPropertyChanged(nameof(DetallePasoAyuda));
        OnPropertyChanged(nameof(TotalPasosAyuda));
        OnPropertyChanged(nameof(NumeroPasoAyuda));
        OnPropertyChanged(nameof(ProgresoAyuda));
        OnPropertyChanged(nameof(AyudaPuedeRetroceder));
        OnPropertyChanged(nameof(AyudaPuedeAvanzar));
        OnPropertyChanged(nameof(AnclaPasoAsistente));
        OnPropertyChanged(nameof(NombreObjetivoPasoAsistente));
        OnPropertyChanged(nameof(RegionPasoAsistente));
    }

    [RelayCommand]
    private void CerrarAyuda()
    {
        MostrarAyudaEscritorio = false;
        MostrarGuiaAyuda = false;
        _guiaActiva = null;
        PasoAyuda = -1;
        PantallaGuiaAyuda = null;
        NotificarPasoAsistente();
    }

    private void ActualizarAyudaAlCambiarPantallas()
    {
        CerrarAyuda();
        ActualizarMenuAsistente();
    }

    partial void OnEstaAutenticadoChanged(bool value)
    {
        if (!value)
        {
            DetenerControlInactividad();
            CerrarBusquedaGlobal();
            _contextoBusquedaGlobal = null;
            CerrarAyuda();
            CambiarUsuarioAsistente(null);
        }

        ActualizarMenuAsistente();
    }
}
