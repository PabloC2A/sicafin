using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Shell;

namespace SICAFIN.Desktop.ViewModels.Inicio;

public sealed record ErrorBloqueInicio(BloqueInicio Bloque, string Mensaje);

public sealed partial class InicioViewModel
{
    private readonly ObservadorSesion _observadorSesion;
    private readonly HashSet<BloqueInicio> _denegados = [];
    private readonly HashSet<BloqueInicio> _cargados = [];
    private readonly Dictionary<BloqueInicio, string> _errores = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VerTurno), nameof(VerProyeccion), nameof(VerSocios), nameof(VerMora),
        nameof(VerResumen), nameof(VerFlujo), nameof(VerRanking), nameof(VerPeriodo), nameof(VerIndicadores), nameof(VerVencimientos),
        nameof(VerSupervisionCaja), nameof(VerIndicadoresOperativos),
        nameof(VerDetalleKpi), nameof(VerRankingCargado), nameof(VerFinanzas), nameof(VerComplementos), nameof(HayBloques), nameof(MostrarInicioVacio))]
    private IReadOnlyList<BloqueInicio> _bloquesVisibles = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarErrorGeneral))]
    private IReadOnlyList<ErrorBloqueInicio> _erroresBloques = [];

    public bool VerTurno => Mostrar(BloqueInicio.Turno);
    public bool VerProyeccion => VerTurno && (Mostrar(BloqueInicio.Proyeccion) || CargandoProyeccion && Visible(BloqueInicio.Proyeccion));
    public bool VerSocios => Mostrar(BloqueInicio.Socios);
    public bool VerMora => Mostrar(BloqueInicio.Mora);
    public bool VerResumen => Mostrar(BloqueInicio.Resumen);
    public bool VerFlujo => Mostrar(BloqueInicio.Flujo);
    public bool VerRanking => Visible(BloqueInicio.Ranking);
    public bool VerPeriodo => Visible(BloqueInicio.Socios) || Visible(BloqueInicio.Flujo);
    public bool VerIndicadores => VerSocios || VerMora || VerResumen;
    public bool VerDetalleKpi => VerSocios || VerMora;
    public bool VerRankingCargado => VerRanking && Complementarios.MostrarMayoresAhorros;
    public string ProporcionSociosEnMora => VerSocios && VerMora ? $"{SociosEnMora} del padrón" : string.Empty;
    public bool MostrarErrorGeneral => HayErrorConsulta && ErroresBloques.Count == 0;
    public bool VerFinanzas => VerMora || VerFlujo;
    public bool VerComplementos => VerRankingCargado || VerResumen;
    public bool HayBloques => BloquesVisibles.Count != 0;
    public bool HayAlertas => Alertas.Length > 0;

    private bool Mostrar(BloqueInicio bloque) => Visible(bloque) && !_errores.ContainsKey(bloque);

    private bool Visible(BloqueInicio bloque) => BloquesVisibles.Contains(bloque);

    private bool PuedeNavegar(string ruta)
        => !TokenVida.IsCancellationRequested && _sesion.Autenticado
            && PermisosPorRuta.PuedeNavegar(ruta, _sesion.Tiene);

    private void Navegar(string ruta)
    {
        if (PuedeNavegar(ruta)) _navigationStore.SolicitarNavegacion(ruta);
    }

    protected override void AlActivar() => _observadorSesion.Iniciar();
    protected override void AlDesactivar()
    {
        _observadorSesion.Detener();
        CerrarDetalle();
    }

    public bool MostrarInicioVacio => !HayBloques;

    private void ActualizarBloques()
    {
        BloquesVisibles = CatalogoInicio.Bloques
            .Where(b => _sesion.Tiene(b.Permiso) && !_denegados.Contains(b.Bloque)
                && (b.Bloque != BloqueInicio.Proyeccion || !_denegados.Contains(BloqueInicio.Turno)))
            .Select(b => b.Bloque).ToArray();
    }

    private void ActualizarErrores()
    {
        ErroresBloques = _errores.Select(e => new ErrorBloqueInicio(e.Key, e.Value)).ToArray();
        ErrorConsulta = _errores.Values.FirstOrDefault();
        ActualizarBloques();
    }

    private void CambiarSesion()
    {
        CerrarDetalle();
        ++_revisionConsulta;
        _consultaEnCurso?.Cancel();
        CargandoProyeccion = false;
        CargandoFlujo = false;
        CargandoVencimientos = false;
        FinalizarOperacionCancelada();
        _denegados.Clear();
        _cargados.Clear();
        _errores.Clear();
        foreach (var (bloque, _) in CatalogoInicio.Bloques) LimpiarBloque(bloque);
        ActualizarErrores();
        ActualizarIndicadores();
        Inicializar(_sesion.Sesion?.Nombres ?? string.Empty, _sesion.Rol);
        if (HayBloques) IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    private void LimpiarBloque(BloqueInicio bloque)
    {
        switch (bloque)
        {
            case BloqueInicio.Turno: TurnoActivo = null; break;
            case BloqueInicio.Proyeccion: Complementarios.ProyeccionNoDisponible("Información no disponible."); break;
            case BloqueInicio.Socios: _gruposSocios = []; break;
            case BloqueInicio.Mora: _filasMora = []; break;
            case BloqueInicio.Resumen: Complementarios.NoDisponible("Información no disponible."); break;
            case BloqueInicio.Flujo:
                _flujoPorDia = [];
                TieneFlujo = false;
                FlujoIngresos = FlujoEgresos = FlujoNeto = "$0";
                break;
            case BloqueInicio.Ranking: Complementarios.RetirarMayoresAhorros(); break;
            case BloqueInicio.Vencimientos: CuotasProximas = SinDato; DetalleCuotasProximas = string.Empty; break;
            case BloqueInicio.SupervisionCaja: TurnosAbiertosSupervision = SinDato; DetalleSupervisionCaja = string.Empty; break;
        }
    }
}
