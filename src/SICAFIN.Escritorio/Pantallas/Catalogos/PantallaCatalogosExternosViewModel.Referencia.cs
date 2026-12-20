using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaCatalogosExternosViewModel
{
    private const string OperacionReferencia = "D13.RegistrarTablaReferencia";
    private const string TipoJerarquia = "JERARQUIA_NORMATIVA";
    private const string TipoPolitica = "POLITICA_RETENCION";

    public IReadOnlyList<OpcionReferencia> TiposReferencia { get; } =
        [new(TipoJerarquia, "Jerarquía normativa"), new(TipoPolitica, "Política de retención documental")];

    public IReadOnlyList<OpcionReferencia> SoportesReferencia { get; } =
        [new("FISICO", "Físico"), new("DIGITAL", "Digital")];

    [ObservableProperty] public partial bool MostrarReferencia { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarJerarquia), nameof(MostrarPolitica))]
    public partial OpcionReferencia? TipoReferencia { get; set; }
    [ObservableProperty] public partial OpcionReferencia? SoporteReferencia { get; set; }
    [ObservableProperty] public partial string? NivelReferencia { get; set; }
    [ObservableProperty] public partial string? NombreReferencia { get; set; }
    [ObservableProperty] public partial string? EjemploReferencia { get; set; }
    [ObservableProperty] public partial string? TipoRegistroReferencia { get; set; }
    [ObservableProperty] public partial string? EventoReferencia { get; set; }
    [ObservableProperty] public partial string? AniosReferencia { get; set; }

    [ObservableProperty] public partial IReadOnlyList<OpcionArticuloReferencia> ArticulosReferencia { get; private set; } = [];
    [ObservableProperty] public partial OpcionArticuloReferencia? ArticuloReferencia { get; set; }
    [ObservableProperty] public partial string? AvisoArticulosReferencia { get; private set; }

    [ObservableProperty] public partial IReadOnlyList<OpcionNormaCatalogo> NormasReferencia { get; private set; } = [];
    [ObservableProperty] public partial OpcionNormaCatalogo? NormaReferencia { get; set; }

    partial void OnNormaReferenciaChanged(OpcionNormaCatalogo? value)
    {
        ConsultarArticulosReferenciaCommand.Cancel();
        ArticuloReferencia = null;
        ArticulosReferencia = [];
        AvisoArticulosReferencia = null;
    }

    [RelayCommand]
    private async Task ConsultarNormasReferenciaAsync(CancellationToken ct)
    {
        if (!MostrarReferencia || !MostrarPolitica || !PuedeEditar)
        {
            return;
        }

        var version = VersionSesion;
        NormaReferencia = null;
        NormasReferencia = [];
        AvisoArticulosReferencia = null;
        var (normas, aviso) = await ConsultasRapidasCanal.ListarNormasAsync(
            Canal, Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), ct);
        if (!ct.IsCancellationRequested && VersionSesion == version && MostrarReferencia && MostrarPolitica)
        {
            NormaReferencia = null;
            NormasReferencia = normas;
            AvisoArticulosReferencia = aviso ?? (normas.Count == 0 ? "No hay normas vigentes disponibles." : null);
        }
    }

    public sealed record OpcionArticuloReferencia(Guid Id, string Etiqueta);

    [RelayCommand]
    private async Task ConsultarArticulosReferenciaAsync(CancellationToken ct)
    {
        if (!MostrarReferencia || !MostrarPolitica || !PuedeEditar)
        {
            return;
        }

        if (NormaReferencia is not { } norma)
        {
            AvisoArticulosReferencia = "Seleccione una norma antes de consultar sus artículos.";
            return;
        }

        var version = VersionSesion;
        ArticuloReferencia = null;
        ArticulosReferencia = [];
        AvisoArticulosReferencia = null;
        try
        {
            using var llamada = Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>()
                .ConsultarNormasYObligacionesAsync(new ConsultarNormasYObligacionesSolicitud { SoloVigentes = true, NormaId = norma.NormaId },
                    deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (!ct.IsCancellationRequested && EsSesionVigente(version) && MostrarReferencia && MostrarPolitica && NormaReferencia == norma)
            {
                if (!respuesta.Exito || respuesta.Error is not null)
                {
                    AvisoArticulosReferencia = string.IsNullOrWhiteSpace(respuesta.Error?.Mensaje)
                        ? "No se pudo consultar el catálogo de artículos. Reintente."
                        : respuesta.Error.Mensaje;
                    NotificarErrorSesion(respuesta.Error?.Codigo);
                    return;
                }

                if (NormaReferencia == norma)
                {
                    var normas = respuesta.Normas.ToLookup(norma => norma.NormaId);
                    ArticulosReferencia = respuesta.Articulos
                        .Where(articulo => Uuid(articulo.ArticuloId) != Guid.Empty && !string.IsNullOrWhiteSpace(articulo.Numero))
                        .Select(articulo => new OpcionArticuloReferencia(Uuid(articulo.ArticuloId),
                            $"{normas[articulo.NormaId].FirstOrDefault()?.Titulo ?? "Norma"} · Artículo {articulo.Numero}"))
                        .ToArray();
                }

                AvisoArticulosReferencia = ArticulosReferencia.Count == 0
                    ? "No hay artículos vigentes disponibles para esta sesión."
                    : null;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && EsSesionVigente(version) && MostrarReferencia && MostrarPolitica && NormaReferencia == norma)
            {
                AvisoArticulosReferencia = "No se pudo consultar el catálogo de artículos. Reintente.";
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }
        }
    }

    partial void OnTipoReferenciaChanged(OpcionReferencia? value)
    {
        ConsultarNormasReferenciaCommand.Cancel();
        ConsultarArticulosReferenciaCommand.Cancel();
        NormaReferencia = null;
        NormasReferencia = [];
        ArticuloReferencia = null;
        ArticulosReferencia = [];
        AvisoArticulosReferencia = null;
    }

    public bool MostrarJerarquia => TipoReferencia?.Codigo == TipoJerarquia;
    public bool MostrarPolitica => TipoReferencia?.Codigo == TipoPolitica;

    [RelayCommand]
    private void NuevaReferencia()
    {
        if (PuedeEditar && !MostrarReferencia)
        {
            Mensaje = null;
            MostrarReferencia = true;
        }
    }

    [RelayCommand]
    private void CancelarReferencia()
    {
        if (!Ocupado)
        {
            LimpiarReferencia();
            Mensaje = null;
        }
    }

    [RelayCommand]
    private Task ConfirmarReferenciaAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !MostrarReferencia || PrepararReferencia() is not { } captura)
        {
            return Task.CompletedTask;
        }

        return EjecutarEscrituraPersonalizadaAsync(OperacionReferencia, CrearEnvioReferencia(captura),
            (id, _, token) => RecuperarReferenciaAsync(captura, id, token), ProcesarReferenciaAsync, ct);
    }

    private DatosReferencia? PrepararReferencia()
    {
        if (MostrarJerarquia && Entero(NivelReferencia, out var nivel) &&
            NombreReferencia?.Trim() is { Length: > 0 and <= 200 } nombre &&
            EjemploReferencia?.Trim() is { Length: > 0 and <= 2000 } ejemplo)
        {
            return new DatosReferencia(TipoJerarquia, new JerarquiaReferencia(nivel, nombre, ejemplo), null);
        }

        if (MostrarPolitica && Entero(AniosReferencia, out var anios) &&
            TipoRegistroReferencia?.Trim() is { Length: > 0 and <= 200 } registro &&
            EventoReferencia?.Trim() is { Length: > 0 and <= 200 } evento &&
            SoporteReferencia?.Codigo is "FISICO" or "DIGITAL" &&
            ArticuloReferencia is { } articulo && ArticulosReferencia.Contains(articulo))
        {
            return new DatosReferencia(TipoPolitica, null,
                new PoliticaReferencia(Guid.Empty, registro, SoporteReferencia.Codigo, evento, anios, articulo.Id));
        }

        if (MostrarPolitica)
        {
            PublicarAviso(TipoNotificacion.Error, "Complete los datos de retención y seleccione un artículo vigente.");
            return null;
        }

        PublicarAviso(TipoNotificacion.Error, MostrarJerarquia
            ? "Ingrese un nivel entero no negativo, un nombre y un ejemplo."
            : "Seleccione qué tabla de referencia desea registrar.");
        return null;
    }

    private static bool Entero(string? valor, out int numero) =>
        int.TryParse(valor?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out numero);

    private Func<Guid, CancellationToken, Task<RespuestaReferencia>> CrearEnvioReferencia(DatosReferencia captura)
    {
        var cliente = Canal.ClienteConSesionFijada<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
        return (id, ct) => EnviarReferenciaAsync(cliente, captura, id, ct);
    }

    private async Task<RespuestaReferencia> EnviarReferenciaAsync(
        ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient cliente, DatosReferencia captura, Guid id, CancellationToken ct)
    {
        var solicitud = new RegistrarTablaReferenciaSolicitud
        {
            ComandoId = new ComandoId { Valor = id.ToString("D") },
        };
        if (captura.Jerarquia is { } jerarquia)
        {
            solicitud.TipoTabla = TipoTablaReferenciaContrato.TipoTablaReferenciaJerarquiaNormativa;
            solicitud.Jerarquia = new JerarquiaNormativaDatosContrato
            {
                Nivel = jerarquia.Nivel.GetValueOrDefault(),
                Nombre = jerarquia.Nombre,
                Ejemplo = jerarquia.Ejemplo,
            };
        }
        else if (captura.PoliticaRetencion is { } politica)
        {
            solicitud.TipoTabla = TipoTablaReferenciaContrato.TipoTablaReferenciaPoliticaRetencion;
            solicitud.PoliticaRetencion = new PoliticaRetencionDatosContrato
            {
                TipoRegistro = politica.TipoRegistro,
                EventoInicio = politica.EventoInicio,
                Anios = politica.Anios.GetValueOrDefault(),
                ArticuloId = politica.ArticuloId.ToString("D"),
                Soporte = politica.Soporte == "FISICO"
                    ? SoportePoliticaRetencionContrato.SoportePoliticaRetencionFisico
                    : SoportePoliticaRetencionContrato.SoportePoliticaRetencionDigital,
            };
        }

        using var llamada = cliente.RegistrarTablaReferenciaAsync(solicitud,
            deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
        var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
        if (respuesta.Error is { } error)
        {
            return new RespuestaReferencia(null, error);
        }

        if (respuesta.Exito && respuesta.TipoTabla == solicitud.TipoTabla &&
            ValidarReferencia(captura, MapearReferencia(captura.TipoTabla, respuesta)) is { } recibo)
        {
            return new RespuestaReferencia(recibo, null);
        }

        throw new RpcException(new Status(StatusCode.Unknown, "El servicio no devolvió un comprobante válido de la tabla."));
    }

    private async Task<RespuestaReferencia?> RecuperarReferenciaAsync(DatosReferencia captura, Guid id, CancellationToken ct)
    {
        var entidad = captura.Jerarquia is not null ? EntidadComando.JerarquiaNormativa : EntidadComando.PoliticaRetencion;
        var verificado = await VerificadorComprobanteComando.ConsultarComprobanteAsync<SobreReferencia>(
            Canal, id, OperacionReferencia, entidad, TimeSpan.FromSeconds(15), ct).ConfigureAwait(false);
        if (verificado is not { } resultado)
        {
            return null;
        }

        var persistido = resultado.Recibo?.Respuesta;
        return ValidarReferencia(captura, persistido) is { } registro && registro == resultado.Estado.RegistroId
            ? new RespuestaReferencia(registro, null)
            : null;
    }

    private static DatosReferencia MapearReferencia(string tipo, RegistrarTablaReferenciaRespuesta respuesta) =>
        new(tipo, respuesta.Jerarquia is { } nivel ? new JerarquiaReferencia(nivel.Nivel, nivel.Nombre, nivel.Ejemplo) : null,
            respuesta.PoliticaRetencion is { } politica ? new PoliticaReferencia(Uuid(politica.PoliticaRetencionId),
                politica.TipoRegistro, politica.Soporte switch
                {
                    SoportePoliticaRetencionContrato.SoportePoliticaRetencionFisico => "FISICO",
                    SoportePoliticaRetencionContrato.SoportePoliticaRetencionDigital => "DIGITAL",
                    _ => string.Empty,
                }, politica.EventoInicio, politica.Anios, Uuid(politica.ArticuloId)) : null);

    private static string? ValidarReferencia(DatosReferencia captura, DatosReferencia? respuesta)
    {
        if (respuesta is null || respuesta.TipoTabla != captura.TipoTabla)
        {
            return null;
        }

        if (captura.Jerarquia is { Nivel: { } nivel })
        {
            return respuesta.PoliticaRetencion is null && respuesta.Jerarquia == captura.Jerarquia
                ? nivel.ToString(CultureInfo.InvariantCulture) : null;
        }

        return respuesta.Jerarquia is null && respuesta.PoliticaRetencion is { } politica &&
            politica.PoliticaRetencionId != Guid.Empty && politica with { PoliticaRetencionId = Guid.Empty } == captura.PoliticaRetencion
                ? politica.PoliticaRetencionId.ToString("D") : null;
    }

    private Task ProcesarReferenciaAsync(ResultadoComandoEscritura<RespuestaReferencia> resultado, CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
        {
            return Task.CompletedTask;
        }

        if (resultado.Valor?.Registro is { } registro)
        {
            LimpiarReferencia();
            PublicarAviso(TipoNotificacion.Exito, Guid.TryParseExact(registro, "D", out _)
                ? $"Política de retención registrada. Identificador: {registro}."
                : $"Jerarquía normativa registrada. Nivel: {registro}.");
        }
        else
        {
            var codigo = resultado.Valor?.Error?.Codigo ?? resultado.CodigoError;
            var mensaje = resultado.Valor?.Error?.Mensaje ?? resultado.Mensaje;
            PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(mensaje)
                ? "No se pudo confirmar el registro de la tabla de referencia." : mensaje, codigo);
            NotificarErrorSesion(codigo);
        }
        return Task.CompletedTask;
    }

    private void LimpiarReferencia()
    {
        MostrarReferencia = false;
        ConsultarNormasReferenciaCommand.Cancel();
        NormaReferencia = null;
        NormasReferencia = [];
        TipoReferencia = SoporteReferencia = null;
        NivelReferencia = NombreReferencia = EjemploReferencia = TipoRegistroReferencia =
            EventoReferencia = AniosReferencia = null;
        ArticuloReferencia = null;
        ArticulosReferencia = [];
        AvisoArticulosReferencia = null;
        ConsultarArticulosReferenciaCommand.Cancel();
    }

    private static Guid Uuid(string valor) => Guid.TryParseExact(valor, "D", out var id) ? id : Guid.Empty;

    private sealed record JerarquiaReferencia(int? Nivel, string Nombre, string Ejemplo);
    private sealed record PoliticaReferencia(Guid PoliticaRetencionId, string TipoRegistro, string Soporte,
        string EventoInicio, int? Anios, Guid ArticuloId);
    private sealed record DatosReferencia(string TipoTabla, JerarquiaReferencia? Jerarquia, PoliticaReferencia? PoliticaRetencion);
    private sealed record SobreReferencia(DatosReferencia? Respuesta);
    private sealed record RespuestaReferencia(string? Registro, Error? Error);
}

public sealed record OpcionReferencia(string Codigo, string Etiqueta);
