using CommunityToolkit.Mvvm.ComponentModel;
using Grpc.Core;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Controles;

/// <summary>Busca en el padrón y entrega por separado una selección o el texto libre.</summary>
public sealed partial class BuscadorSocioPredictivoViewModel(
    CanalServicio canal,
    Func<OpcionBusquedaSocio, Task> seleccionar,
    Func<string, Task> buscarTexto) : ObservableObject
{
    private const int LimiteSugerencias = 8;

    /// <summary>Texto visible en el buscador.</summary>
    [ObservableProperty]
    public partial string Texto { get; set; } = string.Empty;

    /// <summary>Solicita solo la primera página de sugerencias.</summary>
    public async Task<IReadOnlyList<OpcionBusquedaSocio>> SugerirAsync(string? texto, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(texto) || texto.Trim().Length > 200 || cancellationToken.IsCancellationRequested)
        {
            return [];
        }

        try
        {
            using var llamada = canal.ClienteConSesionFijada<ServicioSocios.ServicioSociosClient>().ListarPadronSociosAsync(
                new ListarPadronSociosSolicitud
                {
                    Busqueda = texto.Trim(),
                    Pagina = 1,
                    TamanoPagina = LimiteSugerencias,
                },
                deadline: canal.CalcularPlazoUtc(TimeSpan.FromSeconds(5)),
                cancellationToken: cancellationToken);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            return respuesta.Exito && !cancellationToken.IsCancellationRequested
                ? [.. respuesta.Socios.Take(LimiteSugerencias).Select(OpcionBusquedaSocio.DesdePadron)]
                : [];
        }
        catch (RpcException)
        {
            return [];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return [];
        }
        catch (OperationCanceledException)
        {
            return [];
        }
        catch (ObjectDisposedException)
        {
            return [];
        }
    }

    /// <summary>Abre la opción seleccionada.</summary>
    public Task SeleccionarAsync(OpcionBusquedaSocio opcion) => seleccionar(opcion);

    /// <summary>Ejecuta la búsqueda libre, incluso si está vacía para quitar el filtro.</summary>
    public Task BuscarTextoAsync(string? texto) => buscarTexto(texto?.Trim() ?? string.Empty);
}
