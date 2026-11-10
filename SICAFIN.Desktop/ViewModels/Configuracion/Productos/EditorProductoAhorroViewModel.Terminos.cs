using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Application.Productos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public sealed partial class EditorProductoAhorroViewModel
{
    private TerminosAhorroDto? _terminosOriginales;
    private InactividadAhorroDto? _inactividadOriginal;
    public IReadOnlyList<string> Capitalizaciones { get; } = ["Diaria", "Mensual", "Trimestral", "Semestral", "Anual"];
    private static readonly IReadOnlyList<string> TodosLosPeriodosAbono = ["Diario", "Mensual", "Trimestral", "Semestral", "Anual", "AniversarioMensual", "AniversarioTrimestral", "AniversarioSemestral", "AniversarioAnual"];
    private static readonly IReadOnlyList<string> PeriodosAbonoDeposito = ["Mensual", "Trimestral", "Semestral", "Anual", "AniversarioMensual", "AniversarioTrimestral", "AniversarioSemestral", "AniversarioAnual"];
    public IReadOnlyList<string> PeriodosAbonoDisponibles => EsProductoVista ? TodosLosPeriodosAbono : PeriodosAbonoDeposito;
    public IReadOnlyList<string> MetodosSaldo { get; } = ["SaldoDiario", "SaldoPromedioDiario"];
    public IReadOnlyList<int> BasesInteres { get; } = [360, 364, 365];
    public IReadOnlyList<string> UnidadesBloqueo { get; } = ["Dias", "Semanas", "Meses", "Anios"];

    public bool EsProductoVista => NuevoAhorroTipo == "Vista";

    [ObservableProperty] private string _capitalizacion = "Mensual";
    [ObservableProperty] private string _periodoAbono = "Mensual";
    [ObservableProperty] private string _metodoSaldo = "SaldoDiario";
    [ObservableProperty] private int _diasDelAnio = 365;
    [ObservableProperty] private int? _bloqueoFrecuencia;
    [ObservableProperty] private string _bloqueoUnidad = "Meses";
    [ObservableProperty] private bool _comisionRetiroEnTransferencias;
    [ObservableProperty] private bool _permiteSobregiro;
    [ObservableProperty] private decimal? _limiteSobregiro;
    [ObservableProperty] private decimal? _tasaSobregiroAnual;
    [ObservableProperty] private decimal? _saldoMinimoInteresSobregiro;
    [ObservableProperty] private bool _exigeSaldoMinimo;
    [ObservableProperty] private decimal? _saldoMinimoRequerido;
    [ObservableProperty] private bool _permiteGravamen;
    [ObservableProperty] private decimal? _limiteGravamen;
    [ObservableProperty] private decimal? _saldoMinimoParaInteres;
    [ObservableProperty] private bool _seguimientoInactividad;
    [ObservableProperty] private int? _diasAInactiva;
    [ObservableProperty] private int? _diasADormida;
    [ObservableProperty] private int? _diasAAbandono;

    partial void OnNuevoAhorroTipoChanged(string value)
    {
        if (!EsProductoVista && PeriodoAbono == "Diario")
            PeriodoAbono = "Mensual";
        OnPropertyChanged(nameof(EsProductoVista));
        OnPropertyChanged(nameof(PeriodosAbonoDisponibles));
    }

    private void PrepararTerminosNuevo()
    {
        Capitalizacion = "Mensual";
        PeriodoAbono = "Mensual";
        MetodoSaldo = "SaldoDiario";
        DiasDelAnio = 365;
        BloqueoFrecuencia = null;
        BloqueoUnidad = "Meses";
        ComisionRetiroEnTransferencias = false;
        PermiteSobregiro = false;
        LimiteSobregiro = 0m;
        TasaSobregiroAnual = 0m;
        SaldoMinimoInteresSobregiro = 0m;
        ExigeSaldoMinimo = false;
        SaldoMinimoRequerido = 0m;
        PermiteGravamen = false;
        LimiteGravamen = 0m;
        SaldoMinimoParaInteres = 0m;
        SeguimientoInactividad = false;
        DiasAInactiva = null;
        DiasADormida = null;
        DiasAAbandono = null;
        _terminosOriginales = CrearTerminos();
        _inactividadOriginal = CrearInactividad();
    }

    private void PrepararTerminosEdicion(ProductoAhorroDto item)
    {
        var t = item.Terminos;
        Capitalizacion = t?.Capitalizacion ?? "Mensual";
        PeriodoAbono = t?.Abono ?? "Mensual";
        MetodoSaldo = t?.MetodoSaldo ?? "SaldoDiario";
        DiasDelAnio = t?.DiasDelAnio ?? 365;
        BloqueoFrecuencia = t?.BloqueoFrecuencia;
        BloqueoUnidad = t?.BloqueoUnidad ?? "Meses";
        ComisionRetiroEnTransferencias = t?.ComisionRetiroEnTransferencias == true;
        PermiteSobregiro = t?.PermiteSobregiro == true;
        LimiteSobregiro = t?.LimiteSobregiro ?? 0m;
        TasaSobregiroAnual = t?.TasaSobregiroAnual ?? 0m;
        SaldoMinimoInteresSobregiro = t?.SaldoMinimoInteresSobregiro ?? 0m;
        ExigeSaldoMinimo = t?.ExigeSaldoMinimo == true;
        SaldoMinimoRequerido = t?.SaldoMinimoRequerido ?? 0m;
        PermiteGravamen = t?.PermiteGravamen == true;
        LimiteGravamen = t?.LimiteGravamen ?? 0m;
        SaldoMinimoParaInteres = t?.SaldoMinimoParaInteres ?? 0m;
        SeguimientoInactividad = item.Inactividad?.SeguimientoActivo == true;
        DiasAInactiva = item.Inactividad?.DiasAInactiva;
        DiasADormida = item.Inactividad?.DiasADormida;
        DiasAAbandono = item.Inactividad?.DiasAAbandono;
        _terminosOriginales = CrearTerminos();
        _inactividadOriginal = CrearInactividad();
    }

    private bool TerminosSinCambios() => CrearTerminos() == _terminosOriginales
        && CrearInactividad() == _inactividadOriginal;

    private TerminosAhorroDto CrearTerminos() => new(
        Capitalizacion,
        PeriodoAbono,
        MetodoSaldo,
        DiasDelAnio,
        BloqueoFrecuencia is > 0 ? BloqueoFrecuencia : null,
        BloqueoFrecuencia is > 0 ? BloqueoUnidad : null,
        EsProductoVista && ComisionRetiroEnTransferencias,
        EsProductoVista && PermiteSobregiro,
        EsProductoVista && PermiteSobregiro ? LimiteSobregiro ?? 0m : 0m,
        EsProductoVista && PermiteSobregiro ? TasaSobregiroAnual ?? 0m : 0m,
        EsProductoVista && PermiteSobregiro ? SaldoMinimoInteresSobregiro ?? 0m : 0m,
        EsProductoVista && ExigeSaldoMinimo,
        EsProductoVista && ExigeSaldoMinimo ? SaldoMinimoRequerido ?? 0m : 0m,
        EsProductoVista && PermiteGravamen,
        EsProductoVista && PermiteGravamen ? LimiteGravamen ?? 0m : 0m,
        EsProductoVista ? SaldoMinimoParaInteres ?? 0m : 0m);

    private InactividadAhorroDto CrearInactividad() => EsProductoVista && SeguimientoInactividad
        ? new(true, DiasAInactiva, DiasADormida, DiasAAbandono)
        : new(false, null, null, null);

    private bool ValidarTerminosAhorro()
    {
        if (BloqueoFrecuencia < 0)
        {
            AsignarError(nameof(BloqueoFrecuencia), "La duración del bloqueo no puede ser negativa.");
            return false;
        }
        AsignarError(nameof(BloqueoFrecuencia), null);

        if (EsProductoVista && PermiteSobregiro && PermiteGravamen
            && (LimiteSobregiro ?? 0m) > (LimiteGravamen ?? 0m))
        {
            AsignarError(nameof(LimiteSobregiro), "El sobregiro no puede superar el límite de gravamen.");
            return false;
        }
        AsignarError(nameof(LimiteSobregiro), null);

        if (EsProductoVista && SeguimientoInactividad
            && (DiasAInactiva is not > 0 || DiasADormida is not > 0 || DiasAAbandono is not > 0
                || DiasADormida <= DiasAInactiva || DiasAAbandono <= DiasADormida))
        {
            AsignarError(nameof(DiasAInactiva), "Use días crecientes: inactiva, dormida y abandonada.");
            return false;
        }
        AsignarError(nameof(DiasAInactiva), null);
        return true;
    }
}
