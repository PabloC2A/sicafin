using System.Buffers;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaAdoptarResolucionViewModel
{
    private const int LimiteActaBytes = 20 * 1024 * 1024;
    private ActaCargada? _acta;
    private int _versionAdjunto;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionar;

    [ObservableProperty] public partial string? NombreActa { get; private set; }

    internal void ConectarSelector(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> seleccionar) =>
        _seleccionar = seleccionar;

    internal void DesconectarSelector()
    {
        _seleccionar = null;
        ElegirActaCommand.Cancel();
    }

    [RelayCommand]
    private async Task ElegirActaAsync(CancellationToken ct)
    {
        if (!PuedeEditar || _seleccionar is not { } seleccionar)
        {
            return;
        }
        if (!Guid.TryParseExact(SesionId?.Trim(), "D", out var sesion) || sesion == Guid.Empty)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la sesión antes de elegir el acta.");
            return;
        }

        var version = _versionAdjunto;
        var usuario = UsuarioActualId;
        Ocupado = true;
        try
        {
            await seleccionar((nombre, flujo, token) => !ct.IsCancellationRequested && version == _versionAdjunto && usuario == UsuarioActualId
                ? CargarActaAsync(nombre, flujo, token) : Task.CompletedTask, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // No se conserva el archivo de una lectura cancelada.
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            if (!ct.IsCancellationRequested)
            {
                PublicarAviso(TipoNotificacion.Error, "No se pudo leer el acta. Compruebe el archivo e intente nuevamente.");
            }
        }
        finally
        {
            Ocupado = false;
        }
    }

    internal async Task CargarActaAsync(string nombre, Stream contenido, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || UsuarioActualId is null || Canal.ComandoPendienteId is not null)
        {
            return;
        }

        InvalidarAdjunto();
        var version = _versionAdjunto;
        var nombreSeguro = nombre.Trim();
        if (nombreSeguro.Length is 0 or > 200 || nombreSeguro.Contains('/') || nombreSeguro.Contains('\\') ||
            nombreSeguro.Contains("..", StringComparison.Ordinal) || nombreSeguro.Any(char.IsControl))
        {
            PublicarAviso(TipoNotificacion.Error, "El nombre del acta no puede contener rutas ni superar 200 caracteres.");
            return;
        }

        using var memoria = new MemoryStream();
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            int leidos;
            while ((leidos = await contenido.ReadAsync(buffer.AsMemory(), ct)) > 0)
            {
                if (ct.IsCancellationRequested || version != _versionAdjunto)
                {
                    return;
                }
                if (memoria.Length + leidos > LimiteActaBytes)
                {
                    PublicarAviso(TipoNotificacion.Error, "El acta supera el límite de 20 MiB.");
                    return;
                }
                memoria.Write(buffer, 0, leidos);
            }

            if (ct.IsCancellationRequested || version != _versionAdjunto)
            {
                return;
            }
            if (memoria.Length == 0)
            {
                PublicarAviso(TipoNotificacion.Error, "El acta firmada no puede estar vacía.");
                return;
            }

            var bytes = ByteString.CopyFrom(memoria.GetBuffer(), 0, (int)memoria.Length);
            _acta = new ActaCargada(nombreSeguro, bytes, Convert.ToHexStringLower(SHA256.HashData(bytes.Span)));
            NombreActa = nombreSeguro;
            Mensaje = null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(memoria.GetBuffer().AsSpan(0, (int)memoria.Length));
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    [RelayCommand]
    private void QuitarActa()
    {
        if (PuedeEditar)
        {
            InvalidarAdjunto();
        }
    }

    protected override void AlCambiarUsuario()
    {
        PoliticasDisponibles = SICAFIN.Escritorio.Presentacion.CatalogoPoliticasRetencion.Predeterminadas;
        AdoptarCommand.Cancel();
        ElegirActaCommand.Cancel();
        InvalidarAdjunto();
        ReiniciarConsultasResoluciones();
    }

    protected override void AlLiberar()
    {
        AdoptarCommand.Cancel();
        ElegirActaCommand.Cancel();
        CancelarConsultaResoluciones();
        InvalidarAdjunto();
        _seleccionar = null;
    }

    private void InvalidarAdjunto()
    {
        _versionAdjunto++;
        _acta = null;
        NombreActa = null;
        ConfirmaActaFirmada = false;
    }

    private sealed record ActaCargada(string Nombre, ByteString Contenido, string Huella);
}
