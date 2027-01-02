using CommunityToolkit.Mvvm.ComponentModel;
using Grpc.Core;
using SICAFIN.Contratos.Credito;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Controles;

/// <summary>Opción legible para seleccionar un crédito sin exponer identificadores internos.</summary>
public sealed record OpcionBusquedaCredito(
    string CreditoId,
    string NumeroOperacion,
    string NombreSocio,
    string IdentificacionEnmascarada,
    string Estado,
    string MontoTexto,
    string Etiqueta)
{
    internal static OpcionBusquedaCredito DesdeFila(FilaCreditoYSolicitud fila)
    {
        var monto = FormatosOperativos.FormatearDolares(fila.MontoCentavos);
        var etiquetaEstado = EstadoListadoCredito.Creditos
            .FirstOrDefault(estado => string.Equals(estado.Codigo, fila.Estado, StringComparison.Ordinal))?.Etiqueta
            ?? "Estado no disponible";
        return new OpcionBusquedaCredito(fila.CreditoId, fila.NumeroOperacion, fila.NombreSocio,
            fila.IdentificacionEnmascarada, etiquetaEstado, monto,
            $"{fila.NumeroOperacion} · {fila.NombreSocio} · {monto}");
    }
}

/// <summary>Consulta sugerencias de crédito y separa selección de búsqueda libre.</summary>
public sealed partial class BuscadorCreditoPredictivoViewModel(
    CanalServicio canal,
    Func<OpcionBusquedaCredito, Task> alSeleccionar,
    Func<string, Task>? alBuscarTexto = null,
    string estado = "",
    Action? alInvalidarSeleccion = null) : ObservableObject, IDisposable
{
    private const int LimiteSugerencias = 8;
    private readonly Lock _bloqueoCiclo = new();
    private CancellationTokenSource _ciclo = new();
    private string? _textoProgramaticoPendiente;
    private bool _disposed;

    /// <summary>Texto visible en el buscador.</summary>
    [ObservableProperty]
    public partial string Texto { get; set; } = string.Empty;

    /// <summary>Actualiza el texto sin invalidar una selección consumidora.</summary>
    public void EstablecerTexto(string texto)
    {
        CancelarConsultas();
        _textoProgramaticoPendiente = texto;
        Texto = texto;
    }

    /// <summary>Limpia el texto y notifica que la selección previa ya no es válida.</summary>
    public void Limpiar()
    {
        CancelarConsultas();
        _textoProgramaticoPendiente = string.Empty;
        Texto = string.Empty;
        alInvalidarSeleccion?.Invoke();
    }

    /// <summary>Consulta solo la primera página de créditos concedidos.</summary>
    public async Task<IReadOnlyList<OpcionBusquedaCredito>> SugerirAsync(string? texto, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(texto) || texto.Trim().Length > 200 || cancellationToken.IsCancellationRequested)
        {
            return [];
        }

        CancellationTokenSource vinculada;
        lock (_bloqueoCiclo)
        {
            if (_disposed || _ciclo.IsCancellationRequested)
            {
                return [];
            }

            vinculada = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _ciclo.Token);
        }

        using var cicloVinculado = vinculada;
        try
        {
            using var llamada = canal.ClienteConSesionFijada<ServicioCredito.ServicioCreditoClient>().ListarCreditoYSolicitudesAsync(
                new ListarCreditoYSolicitudesSolicitud
                {
                    Busqueda = texto.Trim(),
                    Estado = estado,
                    Pagina = 1,
                    TamanoPagina = LimiteSugerencias,
                    Solicitudes = false,
                },
                deadline: canal.CalcularPlazoUtc(TimeSpan.FromSeconds(5)),
                cancellationToken: vinculada.Token);
            var respuesta = await llamada.ResponseAsync;
            return respuesta.Exito && !vinculada.IsCancellationRequested
                ? [.. respuesta.Filas.Take(LimiteSugerencias).Select(OpcionBusquedaCredito.DesdeFila)]
                : [];
        }
        catch (RpcException) { return []; }
        catch (OperationCanceledException) { return []; }
        catch (InvalidOperationException) when (canal.SesionBloqueada) { return []; }
        catch (ObjectDisposedException) { return []; }
    }

    /// <summary>Notifica edición humana que invalida la selección consumidora anterior.</summary>
    public void NotificarEdicionTexto(string? texto)
    {
        if (_textoProgramaticoPendiente is not null
            && string.Equals(_textoProgramaticoPendiente, texto, StringComparison.Ordinal))
        {
            _textoProgramaticoPendiente = null;
            return;
        }
        _textoProgramaticoPendiente = null;
        alInvalidarSeleccion?.Invoke();
    }

    /// <summary>Entrega el crédito confirmado por la persona usuaria.</summary>
    public Task SeleccionarAsync(OpcionBusquedaCredito opcion) => alSeleccionar(opcion);

    /// <summary>Confirma texto libre si el consumidor habilitó búsqueda manual.</summary>
    public Task BuscarTextoAsync(string? texto) =>
        alBuscarTexto?.Invoke(texto?.Trim() ?? string.Empty) ?? Task.CompletedTask;

    /// <summary>Indica si el consumidor implementó una búsqueda libre propia.</summary>
    public bool TieneBusquedaTexto => alBuscarTexto is not null;

    /// <summary>Detiene consultas en curso al retirar el control del árbol visual.</summary>
    public void CancelarConsultas()
    {
        CancellationTokenSource anterior;
        lock (_bloqueoCiclo)
        {
            if (_disposed)
            {
                return;
            }

            anterior = _ciclo;
            _ciclo = new CancellationTokenSource();
        }

        anterior.Cancel();
        anterior.Dispose();
    }

    public void Dispose()
    {
        CancellationTokenSource ciclo;
        lock (_bloqueoCiclo)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ciclo = _ciclo;
        }

        ciclo.Cancel();
        ciclo.Dispose();
    }
}
