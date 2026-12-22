using System.Buffers;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Fila de un otorgamiento o una revocatoria registrados por el servidor.</summary>
public sealed record FilaConsentimiento(
    string ConsentimientoId, string Finalidad, bool Otorgado, string FechaUtc, string NombreArchivo, bool TieneRespaldo, bool Vigente)
{
    /// <summary>Estado del registro en el historial de su finalidad.</summary>
    public string Estado => Otorgado ? Vigente ? "Vigente" : "Otorgamiento anterior" : "Revocatoria";

    /// <summary>Tipo semántico para la insignia de estado en el historial.</summary>
    public string TipoEstado => Otorgado ? (Vigente ? "aprobada" : "inactiva") : "rechazada";
}

internal sealed record ArchivoConsentimiento(string Nombre, byte[] Contenido, string Huella);

/// <summary>Registro, consulta y respaldo del consentimiento de una persona por finalidad.</summary>
public sealed partial class PantallaConsentimientoViewModel : PantallaPersonaBaseViewModel
{
    // ArchivoDigital limita los respaldos digitales a 20 MiB (OWASP ASVS V5).
    private const int MaximoArchivoBytes = 20 * 1024 * 1024;
    private const string OperacionOtorgar = "D3.OtorgarConsentimiento";
    private const string OperacionRevocar = "D3.RevocarConsentimiento";

    private ArchivosConsentimientoAvalonia? _archivos;
    private ArchivoRespaldoSolicitud? _archivo;
    private int _generacion;
    private string? _documentoConfirmado;

    /// <summary>Inicializa el formulario con el canal autenticado del escritorio.</summary>
    public PantallaConsentimientoViewModel(CanalServicio canal) : base(canal)
    {
        Buscador.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(Buscador.Texto)
                && !string.Equals(Buscador.Texto, _documentoConfirmado, StringComparison.Ordinal))
            {
                PersonaId = ResumenPersonaConsultada = string.Empty;
            }
        };
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(Ocupado) or nameof(CapturaHabilitada))
            {
                OnPropertyChanged(nameof(PuedeGuardar));
            }
        };
    }

    /// <inheritdoc />
    public override string Titulo => "Consentimiento de datos";

    /// <inheritdoc />
    public override IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarConsentimientoDeDatos];

    public IReadOnlyList<OpcionPoliticaRetencion> PoliticasRetencion { get; } = CatalogoPoliticasRetencion.Predeterminadas;

    public IReadOnlyList<string> TiposIdentificacionBusqueda { get; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda;

    /// <summary>Tipo de documento seleccionado para localizar a la persona titular.</summary>
    [ObservableProperty]
    public partial string TipoIdentificacionBusqueda { get; set; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda[0];

    /// <summary>Texto ingresado (cédula, RUC, pasaporte, refugiado o UUID) para localizar a la persona titular.</summary>
    [ObservableProperty]
    public partial string BusquedaPersona { get; set; } = string.Empty;

    /// <summary>Resumen legible de la persona localizada por búsqueda.</summary>
    [ObservableProperty]
    public partial string ResumenPersonaConsultada { get; private set; } = string.Empty;

    /// <summary>Identifica a la persona titular registrada.</summary>
    [ObservableProperty]
    public partial string PersonaId { get; set; } = string.Empty;

    /// <summary>Finalidad a otorgar o revocar.</summary>
    [ObservableProperty]
    public partial string Finalidad { get; set; } = string.Empty;

    /// <summary>Política documental seleccionada en la lista desplegable.</summary>
    [ObservableProperty]
    public partial OpcionPoliticaRetencion? PoliticaRetencionSeleccionada { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital;

    /// <summary>Identificador de la política documental aplicable al respaldo.</summary>
    [ObservableProperty]
    public partial string PoliticaRetencionId { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;

    /// <summary>Nombre del respaldo que se adjunta en la siguiente operación.</summary>
    [ObservableProperty]
    public partial string NombreArchivo { get; private set; } = string.Empty;

    /// <summary>Historial de la persona seleccionada, con el evento más reciente primero.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FilaConsentimiento> Historial { get; private set; } = [];

    /// <summary>Paginación local del historial de la persona consultada.</summary>
    public PaginadorLista<FilaConsentimiento> PaginadorHistorial { get; } = new();

    partial void OnHistorialChanged(IReadOnlyList<FilaConsentimiento> value) =>
        PaginadorHistorial.RefrescarFuente(value);

    /// <summary>Resultado seleccionado en el historial.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeGuardar))]
    public partial FilaConsentimiento? Seleccionado { get; set; }

    /// <summary>Indica si la sesión autenticada puede editar el formulario.</summary>
    public override bool PuedeEditar => base.PuedeEditar && UsuarioActualId.HasValue;

    /// <summary>Indica si puede guardar el respaldo del registro seleccionado.</summary>
    public bool PuedeGuardar => PuedeEditar && Seleccionado is { TieneRespaldo: true };

    internal void ConectarArchivos(ArchivosConsentimientoAvalonia archivos) => _archivos = archivos;

    /// <inheritdoc />
    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        _generacion++;
        CancelarLlamadas();
        Ocupado = false;
    }

    /// <inheritdoc />
    protected override void LimpiarFormulario()
    {
        _documentoConfirmado = null;
        Buscador.Texto = string.Empty;
        TipoIdentificacionBusqueda = ConsultasRapidasCanal.TiposIdentificacionBusqueda[0];
        BusquedaPersona = ResumenPersonaConsultada = PersonaId = Finalidad = string.Empty;
        PoliticaRetencionSeleccionada = CatalogoPoliticasRetencion.PorDefectoDigital;
        PoliticaRetencionId = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
        Seleccionado = null;
        Historial = [];
        LimpiarArchivo();
        OnPropertyChanged(nameof(PuedeEditar));
        OnPropertyChanged(nameof(PuedeGuardar));
    }

    partial void OnBusquedaPersonaChanged(string value)
    {
        if (TryUuid(value, out var id))
        {
            PersonaId = id;
        }
        else
        {
            ResumenPersonaConsultada = string.Empty;
        }
    }

    partial void OnPoliticaRetencionSeleccionadaChanged(OpcionPoliticaRetencion? value)
    {
        if (value is not null)
        {
            PoliticaRetencionId = value.PoliticaId;
        }
    }

    partial void OnPersonaIdChanged(string value)
    {
        Seleccionado = null;
        Historial = [];
        Finalidad = string.Empty;
        LimpiarArchivo();
        Mensaje = null;
    }

    private void CancelarLlamadas()
    {
        ConsultarCommand.Cancel();
        ElegirArchivoCommand.Cancel();
        GuardarRespaldoCommand.Cancel();
    }

    private void LimpiarArchivo()
    {
        _archivo = null;
        NombreArchivo = string.Empty;
    }

    [RelayCommand]
    private void QuitarArchivo()
    {
        if (PuedeEditar)
        {
            LimpiarArchivo();
        }
    }

    [RelayCommand]
    private Task ElegirArchivoAsync(CancellationToken ct) =>
        EjecutarLecturaAsync(async (_, token) =>
        {
            if (_archivos is null)
            {
                PublicarAviso(TipoNotificacion.Error, "El selector de archivos no está disponible.");
                return;
            }

            try
            {
                await _archivos.SeleccionarAsync(CargarArchivoAsync, token);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
            {
                if (!token.IsCancellationRequested)
                {
                    PublicarAviso(TipoNotificacion.Error, "No se pudo abrir el archivo. Compruebe sus permisos e intente nuevamente.");
                }
            }
        }, ct);

    internal async Task CargarArchivoAsync(string nombre, Stream contenido, CancellationToken ct)
    {
        var persona = PersonaId;
        var generacion = _generacion;
        var nombreSeguro = NombreSeguro(nombre);
        if (nombreSeguro.Length is 0 or > 200)
        {
            PublicarAviso(TipoNotificacion.Error, "El nombre del archivo debe tener entre 1 y 200 caracteres.");
            return;
        }

        using var memoria = new MemoryStream();
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            while (true)
            {
                var leidos = await contenido.ReadAsync(buffer.AsMemory(), ct);
                if (leidos == 0)
                {
                    break;
                }

                if (memoria.Length + leidos > MaximoArchivoBytes)
                {
                    if (generacion == _generacion && persona == PersonaId)
                    {
                        PublicarAviso(TipoNotificacion.Error, "El respaldo supera el límite de 20 MiB.");
                    }
                    return;
                }

                memoria.Write(buffer, 0, leidos);
            }

            if (generacion != _generacion || persona != PersonaId || ct.IsCancellationRequested)
            {
                return;
            }

            if (memoria.Length == 0)
            {
                PublicarAviso(TipoNotificacion.Error, "Seleccione un archivo de respaldo con contenido.");
                return;
            }

            var bytes = ByteString.CopyFrom(memoria.GetBuffer(), 0, (int)memoria.Length);
            _archivo = new ArchivoRespaldoSolicitud
            {
                Nombre = nombreSeguro,
                TipoDocumental = "FORMULARIO",
                Clasificacion = "CONFIDENCIAL",
                Huella = CalcularHuella(bytes.Span),
                TamanoBytes = bytes.Length,
                Contenido = bytes,
            };
            NombreArchivo = nombreSeguro;
            Mensaje = null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (!await TryResolverPersonaAsync(ct))
        {
            return;
        }

        if (!TryPersona(out var persona))
        {
            return;
        }

        await EjecutarLecturaAsync((generacion, token) => ConsultarInternoAsync(persona, generacion, token), ct);
    }

    internal override DestinoSocios Destino => DestinoSocios.Consentimiento;

    [RelayCommand]
    private Task ConsultarTitularAsync() =>
        !string.IsNullOrWhiteSpace(PersonaId) ? ConsultarCommand.ExecuteAsync(null) : Buscador.BuscarTextoAsync(Buscador.Texto);

    protected override Task? ResolverBusquedaDirecta(string texto) => TryUuid(texto, out var persona)
        ? SeleccionarSocioAsync(new OpcionBusquedaSocio(persona, string.Empty, string.Empty, string.Empty,
            texto, "Persona titular", string.Empty))
        : null;

    protected override async Task SeleccionarSocioAsync(OpcionBusquedaSocio opcion)
    {
        if (!PuedeEditar || !TryUuid(opcion.PersonaId, out var persona))
        {
            return;
        }

        _documentoConfirmado = opcion.Identificacion;
        Buscador.Texto = opcion.Identificacion;
        BusquedaPersona = string.Empty;
        PersonaId = persona;
        ResumenPersonaConsultada = $"{opcion.NombreCompleto} · {opcion.Identificacion}";
        await ConsultarCommand.ExecuteAsync(null);
    }

    private async Task ConsultarInternoAsync(string persona, int generacion, CancellationToken ct)
    {
        using var llamada = Cliente().ConsultarConsentimientosAsync(
            new ConsultarConsentimientosSolicitud { PersonaId = persona }, deadline: Plazo(30), cancellationToken: ct);
        var respuesta = await llamada.ResponseAsync;
        if (generacion != _generacion || !TryUuid(PersonaId, out var actual) || actual != persona)
        {
            return;
        }

        if (!respuesta.Exito)
        {
            MostrarError(respuesta.Error);
            return;
        }

        var finalidadesVistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Historial = respuesta.Consentimientos.Reverse()
            .Select(item =>
            {
                var esUltimo = finalidadesVistas.Add(item.Finalidad.Trim());
                return new FilaConsentimiento(item.ConsentimientoId, item.Finalidad, item.Otorgado,
                    item.FechaUtc, item.NombreArchivo, item.ArchivoId.Length > 0, esUltimo && item.Otorgado);
            })
            .ToArray();
        Seleccionado = null;
        Mensaje = Historial.Count == 0 ? "La persona no tiene registros de consentimiento." : null;
    }

    [RelayCommand]
    private Task OtorgarAsync(CancellationToken ct) => RegistrarAsync(otorgar: true, ct);

    [RelayCommand]
    private Task RevocarAsync(CancellationToken ct) => RegistrarAsync(otorgar: false, ct);

    private async Task RegistrarAsync(bool otorgar, CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!await TryResolverPersonaAsync(ct) || !TryPersona(out var persona))
        {
            return;
        }

        var finalidad = Finalidad.Trim();
        if (finalidad.Length is 0 or > 2000)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese una finalidad de hasta 2000 caracteres.");
            return;
        }

        if (otorgar && _archivo is null)
        {
            PublicarAviso(TipoNotificacion.Error, "Adjunte el consentimiento firmado por la persona titular.");
            return;
        }

        var respaldo = _archivo?.Clone();
        if (respaldo is not null)
        {
            if (!TryUuid(PoliticaRetencionId, out var politica))
            {
                PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la política de retención correspondiente al respaldo.");
                return;
            }

            respaldo.PoliticaRetencionId = politica;
        }

        if (UsuarioActualId is not { } propietario)
        {
            return;
        }

        var captura = new Captura(Guid.Empty, propietario, persona, finalidad, otorgar, respaldo);
        await EjecutarEscrituraPersonalizadaAsync(
            otorgar ? OperacionOtorgar : OperacionRevocar,
            (id, token) => EnviarAsync(captura with { Id = id }, token),
            (id, reenviar, token) => ConsultarCapturaAsync(captura with { Id = id }, reenviar, token),
            (resultado, token) => ProcesarResultadoAsync(resultado, captura, _generacion, token), ct);
    }

    private async Task<Respuesta> EnviarAsync(Captura captura, CancellationToken ct)
    {
        var cliente = Cliente();
        var id = new ComandoId { Valor = captura.Id.ToString("D") };
        using var llamada = captura.Otorgar
            ? cliente.OtorgarConsentimientoAsync(new OtorgarConsentimientoSolicitud
            {
                ComandoId = id,
                PersonaId = captura.Persona,
                Finalidad = captura.Finalidad,
                Respaldo = captura.Respaldo,
            }, deadline: Plazo(30), cancellationToken: ct)
            : cliente.RevocarConsentimientoAsync(new RevocarConsentimientoSolicitud
            {
                ComandoId = id,
                PersonaId = captura.Persona,
                Finalidad = captura.Finalidad,
                Respaldo = captura.Respaldo,
            }, deadline: Plazo(30), cancellationToken: ct);
        var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
        return new Respuesta(respuesta.Exito, respuesta.Error);
    }

    private async Task<Respuesta?> ConsultarCapturaAsync(Captura captura, bool reenviar, CancellationToken ct)
    {
        var cliente = Canal.Cliente<ServicioComun.ServicioComunClient>();
        using var llamada = cliente.ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = captura.Id.ToString("D") } },
            deadline: Plazo(30), cancellationToken: ct);
        var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
        if (respuesta.Error is not null)
        {
            return null;
        }

        if (respuesta.Encontrado)
        {
            return respuesta.Operacion == (captura.Otorgar ? OperacionOtorgar : OperacionRevocar) ? new Respuesta(true, null) : null;
        }

        return reenviar ? await EnviarAsync(captura, ct).ConfigureAwait(false) : null;
    }

    private async Task ProcesarResultadoAsync(
        ResultadoComandoEscritura<Respuesta> resultado, Captura captura, int generacion, CancellationToken ct)
    {
        if (resultado.Estado != EstadoComandoEscritura.Confirmado || resultado.Valor is not { } respuesta)
        {
            MostrarMensaje(resultado.CodigoError, resultado.Mensaje);
            return;
        }

        if (!respuesta.Exito)
        {
            MostrarError(respuesta.Error);
            return;
        }

        PersonaId = captura.Persona;
        Seleccionado = null;
        Historial = [];
        Mensaje = null;
        LimpiarArchivo();
        var confirmacion = captura.Otorgar ? "Consentimiento otorgado." : "Revocatoria registrada. El historial se conserva.";
        try
        {
            await ConsultarInternoAsync(captura.Persona, generacion, ct);
        }
        catch (RpcException error)
        {
            if (generacion == _generacion)
            {
                MostrarRpc(error);
            }
        }

        if (generacion == _generacion)
        {
            PublicarAviso(TipoMensaje == TipoNotificacion.Error ? TipoNotificacion.Advertencia : TipoNotificacion.Exito,
                Mensaje is null ? confirmacion : $"{confirmacion} {Mensaje}");
        }
    }

    [RelayCommand]
    private Task GuardarRespaldoAsync(CancellationToken ct) =>
        EjecutarLecturaAsync(async (generacion, token) =>
        {
            if (_archivos is null)
            {
                PublicarAviso(TipoNotificacion.Error, "El selector de archivos no está disponible.");
                return;
            }

            var archivo = await DescargarAsync(token);
            if (archivo is null || generacion != _generacion)
            {
                return;
            }

            try
            {
                if (await _archivos.GuardarAsync(archivo, token) && generacion == _generacion)
                {
                    PublicarAviso(TipoNotificacion.Exito, "Respaldo guardado.");
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
            {
                if (generacion == _generacion && !token.IsCancellationRequested)
                {
                    PublicarAviso(TipoNotificacion.Error, "No se pudo guardar el respaldo en la ubicación elegida.");
                }
            }
        }, ct);

    internal async Task<ArchivoConsentimiento?> DescargarAsync(CancellationToken ct)
    {
        if (!UsuarioActualId.HasValue || Seleccionado is not { TieneRespaldo: true } fila || !Historial.Contains(fila))
        {
            return null;
        }

        var generacion = _generacion;
        using var llamada = Cliente().ObtenerRespaldoConsentimientoAsync(
            new ObtenerRespaldoConsentimientoSolicitud { ConsentimientoId = fila.ConsentimientoId },
            deadline: Plazo(30), cancellationToken: ct);
        var respuesta = await llamada.ResponseAsync;
        if (generacion != _generacion || fila != Seleccionado)
        {
            return null;
        }

        if (!respuesta.Exito)
        {
            MostrarError(respuesta.Error);
            return null;
        }

        var huella = CalcularHuella(respuesta.Contenido.Span);
        if (respuesta.Contenido.IsEmpty || respuesta.TamanoBytes != respuesta.Contenido.Length
            || !string.Equals(respuesta.Huella, huella, StringComparison.OrdinalIgnoreCase))
        {
            PublicarAviso(TipoNotificacion.Error, "El contenido del respaldo no coincide con su huella o tamaño registrados.");
            return null;
        }

        var nombre = NombreSeguro(respuesta.Nombre);
        return new ArchivoConsentimiento(nombre.Length == 0 ? "consentimiento" : nombre, respuesta.Contenido.ToByteArray(), huella);
    }

    private async Task EjecutarLecturaAsync(Func<int, CancellationToken, Task> accion, CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var generacion = _generacion;
        Ocupado = true;
        try
        {
            await accion(generacion, ct);
        }
        catch (RpcException error)
        {
            if (generacion == _generacion)
            {
                MostrarRpc(error);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task<bool> TryResolverPersonaAsync(CancellationToken ct)
    {
        var entrada = BusquedaPersona.Trim();
        if (entrada.Length == 0 || TryUuid(entrada, out _))
        {
            return true;
        }

        var tipo = TipoIdentificacionBusqueda switch
        {
            "Cédula" when entrada.Length == 13 && entrada.All(char.IsDigit) => "RUC",
            "Cédula" when entrada.Any(char.IsLetter) => "Pasaporte",
            _ => TipoIdentificacionBusqueda,
        };
        var (encontrada, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal, tipo, entrada, Plazo(15), ct);
        if (encontrada is null)
        {
            ResumenPersonaConsultada = string.Empty;
            PublicarAviso(TipoNotificacion.Error, aviso ?? "No se encontró una persona con esa identificación.");
            return false;
        }

        PersonaId = encontrada.PersonaId;
        ResumenPersonaConsultada = $"{encontrada.NombreCompleto} · ID {encontrada.Identificacion}";
        return true;
    }

    private bool TryPersona(out string persona)
    {
        if (TryUuid(PersonaId, out persona))
        {
            return true;
        }

        PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la persona registrada.");
        return false;
    }

    private static bool TryUuid(string texto, out string valor)
    {
        var valido = Guid.TryParseExact(texto.Trim(), "D", out var id) && id != Guid.Empty;
        valor = valido ? id.ToString("D") : string.Empty;
        return valido;
    }

    private static string NombreSeguro(string nombre) => Path.GetFileName(nombre.Replace('\\', '/')).Trim();

    private static string CalcularHuella(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private ServicioSocios.ServicioSociosClient Cliente() => Canal.Cliente<ServicioSocios.ServicioSociosClient>();

    private void MostrarError(Error? error) => MostrarMensaje(error?.Codigo, error?.Mensaje);

    private void MostrarRpc(RpcException error) => MostrarMensaje(error.Trailers.GetValue("codigo-error"),
        error.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded
            ? "No se pudo comunicar con el servidor. Compruebe la conexión."
            : "No se pudo completar la consulta de consentimientos. Intente nuevamente.");

    private void MostrarMensaje(string? codigo, string? mensaje)
    {
        if (codigo is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA")
        {
            NotificarErrorSesion(codigo);
            return;
        }

        PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(mensaje) ? "No se pudo completar la operación." : mensaje, codigo);
    }

    /// <inheritdoc />
    protected override void AlLiberar()
    {
        _generacion++;
        CancelarLlamadas();
        LimpiarArchivo();
        _archivos = null;
        base.AlLiberar();
    }

    private sealed record Respuesta(bool Exito, Error? Error);

    private sealed record Captura(
        Guid Id, Guid UsuarioId, string Persona, string Finalidad, bool Otorgar, ArchivoRespaldoSolicitud? Respaldo);
}
