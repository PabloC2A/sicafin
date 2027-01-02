using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Diseno;

namespace SICAFIN.Escritorio.Controles.Dialogos;

public sealed partial class CapaAsistenteGuiado
{
    private const double MargenVentana = 16;
    private const double MargenObjetivo = 6;
    private const double GrosorHalo = 1.5;
    private const double SeparacionFlecha = 14;
    private const double AltoMinimoZona = 150;
    private Control? _objetivo;
    private bool _objetivoAlternativo;
    private IReadOnlyList<ScrollViewer> _desplazadores = [];
    private Rect _ultimoRectanguloObjetivo;

    private void ResolverObjetivo()
    {
        _objetivoAlternativo = false;
        if (_modelo is not { MostrarGuiaAyuda: true } modelo)
        {
            CambiarObjetivo(null);
            return;
        }

        var objetivo = BuscarObjetivoSolicitado(modelo);
        if (objetivo is null)
        {
            objetivo = BuscarEncabezadoPagina();
            _objetivoAlternativo = objetivo is not null;
        }

        CambiarObjetivo(objetivo);
        objetivo?.BringIntoView();
    }

    private Control? BuscarObjetivoSolicitado(MainWindowViewModel modelo)
    {
        var nombreRegion = modelo.RegionPasoAsistente switch
        {
            "Cabecera" => "BarraSuperiorPrincipal",
            "Lateral" => "BarraLateralPrincipal",
            _ => "ContenidoPantalla"
        };
        if (_ventana?.FindControl<Control>(nombreRegion) is not { } region)
        {
            return null;
        }

        var visibles = EnumerarControles(region).Where(c => c.IsEffectivelyVisible);
        var ancla = modelo.AnclaPasoAsistente;
        var nombre = modelo.NombreObjetivoPasoAsistente ?? modelo.TituloPasoAyuda;
        var objetivo = string.IsNullOrWhiteSpace(ancla)
            ? null
            : visibles.FirstOrDefault(c => c.Name == ancla);

        return objetivo ?? visibles.FirstOrDefault(c =>
            EsInteractivo(c) && AutomationProperties.GetName(c) == nombre);
    }

    private Control? BuscarEncabezadoPagina()
    {
        if (_ventana?.FindControl<Control>("ContenidoPantalla") is not { } contenido)
        {
            return null;
        }

        var encabezado = EnumerarControles(contenido).OfType<EncabezadoPagina>()
            .FirstOrDefault(c => c.IsEffectivelyVisible);

        return encabezado?.FindControl<TextBlock>("TextoTitulo") is { IsEffectivelyVisible: true } titulo
            ? titulo
            : encabezado;
    }

    private static IEnumerable<Control> EnumerarControles(Control region) =>
        region.GetVisualDescendants().OfType<Control>().Prepend(region);

    private static bool EsInteractivo(Control control) =>
        control is Button or TextBox or ComboBox or NumericUpDown or CalendarDatePicker or DatePicker or TabItem
        || control.Focusable;

    private void CambiarObjetivo(Control? objetivo)
    {
        if (ReferenceEquals(_objetivo, objetivo))
        {
            return;
        }

        if (_objetivo is not null)
        {
            _objetivo.SizeChanged -= AlCambiarTamano;
        }

        foreach (var desplazador in _desplazadores)
        {
            desplazador.ScrollChanged -= AlDesplazar;
        }

        _objetivo = objetivo;
        _ultimoRectanguloObjetivo = default;
        _desplazadores = objetivo?.GetVisualAncestors().OfType<ScrollViewer>().ToArray() ?? [];
        if (_objetivo is not null)
        {
            _objetivo.SizeChanged += AlCambiarTamano;
        }

        foreach (var desplazador in _desplazadores)
        {
            desplazador.ScrollChanged += AlDesplazar;
        }
    }

    private void AlDesplazar(object? sender, ScrollChangedEventArgs e) => SolicitarPosicion();

    private void AlActualizarLayout(object? sender, EventArgs e)
    {
        if (!IsEffectivelyVisible || _posicionPendiente || _modelo is not { MostrarGuiaAyuda: true } modelo)
        {
            return;
        }

        if (_objetivo is null || _objetivo is not { IsEffectivelyVisible: true } || !_objetivo.IsAttachedToVisualTree()
            || ((_objetivoAlternativo || (modelo.AnclaPasoAsistente is { } ancla && _objetivo.Name != ancla))
                && BuscarObjetivoSolicitado(modelo) is { } preferido && !ReferenceEquals(preferido, _objetivo)))
        {
            SolicitarPosicion(resolver: true);
        }
        else if (ObtenerRectanguloObjetivo(_objetivo) != _ultimoRectanguloObjetivo)
        {
            SolicitarPosicion();
        }
    }

    private Rect ObtenerRectanguloObjetivo(Control? objetivo)
    {
        if (objetivo is not { IsEffectivelyVisible: true } || !objetivo.IsAttachedToVisualTree()
            || objetivo.TranslatePoint(default, LienzoAsistente) is not { } origen)
        {
            return default;
        }

        var rectangulo = new Rect(origen, objetivo.Bounds.Size).Intersect(new Rect(Bounds.Size));
        foreach (var visor in objetivo.GetVisualAncestors().OfType<ScrollContentPresenter>())
        {
            if (visor.TranslatePoint(default, LienzoAsistente) is { } origenVisor)
            {
                rectangulo = rectangulo.Intersect(new Rect(origenVisor, visor.Bounds.Size));
            }
        }

        return rectangulo.Width > 0 && rectangulo.Height > 0
            ? rectangulo.Inflate(MargenObjetivo).Intersect(new Rect(Bounds.Size))
            : default;
    }

    private void Posicionar()
    {
        var ancho = Bounds.Width;
        var alto = Bounds.Height;
        if (ancho <= MargenVentana * 2 || alto <= MargenVentana * 2)
        {
            return;
        }

        var enPaso = _modelo?.MostrarGuiaAyuda == true;
        var anchoTarjeta = Math.Min(enPaso ? 400 : 820, ancho - 2 * MargenVentana);
        var hueco = enPaso ? ObtenerRectanguloObjetivo(_objetivo) : default;
        _ultimoRectanguloObjetivo = hueco;

        // Un ancla que ocupa la zona entera no deja lugar a la explicación.
        // Se conserva el encabezado como referencia, nunca se recorta arbitrariamente el control.
        if (TieneArea(hueco) && EspacioArriba(hueco) < AltoMinimoZona && EspacioAbajo(hueco, alto) < AltoMinimoZona)
        {
            hueco = ObtenerRectanguloObjetivo(BuscarEncabezadoPagina());
        }

        var hayHueco = TieneArea(hueco) && (EspacioArriba(hueco) >= AltoMinimoZona || EspacioAbajo(hueco, alto) >= AltoMinimoZona);
        DibujarVelo(ancho, alto, hayHueco ? hueco : default);
        if (!hayHueco)
        {
            var altura = MedirTarjeta(anchoTarjeta, alto - 2 * MargenVentana);
            Canvas.SetLeft(TarjetaExplicacion, (ancho - anchoTarjeta) / 2);
            Canvas.SetTop(TarjetaExplicacion, (alto - altura) / 2);
            FlechaAsistente.IsVisible = false;
            return;
        }

        var espacioArriba = EspacioArriba(hueco);
        var espacioAbajo = EspacioAbajo(hueco, alto);
        var alturaNatural = MedirTarjeta(anchoTarjeta, alto - 2 * MargenVentana);
        var arriba = espacioArriba >= alturaNatural
            || (espacioAbajo < alturaNatural && espacioArriba > espacioAbajo);
        var alturaTarjeta = MedirTarjeta(anchoTarjeta, arriba ? espacioArriba : espacioAbajo);
        var izquierda = Math.Clamp(hueco.Center.X - anchoTarjeta / 2, MargenVentana,
            ancho - MargenVentana - anchoTarjeta);
        var superior = arriba ? hueco.Top - SeparacionFlecha - alturaTarjeta : hueco.Bottom + SeparacionFlecha;
        Canvas.SetLeft(TarjetaExplicacion, izquierda);
        Canvas.SetTop(TarjetaExplicacion, superior);
        DibujarFlecha(hueco, izquierda, superior, anchoTarjeta, alturaTarjeta, arriba);
    }

    private static bool TieneArea(Rect rectangulo) => rectangulo.Width > 0 && rectangulo.Height > 0;

    private static double EspacioArriba(Rect hueco) => Math.Max(0, hueco.Top - MargenVentana - SeparacionFlecha);

    private static double EspacioAbajo(Rect hueco, double alto) =>
        Math.Max(0, alto - MargenVentana - hueco.Bottom - SeparacionFlecha);

    private double MedirTarjeta(double ancho, double altoMaximo)
    {
        TarjetaExplicacion.Width = ancho;
        TarjetaExplicacion.MaxHeight = altoMaximo;
        TarjetaExplicacion.Measure(new Size(ancho, altoMaximo));
        return Math.Min(TarjetaExplicacion.DesiredSize.Height, altoMaximo);
    }

    private void DibujarVelo(double ancho, double alto, Rect hueco)
    {
        MarcoObjetivo.IsVisible = TieneArea(hueco);
        HaloObjetivo.IsVisible = MarcoObjetivo.IsVisible;
        if (!MarcoObjetivo.IsVisible)
        {
            ColocarRectangulo(VeloSuperior, new Rect(0, 0, ancho, alto));
            ColocarRectangulo(VeloInferior, default);
            ColocarRectangulo(VeloIzquierdo, default);
            ColocarRectangulo(VeloDerecho, default);
            return;
        }

        ColocarRectangulo(VeloSuperior, new Rect(0, 0, ancho, hueco.Top));
        ColocarRectangulo(VeloInferior, new Rect(0, hueco.Bottom, ancho, alto - hueco.Bottom));
        ColocarRectangulo(VeloIzquierdo, new Rect(0, hueco.Top, hueco.Left, hueco.Height));
        ColocarRectangulo(VeloDerecho, new Rect(hueco.Right, hueco.Top, ancho - hueco.Right, hueco.Height));
        ColocarRectangulo(HaloObjetivo, hueco.Inflate(GrosorHalo));
        ColocarRectangulo(MarcoObjetivo, hueco);
    }

    private static void ColocarRectangulo(Control control, Rect rectangulo)
    {
        Canvas.SetLeft(control, rectangulo.X);
        Canvas.SetTop(control, rectangulo.Y);
        control.Width = Math.Max(0, rectangulo.Width);
        control.Height = Math.Max(0, rectangulo.Height);
    }

    private void DibujarFlecha(Rect hueco, double izquierda, double superior, double ancho, double alto, bool arriba)
    {
        const double semibase = 10;
        const double borde = 20;
        var punta = hueco.Center.X;
        var centroBase = izquierda + Math.Clamp(punta - izquierda, borde, ancho - borde);
        var origenX = Math.Min(centroBase - semibase, punta);
        var inicioBase = centroBase - semibase - origenX;
        var finBase = centroBase + semibase - origenX;
        const double alturaFlecha = SeparacionFlecha + 1;
        var baseY = arriba ? 0 : alturaFlecha;
        var puntaY = arriba ? alturaFlecha : 0;
        FlechaAsistente.Points = new Points
        {
            new Point(inicioBase, baseY),
            new Point(punta - origenX, puntaY),
            new Point(finBase, baseY)
        };
        Canvas.SetLeft(FlechaAsistente, origenX);
        Canvas.SetTop(FlechaAsistente, arriba ? superior + alto - 1 : superior - SeparacionFlecha);
        FlechaAsistente.IsVisible = true;
    }
}
