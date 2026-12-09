using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Captura común de registros D11 con confirmación asociada a la tabla de cada pantalla.</summary>
public abstract partial class PantallaRegistroD11ViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal)
{
    private const string Operacion = "D11.MantenerElementoDeLavado";
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    public IReadOnlyList<string> Permisos { get; } = ["d11.mantener_listas_factores_y_senales_de_alerta"];
    internal override string RolRequerido => "OFICIAL_CUMPLIMIENTO";
    protected abstract string Tabla { get; }
    protected abstract string Entidad { get; }
    protected virtual string DetalleComprobanteInvalido => "El servicio no devolvió un comprobante válido.";
    protected abstract string MensajeConfirmado(Guid id);
    protected string FiltroElementosAplicado { get; private set; } = string.Empty;
    protected bool ElementosConsultados { get; private set; }

    /// <summary>Texto de filtro para consultar elementos en el servidor.</summary>
    [ObservableProperty]
    public partial string BusquedaElementos { get; set; } = string.Empty;

    [RelayCommand]
    private Task BuscarElementosAsync(CancellationToken ct) =>
        EjecutarBusquedaD11Async(BusquedaElementos.Trim(), null, ct);

    [RelayCommand]
    private Task LimpiarBusquedaElementosAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null || !PuedeEditar)
        {
            return Task.CompletedTask;
        }

        BusquedaElementos = string.Empty;
        return EjecutarBusquedaD11Async(string.Empty, null, ct);
    }

    protected abstract Task EjecutarBusquedaD11Async(string filtro, string? mensajeConfirmacionPrevio, CancellationToken ct);

    protected virtual void LimpiarElementosConsultados()
    {
    }

    protected Task ConsultarElementosD11Async(
        string filtro,
        DimensionFactorRiesgoContrato dimension,
        Action<ConsultarElementosDeLavadoRespuesta> alRecibir,
        Func<bool> tienePrevios,
        string errorPorDefecto,
        string? mensajeConfirmacionPrevio,
        CancellationToken ct) =>
        EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient>()
                    .ConsultarElementosDeLavadoAsync(
                        new ConsultarElementosDeLavadoSolicitud
                        {
                            FiltroTexto = filtro,
                            Dimension = dimension,
                        },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            respuesta =>
            {
                ElementosConsultados = true;
                FiltroElementosAplicado = filtro;
                alRecibir(respuesta);
            },
            () =>
            {
                ElementosConsultados = false;
                LimpiarElementosConsultados();
            },
            tienePrevios,
            errorPorDefecto,
            ct,
            mensajeConfirmacionPrevio);

    protected async Task RegistrarElementoAsync(MantenerElementoDeLavadoSolicitud solicitud, CancellationToken ct)
    {
        var generacion = GeneracionConsultaActual;
        await EjecutarEscrituraPersonalizadaAsync(Operacion, PrepararEnvio(solicitud.Clone()),
            (id, _, token) => RecuperarAsync(id, token), MostrarResultadoAsync, ct);

        if (ElementosConsultados && TipoMensaje == TipoNotificacion.Exito
            && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            await EjecutarBusquedaD11Async(FiltroElementosAplicado, Mensaje, ct);
        }
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(BuscarElementosCommand, LimpiarBusquedaElementosCommand, VerificarCommand);
        BusquedaElementos = string.Empty;
        FiltroElementosAplicado = string.Empty;
        ElementosConsultados = false;
        LimpiarElementosConsultados();
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(BuscarElementosCommand, LimpiarBusquedaElementosCommand, VerificarCommand);
        base.AlLiberar();
    }

    private Func<Guid, CancellationToken, Task<Respuesta>> PrepararEnvio(MantenerElementoDeLavadoSolicitud datos)
    {
        var cliente = Canal.ClienteConSesionFijada<ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient>();
        return async (id, ct) =>
        {
            var solicitud = datos.Clone();
            solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
            using var llamada = cliente.MantenerElementoDeLavadoAsync(solicitud, deadline: Plazo(), cancellationToken: ct);
            var resultado = await llamada.ResponseAsync.ConfigureAwait(false);
            if (resultado.Error is { } error)
            {
                return new Respuesta(null, error);
            }

            if (resultado.Exito && Guid.TryParseExact(resultado.ElementoId, "D", out var lista) && lista.Version == 7)
            {
                return new Respuesta(lista, null);
            }

            throw new RpcException(new Status(StatusCode.Unknown, DetalleComprobanteInvalido));
        };
    }

    private async Task<Respuesta?> RecuperarAsync(Guid id, CancellationToken ct)
    {
        using var llamada = Canal.Cliente<ServicioComun.ServicioComunClient>().ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = id.ToString("D") } },
            deadline: Plazo(), cancellationToken: ct);
        var estado = await llamada.ResponseAsync.ConfigureAwait(false);
        if (!estado.Encontrado || estado.Error is not null || estado.Operacion != Operacion || estado.EntidadTabla != Tabla
            || !Guid.TryParseExact(estado.RegistroId, "D", out var lista) || lista.Version != 7)
        {
            return null;
        }

        try
        {
            var recibo = JsonSerializer.Deserialize<Comprobante>(estado.ResultadoJson, OpcionesJson);
            return recibo is { Huella.Length: 64 } && recibo.ElementoId == lista && recibo.Huella.All(Uri.IsHexDigit)
                ? new Respuesta(lista, null) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private Task MostrarResultadoAsync(ResultadoComandoEscritura<Respuesta> resultado, CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
        {
            return Task.CompletedTask;
        }

        if (resultado.Valor?.Registro is { } lista)
        {
            LimpiarFormulario();
            PublicarAviso(TipoNotificacion.Exito, MensajeConfirmado(lista));
        }
        else
        {
            var codigo = resultado.Valor?.Error?.Codigo ?? resultado.CodigoError;
            var mensaje = resultado.Valor?.Error?.Mensaje ?? resultado.Mensaje;
            PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(mensaje)
                ? $"No se pudo confirmar {Entidad}." : mensaje, codigo);
            NotificarErrorSesion(codigo);
        }
        return Task.CompletedTask;
    }

    private sealed record Respuesta(Guid? Registro, Error? Error);
    private sealed record Comprobante(Guid ElementoId, string? Huella);
}
