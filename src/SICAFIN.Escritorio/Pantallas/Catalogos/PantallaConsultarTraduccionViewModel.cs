using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Consulta una homologación de código vigente en la fecha del hecho.</summary>
public sealed partial class PantallaConsultarTraduccionViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public string Titulo => "Consultar traducción de códigos";

    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.MantenerCatalogosExternos];


    [ObservableProperty] public partial string? ListaInterna { get; set; }
    [ObservableProperty] public partial string? ValorInterno { get; set; }
    [ObservableProperty] public partial string? FechaHecho { get; set; }
    [ObservableProperty] public partial string? CodigoEnte { get; set; }
    [ObservableProperty] public partial string? NumeroCatalogo { get; set; }

    [ObservableProperty]
    public partial TraducirCodigoExternoRespuesta? Resultado { get; private set; }

    [ObservableProperty]
    public partial bool SinCoincidencias { get; private set; }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ListaInterna) or nameof(ValorInterno) or nameof(FechaHecho)
            or nameof(CodigoEnte) or nameof(NumeroCatalogo))
        {
            // Una respuesta de filtros anteriores no debe reaparecer al terminar una consulta lenta.
            ConsultarCommand.Cancel();
            Resultado = null;
            SinCoincidencias = false;
            Mensaje = null;
        }

        base.OnPropertyChanged(e);
    }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null || Ocupado)
        {
            return;
        }

        Resultado = null;
        SinCoincidencias = false;
        Mensaje = null;
        var lista = ListaInterna?.Trim();
        var valor = ValorInterno?.Trim();
        if (string.IsNullOrEmpty(lista) || string.IsNullOrEmpty(valor))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la lista y el código interno.");
            return;
        }

        if (!DateOnly.TryParseExact(FechaHecho?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la fecha del hecho en formato DD/MM/AAAA.");
            return;
        }

        var solicitud = new TraducirCodigoExternoSolicitud
        {
            ListaInterna = lista,
            ValorInterno = valor,
            FechaHecho = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            EnteCodigo = CodigoEnte?.Trim() ?? string.Empty,
            CatalogoNumero = NumeroCatalogo?.Trim() ?? string.Empty,
        };

        var version = VersionSesion;
        Ocupado = true;
        try
        {
            using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .TraducirCodigoExternoAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || VersionSesion != version)
            {
                return;
            }

            if (!respuesta.Exito || respuesta.Error is not null)
            {
                PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(respuesta.Error?.Mensaje)
                    ? "No se pudo consultar la traducción del código."
                    : respuesta.Error.Mensaje, respuesta.Error?.Codigo);
                NotificarErrorSesion(respuesta.Error?.Codigo);
            }
            else if (!respuesta.Encontrado)
            {
                SinCoincidencias = true;
                Mensaje = "No encontramos una homologación para esa fecha.";
            }
            else
            {
                Resultado = respuesta;
            }
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested)
            {
                PublicarAviso(TipoNotificacion.Error, "No se pudo consultar. Compruebe la conexión e intente nuevamente.");
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // No se muestran resultados de una consulta cancelada al salir.
        }
        finally
        {
            Ocupado = false;
        }
    }

    protected override void AlCambiarUsuario() => ConsultarCommand.Cancel();

    protected override void AlLiberar() => ConsultarCommand.Cancel();

    protected override void LimpiarFormulario()
    {
        ListaInterna = ValorInterno = FechaHecho = CodigoEnte = NumeroCatalogo = string.Empty;
        Resultado = null;
        SinCoincidencias = false;
    }
}
