using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Formatos;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaTiposTransaccionViewModel
{
    private const string Operacion = "D13.ConfigurarCajasYTiposTransaccion";
    private static readonly string[] CodigosModulo = ["AHO", "CRE", "PER", "TES", "CON"];
    private int _versionEdicion;
    private int _generacionEdicion;
    public IReadOnlyList<string> ModulosEdicion { get; } = ["Ahorros", "Créditos", "Personas", "Tesorería", "Contabilidad"];
    public IReadOnlyList<string> NaturalezasEdicion { get; } = ["Ingreso", "Egreso"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarEdicion))]
    public partial FilaTipoTransaccion? TipoEdicion { get; private set; }

    public bool MostrarEdicion => TipoEdicion is not null;

    [ObservableProperty] public partial string? ModuloEdicion { get; set; }
    [ObservableProperty] public partial string? NaturalezaEdicion { get; set; }
    [ObservableProperty] public partial bool EfectivoEdicion { get; set; }
    [ObservableProperty] public partial bool DobleFirmaEdicion { get; set; }
    [ObservableProperty] public partial string? UmbralEdicion { get; set; }

    [RelayCommand]
    private void Editar(FilaTipoTransaccion? fila)
    {
        if (!PuedeEditar || TipoEdicion is not null || fila is not { PuedeConfigurar: true } || !ContieneTipo(fila))
        {
            return;
        }

        _versionEdicion = VersionSesion;
        _generacionEdicion = _generacion;
        ModuloEdicion = fila.ModuloEtiqueta;
        NaturalezaEdicion = fila.Naturaleza;
        EfectivoEdicion = fila.Efectivo;
        DobleFirmaEdicion = fila.RequiereFirma;
        UmbralEdicion = (fila.Centavos / 100m).ToString("0.00", Cultura);
        Mensaje = null;
        TipoEdicion = fila;
    }

    [RelayCommand]
    private void CancelarEdicion()
    {
        if (!Ocupado)
        {
            LimpiarEdicion();
            Mensaje = null;
        }
    }

    private bool ContieneTipo(FilaTipoTransaccion fila) => _tipos.Any(t => ReferenceEquals(t, fila));

    private void LimpiarEdicion()
    {
        TipoEdicion = null;
        ModuloEdicion = NaturalezaEdicion = UmbralEdicion = null;
        EfectivoEdicion = DobleFirmaEdicion = false;
    }

    [RelayCommand]
    private Task GuardarEdicionAsync(CancellationToken ct)
    {
        if (!PuedeEditar || TipoEdicion is not { PuedeConfigurar: true } fila || !ContieneTipo(fila) || !EsSesionVigente(_versionEdicion) || _generacionEdicion != _generacion)
        {
            return Task.CompletedTask;
        }

        var modulo = ModuloEdicion is { } nombre ? Array.IndexOf(ModulosEdicion.ToArray(), nombre) : -1;
        var naturaleza = NaturalezaEdicion switch { "Ingreso" => 1, "Egreso" => 2, _ => 0 };
        long centavos = 0;
        if (modulo < 0 || naturaleza == 0 || (DobleFirmaEdicion && !LeerUmbral(UmbralEdicion, out centavos)))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione el módulo y la naturaleza e ingrese un umbral válido con hasta dos decimales.");
            return Task.CompletedTask;
        }

        var captura = new Datos(fila.Id, fila.Codigo, CodigosModulo[modulo], naturaleza == 1 ? "I" : "E",
            EfectivoEdicion, true, DobleFirmaEdicion, centavos);
        var entrada = new TipoTransaccionEntradaContrato
        {
            TipoId = captura.TipoId.ToString("D"),
            Codigo = captura.Codigo,
            Modulo = (ModuloTransaccionContrato)(modulo + 1),
            Naturaleza = (NaturalezaTransaccionContrato)naturaleza,
            AfectaEfectivo = EfectivoEdicion,
            RequiereDobleFirma = DobleFirmaEdicion,
            MontoDobleFirma = new Dinero { Centavos = centavos },
        };
        return EjecutarEscrituraPersonalizadaAsync(Operacion, CrearEnvio(captura, entrada),
            (id, _, token) => RecuperarAsync(captura, id, token), ProcesarAsync, ct);
    }

    private static bool LeerUmbral(string? texto, out long centavos) =>
        ParseadorMontos.IntentarConvertirDolaresACentavos(
            texto, out centavos, maximoCentavos: 999_999_999_999_999L, longitudMaxima: 18, maximoDecimales: 2);

    private Func<Guid, CancellationToken, Task<Respuesta>> CrearEnvio(Datos captura, TipoTransaccionEntradaContrato entrada)
    {
        var cliente = Canal.ClienteConSesionFijada<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
        return async (id, ct) =>
        {
            var solicitud = new ConfigurarCajasYTiposTransaccionSolicitud { ComandoId = new ComandoId { Valor = id.ToString("D") } };
            solicitud.TiposTransaccion.Add(entrada);
            using var llamada = cliente.ConfigurarCajasYTiposTransaccionAsync(solicitud, deadline: Plazo(), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (respuesta.Error is { } error)
            {
                return new Respuesta(null, error);
            }

            if (respuesta.Exito && respuesta.Cajas.Count == 0 && respuesta.TiposTransaccion is [var t] &&
                Leer(t) == captura)
            {
                return new Respuesta(captura, null);
            }

            throw new RpcException(new Status(StatusCode.Unknown, "No se recibió un comprobante válido para el tipo de transacción."));
        };
    }

    private async Task<Respuesta?> RecuperarAsync(Datos captura, Guid id, CancellationToken ct)
    {
        var verificado = await VerificadorComprobanteComando.ConsultarComprobanteAsync<Sobre>(
            Canal, id, Operacion, EntidadComando.TipoTransaccion, TimeSpan.FromSeconds(15), ct).ConfigureAwait(false);
        if (verificado is not { } resultado || resultado.Estado.RegistroId != captura.TipoId.ToString("D"))
        {
            return null;
        }

        var registro = resultado.Recibo?.Respuesta;
        return registro is { Cajas.Length: 0, TiposTransaccion: [var tipo] } && tipo == captura
            ? new Respuesta(captura, null)
            : null;
    }

    private Task ProcesarAsync(ResultadoComandoEscritura<Respuesta> resultado, CancellationToken ct)
    {
        if (!ct.IsCancellationRequested)
        {
            if (resultado.Valor?.Confirmado is { } dato)
            {
                LimpiarEdicion();
                LimpiarResultados();
                PublicarAviso(TipoNotificacion.Exito, $"Configuración guardada para {dato.Codigo}. Consulte el catálogo para actualizarlo.");
            }
            else
            {
                var codigo = resultado.Valor?.Error?.Codigo ?? resultado.CodigoError;
                PublicarAviso(TipoNotificacion.Error, resultado.Valor?.Error?.Mensaje ?? resultado.Mensaje ??
                    "No se pudo confirmar la configuración.", codigo);
                NotificarErrorSesion(codigo);
            }
        }

        return Task.CompletedTask;
    }

    private Datos? Leer(TipoTransaccionDatosContrato tipo)
    {
        var indice = (int)tipo.Modulo - 1;
        var naturaleza = tipo.Naturaleza switch
        {
            NaturalezaTransaccionContrato.NaturalezaTransaccionIngreso => "I",
            NaturalezaTransaccionContrato.NaturalezaTransaccionEgreso => "E",
            _ => string.Empty,
        };
        return Guid.TryParseExact(tipo.TipoId, "D", out var id) && indice >= 0 && indice < ModulosEdicion.Count
            ? new Datos(id, tipo.Codigo, CodigosModulo[indice], naturaleza, tipo.AfectaEfectivo,
                tipo.PermitidaNorma, tipo.RequiereDobleFirma, tipo.MontoDobleFirma?.Centavos)
            : null;
    }

    private sealed record Datos(Guid TipoId, string Codigo, string Modulo, string Naturaleza, bool? AfectaEfectivo,
        bool? PermitidaNorma, bool? RequiereDobleFirma, long? MontoDobleFirmaCentavos);
    private sealed record Respuesta(Datos? Confirmado, Error? Error);
    private sealed record Sobre(Registro? Respuesta);
    private sealed record Registro(JsonElement[]? Cajas, Datos[]? TiposTransaccion);
}
