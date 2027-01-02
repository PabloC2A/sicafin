using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;

namespace SICAFIN.Escritorio;

/// <summary>
/// Calcula y aplica dimensiones responsivas a ventanas y diálogos de escritorio
/// a partir del área útil (<see cref="Screen.WorkingArea"/>) y el factor de escala DPI
/// del monitor donde se presentan.
/// </summary>
public static class AdaptadorPantallaVentana
{
    /// <summary>Ancho máximo ergonómico inicial (en DIPs) para pantallas amplias o 4K.</summary>
    public const double AnchoMaximoInicialPrincipalDip = 1440;

    /// <summary>Alto máximo ergonómico inicial (en DIPs) para pantallas amplias o 4K.</summary>
    public const double AltoMaximoInicialPrincipalDip = 900;

    /// <summary>Ancho mínimo objetivo (en DIPs) para la ventana principal cuando la pantalla lo permite.</summary>
    public const double AnchoMinimoObjetivoPrincipalDip = 800;

    /// <summary>Alto mínimo objetivo (en DIPs) para la ventana principal cuando la pantalla lo permite.</summary>
    public const double AltoMinimoObjetivoPrincipalDip = 560;

    /// <summary>Ancho (en DIPs) por debajo del cual conviene colapsar automáticamente la barra lateral.</summary>
    public const double UmbralColapsoBarraLateralDip = 1080;

    /// <summary>Ancho (en DIPs) a partir del cual se re-expande la barra lateral (histéresis).</summary>
    public const double UmbralExpansionBarraLateralDip = 1180;

    private const double UmbralPantallaCompactaAnchoDip = 1366;
    private const double UmbralPantallaCompactaAltoDip = 768;
    private const double ProporcionAnchoPrincipal = 0.92;
    private const double ProporcionAltoPrincipal = 0.90;
    private const double ProporcionMaximaDialogo = 0.88;
    private const double MargenSeguridadMinimoDip = 32;

    /// <summary>Resultado calculado de geometría adaptada para una ventana.</summary>
    public sealed record GeometriaVentanaAdaptada(
        double AnchoDip,
        double AltoDip,
        double AnchoMinimoDip,
        double AltoMinimoDip,
        PixelPoint PosicionCentrada,
        WindowState EstadoInicial,
        bool ColapsarBarraLateral);

    /// <summary>
    /// Calcula la geometría óptima de la ventana principal para un área de trabajo y escala DPI dados.
    /// </summary>
    public static GeometriaVentanaAdaptada CalcularParaVentanaPrincipal(PixelRect areaTrabajo, double escala)
    {
        var factorEscala = NormalizarEscala(escala);
        var anchoDisponibleDip = Math.Max(320, areaTrabajo.Width / factorEscala);
        var altoDisponibleDip = Math.Max(240, areaTrabajo.Height / factorEscala);

        var anchoMinimo = Math.Min(
            AnchoMinimoObjetivoPrincipalDip,
            Math.Max(320, Math.Floor(anchoDisponibleDip - MargenSeguridadMinimoDip)));
        var altoMinimo = Math.Min(
            AltoMinimoObjetivoPrincipalDip,
            Math.Max(240, Math.Floor(altoDisponibleDip - MargenSeguridadMinimoDip)));

        var esPantallaCompacta = anchoDisponibleDip <= UmbralPantallaCompactaAnchoDip
            || altoDisponibleDip <= UmbralPantallaCompactaAltoDip;

        var anchoObjetivo = Math.Min(
            AnchoMaximoInicialPrincipalDip,
            Math.Floor(anchoDisponibleDip * ProporcionAnchoPrincipal));
        var altoObjetivo = Math.Min(
            AltoMaximoInicialPrincipalDip,
            Math.Floor(altoDisponibleDip * ProporcionAltoPrincipal));

        var anchoFinal = Math.Clamp(anchoObjetivo, anchoMinimo, Math.Floor(anchoDisponibleDip));
        var altoFinal = Math.Clamp(altoObjetivo, altoMinimo, Math.Floor(altoDisponibleDip));

        var anchoFisico = (int)Math.Round(anchoFinal * factorEscala);
        var altoFisico = (int)Math.Round(altoFinal * factorEscala);
        var posX = areaTrabajo.X + Math.Max(0, (areaTrabajo.Width - anchoFisico) / 2);
        var posY = areaTrabajo.Y + Math.Max(0, (areaTrabajo.Height - altoFisico) / 2);

        var estadoInicial = esPantallaCompacta ? WindowState.Maximized : WindowState.Normal;
        var anchoEfectivo = esPantallaCompacta ? anchoDisponibleDip : anchoFinal;
        var colapsarBarra = anchoEfectivo < UmbralColapsoBarraLateralDip;

        return new GeometriaVentanaAdaptada(
            anchoFinal,
            altoFinal,
            anchoMinimo,
            altoMinimo,
            new PixelPoint(posX, posY),
            estadoInicial,
            colapsarBarra);
    }

    /// <summary>
    /// Calcula la geometría óptima para un diálogo modal o ventana auxiliar evitando desbordes en pantallas pequeñas.
    /// </summary>
    public static GeometriaVentanaAdaptada CalcularParaDialogo(
        PixelRect areaTrabajo,
        double escala,
        double anchoDeseadoDip,
        double altoDeseadoDip,
        double anchoMinimoDeseadoDip,
        double altoMinimoDeseadoDip)
    {
        var factorEscala = NormalizarEscala(escala);
        var anchoDisponibleDip = Math.Max(320, areaTrabajo.Width / factorEscala);
        var altoDisponibleDip = Math.Max(240, areaTrabajo.Height / factorEscala);

        var maxAnchoDip = Math.Max(300, Math.Floor(anchoDisponibleDip * ProporcionMaximaDialogo));
        var maxAltoDip = Math.Max(200, Math.Floor(altoDisponibleDip * ProporcionMaximaDialogo));

        var anchoMinimo = Math.Min(anchoMinimoDeseadoDip, maxAnchoDip);
        var altoMinimo = Math.Min(altoMinimoDeseadoDip, maxAltoDip);

        var anchoFinal = Math.Clamp(anchoDeseadoDip, anchoMinimo, maxAnchoDip);
        var altoFinal = Math.Clamp(altoDeseadoDip, altoMinimo, maxAltoDip);

        var anchoFisico = (int)Math.Round(anchoFinal * factorEscala);
        var altoFisico = (int)Math.Round(altoFinal * factorEscala);
        var posX = areaTrabajo.X + Math.Max(0, (areaTrabajo.Width - anchoFisico) / 2);
        var posY = areaTrabajo.Y + Math.Max(0, (areaTrabajo.Height - altoFisico) / 2);

        return new GeometriaVentanaAdaptada(
            anchoFinal,
            altoFinal,
            anchoMinimo,
            altoMinimo,
            new PixelPoint(posX, posY),
            WindowState.Normal,
            ColapsarBarraLateral: false);
    }

    /// <summary>Aplica las dimensiones y posición iniciales adaptadas a la ventana principal.</summary>
    public static GeometriaVentanaAdaptada? AplicarAVentanaPrincipal(Window ventana)
    {
        ArgumentNullException.ThrowIfNull(ventana);
        var pantalla = ResolverPantalla(ventana);
        if (pantalla is null)
        {
            return null;
        }

        var geo = CalcularParaVentanaPrincipal(pantalla.WorkingArea, pantalla.Scaling);
        ventana.MinWidth = geo.AnchoMinimoDip;
        ventana.MinHeight = geo.AltoMinimoDip;
        ventana.Width = geo.AnchoDip;
        ventana.Height = geo.AltoDip;
        ventana.Position = geo.PosicionCentrada;
        if (geo.EstadoInicial == WindowState.Maximized && ventana.WindowState == WindowState.Normal)
        {
            ventana.WindowState = WindowState.Maximized;
        }

        return geo;
    }

    /// <summary>
    /// Reajusta límites mínimos y evita que la ventana exceda el área de trabajo cuando se mueve a otro monitor.
    /// </summary>
    public static void ReajustarLimitesParaPantallaActual(Window ventana)
    {
        ArgumentNullException.ThrowIfNull(ventana);
        var pantalla = ResolverPantalla(ventana);
        if (pantalla is null)
        {
            return;
        }

        var geo = CalcularParaVentanaPrincipal(pantalla.WorkingArea, pantalla.Scaling);
        ventana.MinWidth = geo.AnchoMinimoDip;
        ventana.MinHeight = geo.AltoMinimoDip;

        if (ventana.WindowState != WindowState.Normal)
        {
            return;
        }

        var factorEscala = NormalizarEscala(pantalla.Scaling);
        var anchoMaximoDip = Math.Floor(pantalla.WorkingArea.Width / factorEscala);
        var altoMaximoDip = Math.Floor(pantalla.WorkingArea.Height / factorEscala);

        if (ventana.Width > anchoMaximoDip)
        {
            ventana.Width = Math.Max(geo.AnchoMinimoDip, anchoMaximoDip);
        }

        if (ventana.Height > altoMaximoDip)
        {
            ventana.Height = Math.Max(geo.AltoMinimoDip, altoMaximoDip);
        }
    }

    /// <summary>Aplica las dimensiones adaptadas a un diálogo o ventana secundaria.</summary>
    public static GeometriaVentanaAdaptada? AplicarADialogo(
        Window ventana,
        double anchoDeseadoDip,
        double altoDeseadoDip,
        double anchoMinimoDeseadoDip,
        double altoMinimoDeseadoDip)
    {
        ArgumentNullException.ThrowIfNull(ventana);
        var pantalla = ResolverPantalla(ventana);
        if (pantalla is null)
        {
            return null;
        }

        var geo = CalcularParaDialogo(
            pantalla.WorkingArea,
            pantalla.Scaling,
            anchoDeseadoDip,
            altoDeseadoDip,
            anchoMinimoDeseadoDip,
            altoMinimoDeseadoDip);

        ventana.MinWidth = geo.AnchoMinimoDip;
        ventana.MinHeight = geo.AltoMinimoDip;
        ventana.Width = geo.AnchoDip;
        ventana.Height = geo.AltoDip;
        return geo;
    }

    private static Screen? ResolverPantalla(Window ventana)
    {
        var pantallas = ventana.Screens;
        if (pantallas is null)
        {
            return null;
        }

        return pantallas.ScreenFromWindow(ventana)
            ?? pantallas.ScreenFromPoint(ventana.Position)
            ?? pantallas.Primary;
    }

    private static double NormalizarEscala(double escala) =>
        double.IsFinite(escala) && escala > 0.25 ? escala : 1.0;
}
