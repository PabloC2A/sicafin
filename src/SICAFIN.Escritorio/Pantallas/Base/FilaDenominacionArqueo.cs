using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Fila editable de conteo de billetes o monedas para arqueo de caja y cierre sorpresivo.</summary>
public sealed partial class FilaDenominacionArqueo : ObservableObject
{
    public FilaDenominacionArqueo(long denominacionCentavos, string etiqueta)
    {
        DenominacionCentavos = denominacionCentavos;
        Etiqueta = etiqueta;
    }

    public long DenominacionCentavos { get; }

    public string Etiqueta { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Cantidad), nameof(CantidadInvalida), nameof(SubtotalCentavos), nameof(SubtotalTexto))]
    public partial string CantidadTexto { get; set; } = "0";

    public int Cantidad => IntentarLeerCantidad(out var cantidad) ? cantidad : 0;

    /// <summary>Indica si el conteo de la denominación es un entero no negativo.</summary>
    public bool CantidadInvalida => !IntentarLeerCantidad(out _);

    public long SubtotalCentavos => DenominacionCentavos * Cantidad;

    public string SubtotalTexto => CantidadInvalida ? "—" : FormatosOperativos.FormatearDolares(SubtotalCentavos);

    private bool IntentarLeerCantidad(out int cantidad) =>
        int.TryParse(CantidadTexto?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out cantidad);

    internal static string? ObtenerErrorConteo(IEnumerable<FilaDenominacionArqueo> filas) =>
        filas.FirstOrDefault(static fila => fila.CantidadInvalida) is { } invalida
            ? $"Ingrese una cantidad entera mayor o igual a cero para la denominación {invalida.Etiqueta}."
            : null;

    /// <summary>Proyecta las denominaciones con cantidad positiva al contrato requerido por el servicio.</summary>
    internal static IEnumerable<T> ConstruirDetalles<T>(
        IEnumerable<FilaDenominacionArqueo> filas,
        Func<Dinero, int, T> fabrica) =>
        filas
            .Where(static fila => fila.Cantidad > 0)
            .Select(fila => fabrica(new Dinero { Centavos = fila.DenominacionCentavos }, fila.Cantidad));

    /// <summary>Restablece a cero todas las cantidades digitadas en la tabla de arqueo.</summary>
    internal static void Reiniciar(IEnumerable<FilaDenominacionArqueo> filas)
    {
        foreach (var fila in filas)
        {
            fila.CantidadTexto = "0";
        }
    }

    /// <summary>Crea la grilla estándar de denominaciones USD en circulación para Ecuador.</summary>
    public static IReadOnlyList<FilaDenominacionArqueo> CrearTablaEcuador() =>
    [
        new(10_000, "$ 100.00"),
        new(5_000, "$ 50.00"),
        new(2_000, "$ 20.00"),
        new(1_000, "$ 10.00"),
        new(500, "$ 5.00"),
        new(100, "$ 1.00"),
        new(50, "$ 0.50"),
        new(25, "$ 0.25"),
        new(10, "$ 0.10"),
        new(5, "$ 0.05"),
        new(1, "$ 0.01"),
    ];
}
