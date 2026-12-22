using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Referencia seleccionable: solo la etiqueta se presenta al usuario.</summary>
public sealed record OpcionReferenciaRegulacion(string Id, string Etiqueta) : IOpcionEtiqueta;

/// <summary>Catálogos de lectura independientes, invalidados al cambiar de sesión.</summary>
public sealed partial class CatalogoReferenciasRegulacion(CanalServicio canal, params string[] tipos) : ObservableObject
{
    private int _generacion;
    private CancellationTokenSource? _consulta;

    public event Action? RecargaCompletada;

    public string ConservarSeleccion(string tipo, string id) =>
        string.IsNullOrEmpty(id) || Opciones(tipo).Any(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))
            ? id : string.Empty;

    public static IValueConverter SeleccionEstable { get; } = new ConvertidorSeleccion();
    public ObservableCollection<OpcionReferenciaRegulacion> Segmentos { get; } = [];
    public ObservableCollection<OpcionReferenciaRegulacion> Matrices { get; } = [];
    public ObservableCollection<OpcionReferenciaRegulacion> Grupos { get; } = [];

    [ObservableProperty] public partial string Aviso { get; private set; } = string.Empty;

    private ObservableCollection<OpcionReferenciaRegulacion> Opciones(string tipo) => tipo switch
    {
        "SEGMENTOS" => Segmentos,
        "MATRICES" => Matrices,
        "GRUPOS" => Grupos,
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };

    public void Limpiar()
    {
        _generacion++;
        var anterior = _consulta;
        _consulta = null;
        anterior?.Cancel();
        Segmentos.Clear();
        Matrices.Clear();
        Grupos.Clear();
        Aviso = string.Empty;
    }

    [RelayCommand]
    public async Task RecargarAsync(CancellationToken ct)
    {
        Limpiar();
        var generacion = _generacion;
        using var consulta = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _consulta = consulta;
        async Task<bool> Cargar(string tipo)
        {
            try
            {
                var cliente = canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();
                using var llamada = cliente.ConsultarReferenciasRegulacionAsync(
                    new ConsultarReferenciasRegulacionSolicitud { Tipo = tipo },
                    deadline: canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: consulta.Token);
                var respuesta = await llamada.ResponseAsync;
                if (generacion != _generacion || consulta.IsCancellationRequested || !respuesta.Exito)
                {
                    return false;
                }

                var opciones = Opciones(tipo);
                opciones.Add(new(string.Empty, "Sin selección"));
                foreach (var item in respuesta.Opciones)
                {
                    opciones.Add(new(item.Id, item.Etiqueta));
                }

                return true;
            }
            catch (Exception e) when (e is RpcException or OperationCanceledException or ObjectDisposedException)
            {
                return false;
            }
        }

        try
        {
            var resultados = await Task.WhenAll(tipos.Select(Cargar));
            if (generacion == _generacion && !consulta.IsCancellationRequested)
            {
                RecargaCompletada?.Invoke();
            }

            if (generacion == _generacion && !consulta.IsCancellationRequested && resultados.Any(x => !x))
            {
                Aviso = "No se pudieron cargar algunos catálogos. Reintente la consulta.";
            }
        }
        finally
        {
            if (ReferenceEquals(_consulta, consulta))
            {
                _consulta = null;
            }
        }
    }

    private sealed class ConvertidorSeleccion : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is string ? value : BindingOperations.DoNothing;
    }
}
