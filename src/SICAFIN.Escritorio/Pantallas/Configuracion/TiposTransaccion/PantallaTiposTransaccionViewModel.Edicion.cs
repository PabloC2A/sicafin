using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaTiposTransaccionViewModel
{
    private const string Operacion = "D13.ConfigurarCajasYTiposTransaccion";
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);
    public IReadOnlyList<string> ModulosEdicion { get; } = ["AHO", "CRE", "PER", "TES", "CON"];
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
        if (!PuedeEditar || TipoEdicion is not null || fila is not { PuedeConfigurar: true } || !_tipos.Contains(fila))
        {
            return;
        }

        ModuloEdicion = fila.Modulo;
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

    private void LimpiarEdicion()
    {
        TipoEdicion = null;
        ModuloEdicion = NaturalezaEdicion = UmbralEdicion = null;
        EfectivoEdicion = DobleFirmaEdicion = false;
    }

    [RelayCommand]
    private Task GuardarEdicionAsync(CancellationToken ct)
    {
        if (!PuedeEditar || TipoEdicion is not { PuedeConfigurar: true } fila || !_tipos.Contains(fila))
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

        var captura = new Datos(fila.Id, fila.Codigo, ModulosEdicion[modulo], naturaleza == 1 ? "I" : "E",
            EfectivoEdicion, true, DobleFirmaEdicion, centavos);
        var entrada = new TipoTransaccionEntradaContrato
        {
            TipoId = captura.TipoId.ToString("D"), Codigo = captura.Codigo,
            Modulo = (ModuloTransaccionContrato)(modulo + 1), Naturaleza = (NaturalezaTransaccionContrato)naturaleza,
            AfectaEfectivo = EfectivoEdicion, RequiereDobleFirma = DobleFirmaEdicion, MontoDobleFirma = new Dinero { Centavos = centavos },
        };
        return EjecutarEscrituraPersonalizadaAsync(Operacion, CrearEnvio(captura, entrada),
            (id, _, token) => RecuperarAsync(captura, id, token), ProcesarAsync, ct);
    }

    private static bool LeerUmbral(string? texto, out long centavos)
    {
        centavos = 0;
        if (texto?.Trim().Replace(',', '.') is not { Length: > 0 and <= 18 } valor ||
            !decimal.TryParse(valor, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var dolares) ||
            valor.Length - valor.IndexOf('.') > 3 && valor.Contains('.') || dolares > 9_999_999_999_999.99m)
        {
            return false;
        }

        centavos = (long)(dolares * 100m);
        return true;
    }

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
        using var llamada = Canal.Cliente<ServicioComun.ServicioComunClient>().ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = id.ToString("D") } },
            deadline: Plazo(), cancellationToken: ct);
        var estado = await llamada.ResponseAsync.ConfigureAwait(false);
        if (!estado.Encontrado || estado.Error is not null || estado.Operacion != Operacion ||
            estado.EntidadTabla != "tes_tipo_transaccion" || estado.RegistroId != captura.TipoId.ToString("D"))
        {
            return null;
        }

        try
        {
            var registro = JsonSerializer.Deserialize<Sobre>(estado.ResultadoJson, OpcionesJson)?.Respuesta;
            return registro is { Cajas.Length: 0, TiposTransaccion: [var tipo] } && tipo == captura
                ? new Respuesta(captura, null) : null;
        }
        catch (JsonException)
        {
            return null;
        }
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
            ? new Datos(id, tipo.Codigo, ModulosEdicion[indice], naturaleza, tipo.AfectaEfectivo,
                tipo.PermitidaNorma, tipo.RequiereDobleFirma, tipo.MontoDobleFirma?.Centavos)
            : null;
    }

    private DateTime Plazo() => Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15));

    private sealed record Datos(Guid TipoId, string Codigo, string Modulo, string Naturaleza, bool? AfectaEfectivo,
        bool? PermitidaNorma, bool? RequiereDobleFirma, long? MontoDobleFirmaCentavos);
    private sealed record Respuesta(Datos? Confirmado, Error? Error);
    private sealed record Sobre(Registro? Respuesta);
    private sealed record Registro(JsonElement[]? Cajas, Datos[]? TiposTransaccion);
}
