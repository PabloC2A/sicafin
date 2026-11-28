using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D8;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Datos de FilaErrorContable.</summary>
public sealed record FilaErrorContable(long Fila, string Codigo, string Mensaje);

/// <summary>Datos de FormularioCuentaContable.</summary>
public sealed partial class FormularioCuentaContable : ObservableObject
{
    /// <summary>Valor de Codigo.</summary>
    [ObservableProperty]
    public partial string Codigo { get; set; } = "";
    /// <summary>Valor de Nombre.</summary>
    [ObservableProperty]
    public partial string Nombre { get; set; } = "";
    /// <summary>Valor de Nivel.</summary>
    [ObservableProperty]
    public partial string Nivel { get; set; } = "";
    /// <summary>Valor de CodigoPadre.</summary>
    [ObservableProperty]
    public partial string CodigoPadre { get; set; } = "";
    /// <summary>Valor de Naturaleza.</summary>
    [ObservableProperty]
    public partial string Naturaleza { get; set; } = "";
    /// <summary>Valor de ResolucionId.</summary>
    [ObservableProperty]
    public partial string ResolucionId { get; set; } = "";
    /// <summary>Valor de Movimiento.</summary>
    [ObservableProperty]
    public partial bool Movimiento { get; set; }
    /// <summary>Valor de ReportableSeps.</summary>
    [ObservableProperty]
    public partial bool ReportableSeps { get; set; }
    /// <summary>Valor de UsadaPorCaja.</summary>
    [ObservableProperty]
    public partial bool UsadaPorCaja { get; set; }
    /// <summary>Valor de VigenteDesde.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? VigenteDesde { get; set; }
}

/// <summary>Datos de FormularioMatrizContable.</summary>
public sealed partial class FormularioMatrizContable : ObservableObject
{
    /// <summary>Valor de TipoId.</summary>
    [ObservableProperty]
    public partial string TipoId { get; set; } = "";
    /// <summary>Valor de Componente.</summary>
    [ObservableProperty]
    public partial string Componente { get; set; } = "";
    /// <summary>Valor de ProductoId.</summary>
    [ObservableProperty]
    public partial string ProductoId { get; set; } = "";
    /// <summary>Valor de SegmentoId.</summary>
    [ObservableProperty]
    public partial string SegmentoId { get; set; } = "";
    /// <summary>Valor de EstadoCartera.</summary>
    [ObservableProperty]
    public partial string EstadoCartera { get; set; } = "";
    /// <summary>Valor de CuentaDebeId.</summary>
    [ObservableProperty]
    public partial string CuentaDebeId { get; set; } = "";
    /// <summary>Valor de CuentaHaberId.</summary>
    [ObservableProperty]
    public partial string CuentaHaberId { get; set; } = "";
    /// <summary>Valor de VigenteDesde.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? VigenteDesde { get; set; }
}

/// <summary>Datos de FormularioConceptoContable.</summary>
public sealed partial class FormularioConceptoContable : ObservableObject
{
    /// <summary>Valor de Codigo.</summary>
    [ObservableProperty]
    public partial string Codigo { get; set; } = "";
    /// <summary>Valor de Nombre.</summary>
    [ObservableProperty]
    public partial string Nombre { get; set; } = "";
    /// <summary>Valor de Tipo.</summary>
    [ObservableProperty]
    public partial string Tipo { get; set; } = "";
    /// <summary>Valor de Calculo.</summary>
    [ObservableProperty]
    public partial string Calculo { get; set; } = "";
    /// <summary>Valor de Porcentaje.</summary>
    [ObservableProperty]
    public partial string Porcentaje { get; set; } = "";
    /// <summary>Valor de CuentaDebeId.</summary>
    [ObservableProperty]
    public partial string CuentaDebeId { get; set; } = "";
    /// <summary>Valor de CuentaHaberId.</summary>
    [ObservableProperty]
    public partial string CuentaHaberId { get; set; } = "";
    /// <summary>Valor de ArticuloId.</summary>
    [ObservableProperty]
    public partial string ArticuloId { get; set; } = "";
    /// <summary>Valor de VigenteDesde.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? VigenteDesde { get; set; }
}

/// <summary>Datos de PantallaPlanCuentasViewModel.</summary>
public sealed partial class PantallaPlanCuentasViewModel : ObservableObject, IPantalla, IDisposable
{
    private const int MaximoCsv = 2 * 1024 * 1024;
    private static readonly JsonSerializerOptions OpcionesResultado = new(JsonSerializerDefaults.Web);
    private readonly CanalServicio _canal;
    private ArchivosPlanCuentasAvalonia? _archivos;
    private byte[]? _csv;
    private Captura? _captura;
    private Guid? _usuario;
    private int _generacion;
    private int _liberado;

    /// <summary>Información de la pantalla.</summary>
    public PantallaPlanCuentasViewModel(CanalServicio canal)
    {
        _canal = canal ?? throw new ArgumentNullException(nameof(canal));
        _canal.EstadoCambiado += NotificarCanal;
    }
    /// <summary>Información de la pantalla.</summary>
    public string Titulo => "Plan de cuentas y matriz contable";
    /// <summary>Información de la pantalla.</summary>
    public string Modulo => "Contabilidad y cierre";
    /// <summary>Información de la pantalla.</summary>
    public IReadOnlyList<string> Permisos { get; } = [];
    /// <summary>Información de la pantalla.</summary>
    public FormularioCuentaContable Cuenta { get; private set; } = new();
    /// <summary>Información de la pantalla.</summary>
    public FormularioMatrizContable Matriz { get; private set; } = new();
    /// <summary>Información de la pantalla.</summary>
    public FormularioConceptoContable Concepto { get; private set; } = new();
    /// <summary>Valor de Mensaje.</summary>
    [ObservableProperty]
    public partial string? Mensaje { get; internal set; }
    /// <summary>Valor de Errores.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneErrores))]
    public partial IReadOnlyList<FilaErrorContable> Errores { get; private set; } = [];
    /// <summary>Valor de RegistrosId.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneRegistros))]
    public partial IReadOnlyList<string> RegistrosId { get; private set; } = [];
    /// <summary>Valor de EvidenciaAprobacion.</summary>
    [ObservableProperty]
    public partial string? EvidenciaAprobacion { get; private set; }
    /// <summary>Valor de Ocupado.</summary>
    [ObservableProperty]
    public partial bool Ocupado { get; private set; }
    /// <summary>Valor de ArchivoCsv.</summary>
    [ObservableProperty]
    public partial string ArchivoCsv { get; private set; } = "";
    /// <summary>Valor de ResolucionCsvId.</summary>
    [ObservableProperty]
    public partial string ResolucionCsvId { get; set; } = "";
    /// <summary>Información de la pantalla.</summary>
    public bool TieneErrores => Errores.Count > 0;
    /// <summary>Información de la pantalla.</summary>
    public bool TieneRegistros => RegistrosId.Count > 0;
    private Captura? CapturaPendiente => _captura is { } c && _canal.ComandoPendienteId == c.Id ? c : null;
    /// <summary>Información de la pantalla.</summary>
    public bool PuedeEditar => !Ocupado && _usuario.HasValue && _canal.PuedeIniciarNuevaCaptura;
    /// <summary>Información de la pantalla.</summary>
    public bool PuedeVerificar => !Ocupado && CapturaPendiente is { } c && c.UsuarioId == _usuario;
    /// <summary>Información de la pantalla.</summary>
    public bool RequiereOtraCuenta => CapturaPendiente is { } c && _usuario is { } u && c.UsuarioId != u;
    /// <summary>Información de la pantalla.</summary>
    public event Action<string?>? ErrorSesion;
    internal void ConectarArchivos(ArchivosPlanCuentasAvalonia a) => _archivos = a;
    internal void CambiarUsuario(Guid? usuario)
    {
        _generacion++;
        Cancelar();
        _usuario = usuario;
        Cuenta = new();
        Matriz = new();
        Concepto = new();
        OnPropertyChanged(nameof(Cuenta));
        OnPropertyChanged(nameof(Matriz));
        OnPropertyChanged(nameof(Concepto));
        _csv = null;
        ArchivoCsv = ResolucionCsvId = "";
        Mensaje = null;
        Errores = [];
        RegistrosId = [];
        EvidenciaAprobacion = null;
        Ocupado = false;
        ActualizarEstado();
    }
    partial void OnOcupadoChanged(bool value) => ActualizarEstado();
    private void Cancelar()
    {
        GuardarCuentaCommand.Cancel();
        GuardarMatrizCommand.Cancel();
        GuardarConceptoCommand.Cancel();
        ImportarCommand.Cancel();
        VerificarCommand.Cancel();
        ElegirCsvCommand.Cancel();
        GuardarPlantillaCommand.Cancel();
    }
    [RelayCommand]
    private Task GuardarCuentaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }
        if (!int.TryParse(Cuenta.Nivel, out var nivel))
        {
            Mensaje = "Ingrese el nivel como número entero.";
            return Task.CompletedTask;
        }
        var datos = new CuentaContableDatos
        {
            Codigo = Cuenta.Codigo ?? string.Empty,
            Nombre = Cuenta.Nombre ?? string.Empty,
            Nivel = nivel,
            CodigoPadre = Cuenta.CodigoPadre ?? string.Empty,
            Naturaleza = Cuenta.Naturaleza ?? string.Empty,
            Movimiento = Cuenta.Movimiento,
            ReportableSeps = Cuenta.ReportableSeps,
            UsadaPorCaja = Cuenta.UsadaPorCaja,
            VigenteDesde = Fecha(Cuenta.VigenteDesde),
        };
        return RegistrarAsync("MantenerCuentaContable", "con_plan_cuenta", new MantenerContabilidadSolicitud { Cuenta = datos, ResolucionId = Cuenta.ResolucionId ?? string.Empty }, null, ct);
    }
    [RelayCommand]
    private Task GuardarMatrizAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }
        var datos = new MatrizContableDatos
        {
            TipoId = Matriz.TipoId ?? string.Empty,
            Componente = Matriz.Componente ?? string.Empty,
            ProductoId = Matriz.ProductoId ?? string.Empty,
            SegmentoId = Matriz.SegmentoId ?? string.Empty,
            EstadoCartera = Matriz.EstadoCartera ?? string.Empty,
            CuentaDebeId = Matriz.CuentaDebeId ?? string.Empty,
            CuentaHaberId = Matriz.CuentaHaberId ?? string.Empty,
            VigenteDesde = Fecha(Matriz.VigenteDesde),
        };
        return RegistrarAsync("MantenerMatrizContable", "con_matriz_contable", new MantenerContabilidadSolicitud { Matriz = datos }, null, ct);
    }
    [RelayCommand]
    private Task GuardarConceptoAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }
        var datos = new ConceptoNominaDatos
        {
            Codigo = Concepto.Codigo ?? string.Empty,
            Nombre = Concepto.Nombre ?? string.Empty,
            Tipo = Concepto.Tipo ?? string.Empty,
            Calculo = Concepto.Calculo ?? string.Empty,
            CuentaDebeId = Concepto.CuentaDebeId ?? string.Empty,
            CuentaHaberId = Concepto.CuentaHaberId ?? string.Empty,
            ArticuloId = Concepto.ArticuloId ?? string.Empty,
            VigenteDesde = Fecha(Concepto.VigenteDesde),
        };
        if (!string.IsNullOrWhiteSpace(Concepto.Porcentaje))
        {
            if (!long.TryParse(Concepto.Porcentaje, out var porcentaje))
            {
                Mensaje = "Ingrese el porcentaje como entero en millonésimas.";
                return Task.CompletedTask;
            }
            datos.PorcentajeMillonesimas = porcentaje;
        }
        return RegistrarAsync("MantenerConceptoNomina", "con_concepto_nomina", new MantenerContabilidadSolicitud { Concepto = datos }, null, ct);
    }
    [RelayCommand]
    private Task ImportarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }
        if (_csv is null)
        {
            Mensaje = "Seleccione un archivo CSV.";
            return Task.CompletedTask;
        }
        return RegistrarAsync("CargarPlanCuentas", "con_plan_cuenta", null,
            new CargarPlanCuentasSolicitud { ResolucionId = ResolucionCsvId ?? string.Empty, CsvUtf8 = ByteString.CopyFrom(_csv) }, ct);
    }
    private async Task RegistrarAsync(string operacion, string tabla, MantenerContabilidadSolicitud? mantener, CargarPlanCuentasSolicitud? cargar, CancellationToken ct)
    {
        if (_usuario is not { } usuario || !_canal.IntentarTomarCapturaPantalla())
        {
            Mensaje = "Hay otra operación en curso.";
            return;
        }
        var captura = new Captura(Guid.CreateVersion7(), usuario, operacion, tabla, mantener, cargar);
        _captura = captura;
        var generacion = _generacion;
        Ocupado = true;
        Mensaje = null;
        Errores = [];
        RegistrosId = [];
        EvidenciaAprobacion = null;
        try
        {
            var resultado = await _canal.EjecutarComandoEscritura(captura.Id, (_, token) => EnviarAsync(captura, token),
                (_, token) => ConsultarAsync(captura, false, token), ct);
            if (generacion == _generacion)
            {
                Procesar(resultado);
            }
        }
        finally
        {
            Finalizar(generacion);
        }
    }
    private async Task<ContabilidadRespuesta> EnviarAsync(Captura c, CancellationToken ct)
    {
        var cliente = _canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>();
        if (c.Mantener is { } mantener)
        {
            var solicitud = mantener.Clone();
            solicitud.ComandoId = new ComandoId { Valor = c.Id.ToString("D") };
            using var llamada = cliente.MantenerAsync(solicitud, deadline: Plazo(), cancellationToken: ct);
            return await llamada.ResponseAsync.ConfigureAwait(false);
        }
        var carga = c.Cargar!.Clone();
        carga.ComandoId = new ComandoId { Valor = c.Id.ToString("D") };
        using var llamadaCarga = cliente.CargarPlanCuentasAsync(carga, deadline: Plazo(), cancellationToken: ct);
        return await llamadaCarga.ResponseAsync.ConfigureAwait(false);
    }
    private async Task<ContabilidadRespuesta?> ConsultarAsync(Captura c, bool reenviar, CancellationToken ct)
    {
        var cliente = _canal.Cliente<ServicioComun.ServicioComunClient>();
        using var llamada = cliente.ConsultarEstadoComandoAsync(new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = c.Id.ToString("D") } }, deadline: Plazo(), cancellationToken: ct);
        var estado = await llamada.ResponseAsync.ConfigureAwait(false);
        if (estado.Error is not null || (estado.Encontrado && (estado.Operacion != c.Operacion || estado.EntidadTabla != c.Tabla)))
        {
            return null;
        }
        if (estado.Encontrado && RecuperarResultado(estado) is { } confirmado)
        {
            return confirmado;
        }

        // Sin un resultado confirmado, el usuario puede reenviar el mismo UUID y los mismos datos.
        return reenviar ? await EnviarAsync(c, ct).ConfigureAwait(false) : null;
    }
    private static ContabilidadRespuesta? RecuperarResultado(ConsultaEstadoComandoRespuesta estado)
    {
        if (!Guid.TryParseExact(estado.RegistroId, "D", out var primerId) || primerId == Guid.Empty)
        {
            return null;
        }

        ResultadoConfirmado? registro;
        try
        {
            registro = JsonSerializer.Deserialize<ResultadoConfirmado>(estado.ResultadoJson, OpcionesResultado);
        }
        catch (JsonException)
        {
            return null;
        }

        if (registro?.RegistrosId is not { Length: > 0 } ids || ids[0] != primerId || ids.Contains(Guid.Empty))
        {
            return null;
        }

        var respuesta = new ContabilidadRespuesta();
        if (registro.Aprobacion is { } aprobacion)
        {
            if (aprobacion.ResolucionId == Guid.Empty || aprobacion.ActaId == Guid.Empty || aprobacion.Fecha == default)
            {
                return null;
            }

            respuesta.ResolucionId = aprobacion.ResolucionId.ToString("D");
            respuesta.ActaId = aprobacion.ActaId.ToString("D");
            respuesta.FechaAprobacion = aprobacion.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        respuesta.RegistrosId.AddRange(ids.Select(id => id.ToString("D")));
        return respuesta;
    }

    [RelayCommand]
    private async Task VerificarAsync(CancellationToken ct)
    {
        if (!PuedeVerificar || CapturaPendiente is not { } captura || !_canal.IntentarTomarCapturaPantalla())
        {
            return;
        }
        var generacion = _generacion;
        Ocupado = true;
        try
        {
            var resultado = await _canal.VerificarComandoPendiente((_, token) => ConsultarAsync(captura, true, token), ct);
            if (generacion == _generacion)
            {
                Procesar(resultado);
            }
        }
        finally
        {
            Finalizar(generacion);
        }
    }
    private void Procesar(ResultadoComandoEscritura<ContabilidadRespuesta> resultado)
    {
        if (resultado.Estado != EstadoComandoEscritura.Confirmado || resultado.Valor is not { } respuesta)
        {
            Mostrar(resultado.CodigoError, resultado.Mensaje);
            return;
        }
        Errores = respuesta.ErroresFila.Select(e => new FilaErrorContable(e.Fila, e.Error?.Codigo ?? "", e.Error?.Mensaje ?? "")).ToArray();
        RegistrosId = respuesta.RegistrosId.ToArray();
        EvidenciaAprobacion = string.IsNullOrWhiteSpace(respuesta.ResolucionId) && string.IsNullOrWhiteSpace(respuesta.ActaId) && string.IsNullOrWhiteSpace(respuesta.FechaAprobacion)
            ? null : $"Resolución: {respuesta.ResolucionId} · Acta: {respuesta.ActaId} · Fecha: {respuesta.FechaAprobacion}";
        if (respuesta.Error is { } error)
        {
            Mostrar(error.Codigo, error.Mensaje);
            return;
        }
        Mensaje = Errores.Count > 0 ? "Revise los errores de las filas; no se guardó el lote." : RegistrosId.Count > 0 ? "Operación registrada." : "El servidor no confirmó registros.";
    }
    private void Finalizar(int generacion)
    {
        _canal.LiberarCapturaPantalla();
        if (CapturaPendiente is null)
        {
            _captura = null;
        }
        if (generacion == _generacion)
        {
            Ocupado = false;
        }
    }
    private void Mostrar(string? codigo, string? mensaje)
    {
        if (codigo is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA")
        {
            ErrorSesion?.Invoke(codigo);
            return;
        }
        Mensaje = string.IsNullOrWhiteSpace(mensaje) ? "No se pudo completar la operación." : mensaje;
    }
    private static string Fecha(DateTimeOffset? fecha) => fecha?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
    private DateTime Plazo() => _canal.CalcularPlazoUtc(TimeSpan.FromSeconds(30));
    [RelayCommand]
    private Task ElegirCsvAsync(CancellationToken ct) => EjecutarArchivoAsync(async token =>
    {
        if (_archivos is null)
        {
            Mensaje = "El selector de archivos no está disponible.";
            return;
        }
        await _archivos.SeleccionarAsync(CargarCsvAsync, token);
    }, ct);
    [RelayCommand]
    private Task GuardarPlantillaAsync(CancellationToken ct) => EjecutarArchivoAsync(async token =>
    {
        if (_archivos is null)
        {
            Mensaje = "El selector de archivos no está disponible.";
            return;
        }
        if (await _archivos.GuardarPlantillaAsync(token) && !token.IsCancellationRequested)
        {
            Mensaje = "Plantilla CSV guardada.";
        }
    }, ct);
    private async Task EjecutarArchivoAsync(Func<CancellationToken, Task> accion, CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }
        var generacion = _generacion;
        Ocupado = true;
        try
        {
            await accion(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            if (generacion == _generacion && !ct.IsCancellationRequested)
            {
                Mensaje = "No se pudo acceder al archivo seleccionado.";
            }
        }
        finally
        {
            if (generacion == _generacion)
            {
                Ocupado = false;
            }
        }
    }
    internal async Task CargarCsvAsync(string nombre, Stream contenido, CancellationToken ct)
    {
        var generacion = _generacion;
        _csv = null;
        ArchivoCsv = "";
        using var memoria = new MemoryStream();
        var buffer = ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            while (true)
            {
                var leidos = await contenido.ReadAsync(buffer.AsMemory(), ct);
                if (leidos == 0)
                {
                    break;
                }
                if (memoria.Length + leidos > MaximoCsv)
                {
                    if (generacion == _generacion)
                    {
                        Mensaje = "El CSV supera el límite de 2 MiB.";
                    }
                    return;
                }
                memoria.Write(buffer, 0, leidos);
            }
            if (generacion != _generacion || ct.IsCancellationRequested)
            {
                return;
            }
            _csv = memoria.ToArray();
            ArchivoCsv = Path.GetFileName(nombre.Replace('\\', '/'));
            Mensaje = null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }
    private void NotificarCanal()
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            ActualizarEstado();
        }
        else
        {
            Dispatcher.UIThread.Post(ActualizarEstado);
        }
    }
    private void ActualizarEstado()
    {
        if (Volatile.Read(ref _liberado) != 0)
        {
            return;
        }
        OnPropertyChanged(nameof(PuedeEditar));
        OnPropertyChanged(nameof(PuedeVerificar));
        OnPropertyChanged(nameof(RequiereOtraCuenta));
    }
    /// <summary>Información de la pantalla.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberado, 1) != 0)
        {
            return;
        }
        _generacion++;
        Cancelar();
        _canal.EstadoCambiado -= NotificarCanal;
        _captura = null;
        _csv = null;
        GC.SuppressFinalize(this);
    }
    private sealed record ResultadoConfirmado(Guid[]? RegistrosId, AprobacionConfirmada? Aprobacion);

    private sealed record AprobacionConfirmada(Guid ResolucionId, Guid ActaId, DateOnly Fecha);

    private sealed record Captura(Guid Id, Guid UsuarioId, string Operacion, string Tabla,
        MantenerContabilidadSolicitud? Mantener, CargarPlanCuentasSolicitud? Cargar);
}
