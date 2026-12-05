using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.D12;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaNormativaViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarDrawerActivacion), nameof(MostrarFormularioCambio), nameof(MostrarFechaCambio))]
    [NotifyPropertyChangedFor(nameof(MostrarTasaCambio), nameof(EsRetiro), nameof(TituloCambio), nameof(EtiquetaFechaCambio))]
    public partial AccionProductoAhorro? AccionCambio { get; private set; }

    [ObservableProperty] public partial FilaProductoAhorro? ProductoCambio { get; private set; }
    [ObservableProperty] public partial string? ResolucionCambio { get; set; }
    [ObservableProperty] public partial DateTimeOffset? FechaCambio { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarFechaCambio))]
    public partial bool IndicarFechaRetiro { get; set; }
    [ObservableProperty] public partial string? TasaCambio { get; set; }
    [ObservableProperty] public partial string? RiesgosEvaluacion { get; set; }
    [ObservableProperty] public partial string? NivelEvaluacion { get; set; }
    [ObservableProperty] public partial string? ControlesEvaluacion { get; set; }
    [ObservableProperty] public partial DateTimeOffset? FechaEvaluacion { get; set; }
    [ObservableProperty] public partial string? ResolucionEvaluacion { get; set; }

    public IReadOnlyList<string> NivelesEvaluacion { get; } = ["BAJO", "MEDIO", "ALTO"];
    public bool MostrarDrawerActivacion => AccionCambio == AccionProductoAhorro.Activar && ProductoCambio is { TieneEvaluacion: false };
    public bool MostrarFormularioCambio => AccionCambio is not null;
    public bool MostrarTasaCambio => AccionCambio == AccionProductoAhorro.FijarTasa;
    public bool EsRetiro => AccionCambio == AccionProductoAhorro.Retirar;
    public bool MostrarFechaCambio => MostrarTasaCambio || (EsRetiro && IndicarFechaRetiro);
    public string EtiquetaFechaCambio => EsRetiro ? "Vigente hasta *" : "Vigente desde *";
    public string TituloCambio => AccionCambio switch
    {
        AccionProductoAhorro.Activar => "Activar producto",
        AccionProductoAhorro.Suspender => "Suspender producto",
        AccionProductoAhorro.Retirar => "Retirar producto",
        AccionProductoAhorro.FijarTasa => "Fijar tasa",
        _ => string.Empty,
    };

    [RelayCommand]
    private void Activar(FilaProductoAhorro? fila) => AbrirCambio(fila, AccionProductoAhorro.Activar);

    [RelayCommand]
    private void Suspender(FilaProductoAhorro? fila) => AbrirCambio(fila, AccionProductoAhorro.Suspender);

    [RelayCommand]
    private void Retirar(FilaProductoAhorro? fila) => AbrirCambio(fila, AccionProductoAhorro.Retirar);

    [RelayCommand]
    private void FijarTasa(FilaProductoAhorro? fila) => AbrirCambio(fila, AccionProductoAhorro.FijarTasa);

    private void AbrirCambio(FilaProductoAhorro? fila, AccionProductoAhorro accion)
    {
        if (!PuedeEditar || MostrarEditorProducto || AccionCambio is not null || fila is null ||
            !Productos.Contains(fila) || !Admite(fila, accion))
        {
            return;
        }

        Mensaje = null;
        ProductoCambio = fila;
        AccionCambio = accion;
    }

    [RelayCommand]
    private void CancelarCambio()
    {
        if (!Ocupado)
        {
            LimpiarCambio();
            Mensaje = null;
        }
    }

    [RelayCommand]
    private Task ConfirmarCambioAsync(CancellationToken ct)
    {
        if (!PuedeEditar || ProductoCambio is not { } fila || AccionCambio is not { } accion ||
            !Productos.Contains(fila) || !Admite(fila, accion) || PrepararCambio(fila, accion) is not { } datos)
        {
            return Task.CompletedTask;
        }

        var (captura, evaluacion) = datos;
        return EjecutarEscrituraPersonalizadaAsync(captura.Operacion,
            CrearEnvioCambio(captura, evaluacion), CrearVerificadorCambio(captura),
            ProcesarCambioAsync, ct);
    }

    private (CapturaCambio Captura, EvaluacionRiesgoProductoDatos? Evaluacion)? PrepararCambio(
        FilaProductoAhorro fila, AccionProductoAhorro accion)
    {
        if (!Guid.TryParseExact(ResolucionCambio?.Trim(), "D", out var resolucion) || resolucion == Guid.Empty)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el UUID de la resolución aprobada.");
            return null;
        }

        if (accion == AccionProductoAhorro.Retirar && IndicarFechaRetiro && FechaCambio is null)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la fecha de fin que indicó, o desmarque la opción para usar la fecha del servicio.");
            return null;
        }

        long tasa = 0;
        if (accion == AccionProductoAhorro.FijarTasa &&
            (FechaCambio is null || !ConvertirExacto(TasaCambio, 10_000, out tasa)))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese una fecha de vigencia y una tasa anual válida con hasta cuatro decimales.");
            return null;
        }

        EvaluacionRiesgoProductoDatos? evaluacion = null;
        if (accion == AccionProductoAhorro.Activar && !fila.TieneEvaluacion)
        {
            var riesgos = RiesgosEvaluacion?.Trim();
            var controles = ControlesEvaluacion?.Trim();
            var resolucionEvaluacion = Guid.Empty;
            if (string.IsNullOrWhiteSpace(riesgos) || string.IsNullOrWhiteSpace(controles) ||
                NivelEvaluacion is not { } nivel || !NivelesEvaluacion.Contains(nivel) || FechaEvaluacion is null ||
                (!string.IsNullOrWhiteSpace(ResolucionEvaluacion) &&
                    (!Guid.TryParseExact(ResolucionEvaluacion.Trim(), "D", out resolucionEvaluacion) || resolucionEvaluacion == Guid.Empty)))
            {
                PublicarAviso(TipoNotificacion.Error,
                    "Complete los riesgos, nivel, controles y fecha de evaluación. Si indica una resolución propia, ingrese su UUID.");
                return null;
            }

            evaluacion = new EvaluacionRiesgoProductoDatos
            {
                RiesgosIdentificados = riesgos, NivelRiesgo = nivel, Controles = controles, Fecha = FechaIso(FechaEvaluacion),
                ResolucionId = resolucionEvaluacion == Guid.Empty ? string.Empty : resolucionEvaluacion.ToString("D"),
            };
        }

        var fecha = MostrarFechaCambio ? FechaIso(FechaCambio) : string.Empty;
        return (new CapturaCambio(accion, fila.ProductoId, fila.ComponenteId, resolucion, tasa, fecha), evaluacion);
    }

    private static bool Admite(FilaProductoAhorro fila, AccionProductoAhorro accion) => accion switch
    {
        AccionProductoAhorro.Activar => fila.PuedeActivar,
        AccionProductoAhorro.Suspender => fila.PuedeSuspender,
        AccionProductoAhorro.Retirar => fila.PuedeRetirar,
        AccionProductoAhorro.FijarTasa => fila.PuedeFijarTasa,
        _ => false,
    };

    private void LimpiarCambio()
    {
        AccionCambio = null;
        ProductoCambio = null;
        ResolucionCambio = TasaCambio = RiesgosEvaluacion = NivelEvaluacion = ControlesEvaluacion = ResolucionEvaluacion = null;
        FechaCambio = FechaEvaluacion = null;
        IndicarFechaRetiro = false;
    }

    private static string FechaIso(DateTimeOffset? fecha) => fecha?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;
}

public enum AccionProductoAhorro
{
    Activar,
    Suspender,
    Retirar,
    FijarTasa,
}
