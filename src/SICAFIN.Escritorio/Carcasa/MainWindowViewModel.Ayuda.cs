using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio;

/// <summary>Acceso local a una pantalla autorizada o a su guía.</summary>
public sealed record ResultadoAyuda(IPantalla Pantalla, bool EsGuia)
{
    public string Titulo => EsGuia && GuiasEscritorio.Para(Pantalla) is { } guia ? $"Guía: {guia.Titulo}" : Pantalla.Titulo;
    public string Modulo => Pantalla.Modulo;
}

public sealed partial class MainWindowViewModel
{
    private readonly Dictionary<Type, int> _avanceGuias = [];

    [ObservableProperty]
    public partial bool MostrarAyudaEscritorio { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloAyuda), nameof(MostrarListaAyuda), nameof(MostrarBusquedaAyuda), nameof(AyudaSinResultados))]
    [NotifyPropertyChangedFor(nameof(AyudaPuedeRetroceder), nameof(AyudaPuedeAvanzar))]
    public partial bool MostrarGuiaAyuda { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloAyuda), nameof(MostrarBusquedaAyuda), nameof(ResultadosAyuda), nameof(AyudaSinResultados))]
    public partial bool SoloGuiasAyuda { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResultadosAyuda), nameof(AyudaSinResultados))]
    public partial string ConsultaAyuda { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloPasoAyuda), nameof(DetallePasoAyuda), nameof(ProgresoAyuda))]
    [NotifyPropertyChangedFor(nameof(NumeroPasoAyuda), nameof(AyudaPuedeRetroceder), nameof(AyudaPuedeAvanzar))]
    public partial int PasoAyuda { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloAyuda), nameof(TituloPasoAyuda), nameof(DetallePasoAyuda), nameof(ProgresoAyuda))]
    [NotifyPropertyChangedFor(nameof(TotalPasosAyuda), nameof(NumeroPasoAyuda))]
    [NotifyPropertyChangedFor(nameof(AyudaPuedeRetroceder), nameof(AyudaPuedeAvanzar), nameof(TextoIrAPantallaAyuda))]
    public partial IPantalla? PantallaGuiaAyuda { get; private set; }

    public string TituloAyuda => MostrarGuiaAyuda
        ? GuiaActiva?.Titulo ?? "Asistente"
        : SoloGuiasAyuda ? "Asistente" : "Buscar en SICAFIN";
    public bool MostrarListaAyuda => !MostrarGuiaAyuda;
    public bool MostrarBusquedaAyuda => MostrarListaAyuda && !SoloGuiasAyuda;
    public bool AyudaSinResultados => MostrarListaAyuda && ResultadosAyuda.Count == 0;
    public string TituloPasoAyuda => PasoActual?.Titulo ?? string.Empty;
    public string DetallePasoAyuda => PasoActual?.Explicacion ?? string.Empty;
    public int NumeroPasoAyuda => GuiaActiva is null ? 0 : PasoAyuda + 1;
    public int TotalPasosAyuda => GuiaActiva?.Pasos.Count ?? 0;
    public string ProgresoAyuda => TotalPasosAyuda > 0 ? $"Paso {NumeroPasoAyuda} de {TotalPasosAyuda}" : string.Empty;
    public bool AyudaPuedeRetroceder => MostrarGuiaAyuda && PasoAyuda > 0;
    public bool AyudaPuedeAvanzar => MostrarGuiaAyuda && GuiaActiva is { } guia && PasoAyuda + 1 < guia.Pasos.Count;
    public string TextoIrAPantallaAyuda => PantallaGuiaAyuda is { } pantalla ? $"Ir a {pantalla.Titulo}" : string.Empty;
    public ICommand? ComandoGuiaPagina => MostrarPantallaActiva && PantallaActiva is { } pantalla
        && PuedeMostrarAyudaPara(pantalla) && GuiasEscritorio.Para(pantalla) is not null
            ? AbrirGuiaPantallaActivaCommand
            : null;

    private GuiaEscritorio? GuiaActiva => PantallaGuiaAyuda is { } pantalla && PuedeMostrarAyudaPara(pantalla)
        ? GuiasEscritorio.Para(pantalla)
        : null;
    private PasoGuia? PasoActual => GuiaActiva?.Pasos.ElementAtOrDefault(PasoAyuda);

    public IReadOnlyList<ResultadoAyuda> ResultadosAyuda
    {
        get
        {
            if (!EstaAutenticado)
            {
                return [];
            }

            var terminos = ConsultaAyuda.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var operativas = Pantallas.Where(pantalla => !ReferenceEquals(pantalla, _pantallaLogin));
            var guias = operativas.Where(pantalla => GuiasEscritorio.Para(pantalla) is not null)
                .Select(pantalla => new ResultadoAyuda(pantalla, EsGuia: true));
            if (SoloGuiasAyuda)
            {
                return guias.Where(resultado => CoincideAyuda(resultado, terminos)).ToArray();
            }

            return guias.Concat(operativas.Select(pantalla => new ResultadoAyuda(pantalla, EsGuia: false)))
                .Where(resultado => CoincideAyuda(resultado, terminos))
                .Take(20)
                .ToArray();
        }
    }

    private bool PuedeMostrarAyudaPara(IPantalla pantalla) =>
        EstaAutenticado && !SesionBloqueada && !ReferenceEquals(pantalla, _pantallaLogin)
        && Pantallas.Any(autorizada => ReferenceEquals(autorizada, pantalla));

    private static bool CoincideAyuda(ResultadoAyuda resultado, string[] terminos)
    {
        var temas = resultado.EsGuia ? GuiasEscritorio.Para(resultado.Pantalla)?.Temas : null;
        var texto = $"{resultado.Titulo} {resultado.Modulo} {temas}";
        return terminos.All(termino => CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            texto, termino, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
    }

    [RelayCommand]
    private void AbrirBusquedaAyuda(bool? carcasaHabilitada)
    {
        if (!EstaAutenticado || SesionBloqueada || carcasaHabilitada == false)
        {
            return;
        }

        AbrirListaAyuda(soloGuias: false);
    }

    [RelayCommand]
    private void AbrirAsistente()
    {
        if (!EstaAutenticado || SesionBloqueada)
        {
            return;
        }

        if (ComandoGuiaPagina is not null)
        {
            AbrirGuiaPantallaActiva();
            return;
        }

        AbrirListaAyuda(soloGuias: true);
    }

    private void AbrirListaAyuda(bool soloGuias)
    {
        ConsultaAyuda = string.Empty;
        SoloGuiasAyuda = soloGuias;
        MostrarGuiaAyuda = false;
        PantallaGuiaAyuda = null;
        MostrarAyudaEscritorio = true;
    }

    [RelayCommand]
    private void AbrirGuiaPantallaActiva()
    {
        if (MostrarPantallaActiva)
        {
            AbrirGuia(PantallaActiva);
        }
    }

    private void AbrirGuia(IPantalla? pantalla)
    {
        if (pantalla is null || !PuedeMostrarAyudaPara(pantalla) || GuiasEscritorio.Para(pantalla) is null)
        {
            return;
        }

        PantallaGuiaAyuda = pantalla;
        PasoAyuda = _avanceGuias.GetValueOrDefault(pantalla.GetType());
        MostrarGuiaAyuda = true;
        MostrarAyudaEscritorio = true;
    }

    [RelayCommand]
    private void ElegirResultadoAyuda(ResultadoAyuda? resultado)
    {
        if (resultado is null || !PuedeMostrarAyudaPara(resultado.Pantalla))
        {
            return;
        }

        if (resultado.EsGuia)
        {
            AbrirGuia(resultado.Pantalla);
        }
        else
        {
            CerrarAyuda();
            AbrirPantalla(resultado.Pantalla);
        }
    }

    [RelayCommand]
    private void IrAPantallaDesdeAyuda()
    {
        if (MostrarGuiaAyuda && PantallaGuiaAyuda is { } pantalla && PuedeMostrarAyudaPara(pantalla))
        {
            CerrarAyuda();
            AbrirPantalla(pantalla);
        }
    }

    partial void OnPasoAyudaChanged(int value)
    {
        if (PantallaGuiaAyuda is { } pantalla)
        {
            _avanceGuias[pantalla.GetType()] = value;
        }
    }

    [RelayCommand]
    private void RetrocederAyuda()
    {
        if (SesionBloqueada)
        {
            return;
        }

        if (AyudaPuedeRetroceder)
        {
            PasoAyuda--;
        }
    }

    [RelayCommand]
    private void AvanzarAyuda()
    {
        if (SesionBloqueada)
        {
            return;
        }

        if (AyudaPuedeAvanzar)
        {
            PasoAyuda++;
        }
    }

    [RelayCommand]
    private void CerrarAyuda()
    {
        MostrarAyudaEscritorio = false;
        MostrarGuiaAyuda = false;
        PantallaGuiaAyuda = null;
        ConsultaAyuda = string.Empty;
    }

    private void ActualizarAyudaAlCambiarPantallas()
    {
        if (PantallaGuiaAyuda is { } pantalla && !PuedeMostrarAyudaPara(pantalla))
        {
            CerrarAyuda();
        }

        NotificarDisponibilidadAyuda();
    }

    partial void OnEstaAutenticadoChanged(bool value)
    {
        if (!value)
        {
            DetenerControlInactividad();
            CerrarBusquedaGlobal();
            _contextoBusquedaGlobal = null;
            CerrarAyuda();
            _avanceGuias.Clear();
            PasoAyuda = 0;
        }

        NotificarDisponibilidadAyuda();
    }

    private void NotificarDisponibilidadAyuda()
    {
        OnPropertyChanged(nameof(ResultadosAyuda));
        OnPropertyChanged(nameof(AyudaSinResultados));
        OnPropertyChanged(nameof(ComandoGuiaPagina));
    }
}
