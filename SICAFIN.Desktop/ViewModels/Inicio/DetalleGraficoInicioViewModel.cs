using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;

namespace SICAFIN.Desktop.ViewModels.Inicio;

public sealed record FilaDetalleGrafico(string Periodo, string Valor, string Salidas = "", string Neto = "");

internal enum SerieInicio { Altas, Desembolsos, Flujo }

public sealed partial class DetalleGraficoInicioViewModel : ViewModelBase
{
    private readonly NavigationStore _navegacion;
    private readonly InicioViewModel _inicio;
    private readonly SerieInicio _serie;
    public string Titulo { get; }
    public string Subtitulo { get; }
    public string EncabezadoValor { get; }
    public string ResumenFilas => Filas.Length == 1 ? "1 período" : $"{Filas.Length.ToString("N0", CultureInfo.InvariantCulture)} períodos";
    public string AyudaPeriodo { get; }
    public bool EsFlujo { get; }
    public FilaDetalleGrafico[] Filas { get; }
    public bool SinFilas => Filas.Length == 0;

    internal DetalleGraficoInicioViewModel(NavigationStore navegacion, InicioViewModel inicio, SerieInicio serie)
    {
        _navegacion = navegacion;
        _inicio = inicio;
        _serie = serie;
        EsFlujo = serie == SerieInicio.Flujo;
        (Titulo, Subtitulo, EncabezadoValor) = serie switch
        {
            SerieInicio.Altas => ("Altas de socios", inicio.PeriodoAplicado, "Altas"),
            SerieInicio.Desembolsos => ("Desembolsos por mes", "Últimos 12 meses · USD", "Capital"),
            _ => ("Flujo de caja del período", $"{inicio.PeriodoDatosFlujo} · {inicio.AgrupacionFlujo} · USD", "Entradas")
        };
        AyudaPeriodo = serie switch
        {
            SerieInicio.Altas => "El período se agrupa por semanas o meses.",
            SerieInicio.Desembolsos => "El mes actual incluye los desembolsos registrados hasta hoy.",
            _ => "Inicio resume como máximo los últimos 365 días de caja."
        };
        Filas = (serie switch
        {
            SerieInicio.Altas => inicio.PuntosAltas.Select(p => new FilaDetalleGrafico(p.Detalle ?? p.Etiqueta, p.TextoValor)),
            SerieInicio.Desembolsos => inicio.Complementarios.Desembolsos.Select(p => new FilaDetalleGrafico(p.Detalle ?? p.Etiqueta, p.TextoValor)),
            _ => inicio.FlujoComparativo.Select(p => new FilaDetalleGrafico(p.PeriodoDetalle ?? p.Periodo, Dinero(p.Entradas), Dinero(p.Salidas), Dinero(p.Neto)))
        }).Reverse().ToArray();
    }
    private static string Dinero(decimal valor) => "$" + valor.ToString("N2", CultureInfo.InvariantCulture);

    protected override void AlActivar()
    {
        _inicio.PropertyChanged += CambioInicio;
        if (_serie == SerieInicio.Desembolsos) _inicio.Complementarios.PropertyChanged += CambioDesembolsos;
    }

    protected override void AlDesactivar()
    {
        _inicio.PropertyChanged -= CambioInicio;
        if (_serie == SerieInicio.Desembolsos) _inicio.Complementarios.PropertyChanged -= CambioDesembolsos;
    }

    private void CambioInicio(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InicioViewModel.BloquesVisibles)
            || _serie == SerieInicio.Altas && e.PropertyName == nameof(InicioViewModel.PuntosAltas)
            || _serie == SerieInicio.Flujo && e.PropertyName == nameof(InicioViewModel.FlujoComparativo))
            Cerrar();
    }

    private void CambioDesembolsos(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DatosComplementariosInicio.Desembolsos)) Cerrar();
    }
    internal bool PerteneceA(InicioViewModel inicio) => ReferenceEquals(_inicio, inicio);

    [RelayCommand]
    private void Cerrar()
    {
        if (ReferenceEquals(_navegacion.CurrentModalViewModel, this)) _navegacion.CloseModal();
    }
}
