using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D12;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaNormativaViewModel
{
    [ObservableProperty] public partial bool MostrarEditorProducto { get; private set; }
    [ObservableProperty] public partial string? CodigoProducto { get; set; }
    [ObservableProperty] public partial string? NombreProducto { get; set; }
    [ObservableProperty] public partial string? MinimoApertura { get; set; }
    [ObservableProperty] public partial string? SaldoMinimo { get; set; }
    [ObservableProperty] public partial string? TasaInicial { get; set; }
    [ObservableProperty] public partial string? CodigoComponente { get; set; }
    [ObservableProperty] public partial bool Retirable { get; set; }
    [ObservableProperty] public partial string? AportePeriodico { get; set; }
    [ObservableProperty] public partial PeriodicidadAhorro? Periodicidad { get; set; }
    [ObservableProperty] public partial DateTimeOffset? VigenciaProducto { get; set; }
    [ObservableProperty] public partial string? ResolucionProducto { get; set; }

    /// <summary>Periodicidades aceptadas por el servicio cuando se indica aporte periódico.</summary>
    public IReadOnlyList<PeriodicidadAhorro> Periodicidades { get; } =
        [new("", "Sin periodicidad"), new("MENSUAL", "Mensual"), new("QUINCENAL", "Quincenal"), new("POR_REUNION", "Por reunión")];

    [RelayCommand]
    private void NuevoProducto()
    {
        if (PuedeEditar && !MostrarEditorProducto && AccionCambio is null)
        {
            Mensaje = null;
            MostrarEditorProducto = true;
        }
    }

    [RelayCommand]
    private void CancelarAlta()
    {
        if (!Ocupado)
        {
            LimpiarEditorProducto();
            Mensaje = null;
        }
    }

    [RelayCommand]
    private Task GuardarProductoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !MostrarEditorProducto || PrepararAlta() is not { } solicitud)
        {
            return Task.CompletedTask;
        }

        return EjecutarEscrituraAsync(
            "DefinirProductoAhorro",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>()
                    .DefinirProductoAhorroAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Error ?? (respuesta.Producto is { ProductoId.Length: > 0 }
                ? null : new Error { Mensaje = "El servicio no devolvió el producto registrado." }),
            respuesta =>
            {
                LimpiarEditorProducto();
                Productos = [];
                var producto = respuesta.Producto;
                PublicarAviso(TipoNotificacion.Exito,
                    $"Producto registrado. Identificador: {producto.ProductoId}. Consulte los productos para actualizar el listado.");
            },
            ct);
    }

    private DefinirProductoAhorroSolicitud? PrepararAlta()
    {
        var codigo = CodigoProducto?.Trim() ?? string.Empty;
        var nombre = NombreProducto?.Trim() ?? string.Empty;
        if (codigo.Length == 0 || nombre.Length == 0)
        {
            return Avisar("Ingrese el código y el nombre del producto.");
        }

        if (!ConvertirExacto(MinimoApertura, 100, out var apertura) ||
            !ConvertirExacto(SaldoMinimo, 100, out var saldo))
        {
            return Avisar("Ingrese el monto de apertura y el saldo mínimo en dólares, con hasta dos decimales y sin separadores de miles.");
        }

        if (!ConvertirExacto(TasaInicial, 10_000, out var tasa))
        {
            return Avisar("Ingrese la tasa anual inicial en porcentaje, con hasta cuatro decimales y sin separadores de miles.");
        }

        if (VigenciaProducto is not { } vigencia ||
            !Guid.TryParseExact(ResolucionProducto?.Trim(), "D", out var resolucion) || resolucion == Guid.Empty)
        {
            return Avisar("Ingrese la fecha de vigencia y el UUID de la resolución aprobada.");
        }

        var solicitud = new DefinirProductoAhorroSolicitud
        {
            Codigo = codigo,
            Nombre = nombre,
            MontoMinimoAperturaCentavos = apertura,
            SaldoMinimoCentavos = saldo,
            Retirable = Retirable,
            CodigoComponente = CodigoComponente?.Trim() ?? string.Empty,
            TasaNominalAnualMillonesimas = tasa,
            VigenteDesde = vigencia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ResolucionId = resolucion.ToString("D"),
            ActivarAlDefinir = false,
        };
        var tieneAporte = !string.IsNullOrWhiteSpace(AportePeriodico);
        var periodicidad = Periodicidad?.Codigo ?? string.Empty;
        if (tieneAporte || periodicidad.Length > 0)
        {
            if (periodicidad.Length == 0 || !ConvertirExacto(AportePeriodico, 100, out var aporte))
            {
                return Avisar("Ingrese un aporte periódico válido y seleccione su periodicidad, o deje ambos campos vacíos.");
            }

            solicitud.AportePeriodicoCentavos = aporte;
            solicitud.Periodicidad = periodicidad;
        }

        return solicitud;
    }

    private DefinirProductoAhorroSolicitud? Avisar(string mensaje)
    {
        PublicarAviso(TipoNotificacion.Error, mensaje);
        return null;
    }

    private static bool ConvertirExacto(string? entrada, int factor, out long resultado)
    {
        resultado = 0;
        var texto = entrada?.Trim().Replace(',', '.');
        if (texto is not { Length: > 0 and <= 24 } ||
            !decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor) ||
            valor > (decimal)long.MaxValue / factor)
        {
            return false;
        }

        var unidades = valor * factor;
        if (unidades != decimal.Truncate(unidades))
        {
            return false;
        }

        resultado = (long)unidades;
        return true;
    }

    private void LimpiarEditorProducto()
    {
        MostrarEditorProducto = false;
        CodigoProducto = NombreProducto = MinimoApertura = SaldoMinimo = TasaInicial = CodigoComponente = AportePeriodico = ResolucionProducto = null;
        Periodicidad = null;
        VigenciaProducto = null;
        Retirable = false;
    }
}

/// <summary>Periodicidad de aporte expresada en el código del contrato y su etiqueta.</summary>
public sealed record PeriodicidadAhorro(string Codigo, string Etiqueta);
