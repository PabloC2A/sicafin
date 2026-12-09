using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Datos de FilaErrorContable.</summary>
public sealed record FilaErrorContable(long Fila, string Codigo, string Mensaje);

/// <summary>Opción de un formulario contable.</summary>
public sealed record OpcionContable(string Codigo, string Nombre);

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

/// <summary>Datos de PantallaContabilidadViewModel.</summary>
public sealed partial class PantallaContabilidadViewModel : PantallaEscrituraViewModel, IPantalla
{
    private const int MaximoCsv = 2 * 1024 * 1024;
    private static readonly JsonSerializerOptions OpcionesResultado = new(JsonSerializerDefaults.Web);
    private readonly CanalServicio _canal;
    private ArchivosPlanCuentasAvalonia? _archivos;
    private byte[]? _csv;
    private int _generacion;

    /// <summary>Información de la pantalla.</summary>
    public PantallaContabilidadViewModel(CanalServicio canal) : base(canal)
    {
        _canal = canal;
    }
    /// <summary>Información de la pantalla.</summary>
    public string Titulo => "Cuentas contables";
    /// <summary>Información de la pantalla.</summary>
    public string Modulo => "Contabilidad y cierre";
    /// <summary>Información de la pantalla.</summary>
    public IReadOnlyList<string> Permisos { get; } = ["d8.mantener_plan_de_cuentas_y_matriz_contable"];

    /// <summary>Formulario visible, seleccionado desde las pestañas de Cuentas contables.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloSeccion), nameof(MostrarCuenta), nameof(MostrarMatriz), nameof(MostrarNomina), nameof(MostrarImportacion), nameof(IndiceSeccion))]
    public partial SeccionContable SeccionActiva { get; internal set; }

    /// <summary>Índice de la pestaña activa de Cuentas contables.</summary>
    public int IndiceSeccion
    {
        get => (int)SeccionActiva;
        set => ElegirSeccion((SeccionContable)value);
    }

    /// <summary>Título del formulario visible.</summary>
    public string TituloSeccion => NombreSeccion(SeccionActiva);

    /// <summary>Presenta el mantenimiento de cuentas.</summary>
    public bool MostrarCuenta => SeccionActiva == SeccionContable.Cuenta;

    /// <summary>Presenta la matriz contable.</summary>
    public bool MostrarMatriz => SeccionActiva == SeccionContable.Matriz;

    /// <summary>Presenta el formulario de conceptos de nómina.</summary>
    public bool MostrarNomina => SeccionActiva == SeccionContable.Nomina;

    /// <summary>Presenta la importación del plan de cuentas.</summary>
    public bool MostrarImportacion => SeccionActiva == SeccionContable.Importacion;

    internal static string NombreSeccion(SeccionContable seccion) => seccion switch
    {
        SeccionContable.Cuenta => "Plan de cuentas",
        SeccionContable.Matriz => "Matriz contable",
        SeccionContable.Nomina => "Conceptos de nómina",
        SeccionContable.Importacion => "Importar plan de cuentas",
        _ => throw new ArgumentOutOfRangeException(nameof(seccion)),
    };

    [RelayCommand]
    private void ElegirSeccion(SeccionContable seccion)
    {
        if (!Ocupado && Enum.IsDefined(seccion))
        {
            SeccionActiva = seccion;
        }
    }

    internal override string RolRequerido => "CONTADOR";
    /// <summary>Opciones disponibles para el formulario.</summary>
    public IReadOnlyList<OpcionContable> Naturalezas { get; } = [new("D", "Deudora"), new("A", "Acreedora")];
    /// <summary>Opciones disponibles para el formulario.</summary>
    public IReadOnlyList<OpcionContable> Componentes { get; } = [new("", "Sin componente"), new("CAPITAL", "Capital"), new("INTERES", "Interés"), new("MORA", "Mora")];
    /// <summary>Opciones disponibles para el formulario.</summary>
    public IReadOnlyList<OpcionContable> EstadosCartera { get; } = [new("", "Sin estado"), new("POR_VENCER", "Por vencer"), new("NO_DEVENGA", "No devenga"), new("VENCIDA", "Vencida"), new("CASTIGADA", "Castigada")];
    /// <summary>Opciones disponibles para el formulario.</summary>
    public IReadOnlyList<OpcionContable> TiposConcepto { get; } = [new("INGRESO", "Ingreso"), new("DESCUENTO", "Descuento"), new("APORTE_PATRONAL", "Aporte patronal"), new("PROVISION", "Provisión")];
    /// <summary>Opciones disponibles para el formulario.</summary>
    public IReadOnlyList<OpcionContable> FormasCalculo { get; } = [new("FIJO", "Fijo"), new("PORCENTAJE", "Porcentaje"), new("MANUAL", "Manual")];
    /// <summary>Información de la pantalla.</summary>
    public FormularioCuentaContable Cuenta { get; private set; } = new();
    /// <summary>Información de la pantalla.</summary>
    public FormularioMatrizContable Matriz { get; private set; } = new();
    /// <summary>Información de la pantalla.</summary>
    public FormularioConceptoContable Concepto { get; private set; } = new();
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
    internal void ConectarArchivos(ArchivosPlanCuentasAvalonia a) => _archivos = a;
    /// <inheritdoc />
    protected override void AlCambiarUsuario()
    {
        SeccionActiva = SeccionContable.Cuenta;
        _generacion++;
        Cancelar();
        ReiniciarConsultasContables();
    }
    /// <inheritdoc />
    protected override void LimpiarFormulario()
    {
        Cuenta = new();
        Matriz = new();
        Concepto = new();
        OnPropertyChanged(nameof(Cuenta));
        OnPropertyChanged(nameof(Matriz));
        OnPropertyChanged(nameof(Concepto));
        _csv = null;
        ArchivoCsv = ResolucionCsvId = "";
        Errores = [];
        RegistrosId = [];
        EvidenciaAprobacion = null;
    }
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
            PublicarAviso(TipoNotificacion.Error, "Ingrese el nivel como número entero.");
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
            VigenteDesde = FechaIso(Cuenta.VigenteDesde),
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
            VigenteDesde = FechaIso(Matriz.VigenteDesde),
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
            VigenteDesde = FechaIso(Concepto.VigenteDesde),
        };
        if (!string.IsNullOrWhiteSpace(Concepto.Porcentaje))
        {
            if (!long.TryParse(Concepto.Porcentaje, out var porcentaje))
            {
                PublicarAviso(TipoNotificacion.Error, "Ingrese el porcentaje como entero en millonésimas.");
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
            PublicarAviso(TipoNotificacion.Error, "Seleccione un archivo CSV.");
            return Task.CompletedTask;
        }
        return RegistrarAsync("CargarPlanCuentas", "con_plan_cuenta", null,
            new CargarPlanCuentasSolicitud { ResolucionId = ResolucionCsvId ?? string.Empty, CsvUtf8 = ByteString.CopyFrom(_csv) }, ct);
    }
    private Task RegistrarAsync(string operacion, string tabla, MantenerContabilidadSolicitud? mantener, CargarPlanCuentasSolicitud? cargar, CancellationToken ct)
    {
        Captura? captura = null;
        Errores = [];
        RegistrosId = [];
        EvidenciaAprobacion = null;
        _planModificadoPendienteReconsulta = false;
        return EjecutarYReconsultarContabilidadAsync(
            operacion,
            tabla,
            (id, token) => EnviarAsync(captura = new Captura(id, operacion, tabla, mantener, cargar), token),
            (id, reenviar, token) => ConsultarAsync(captura!, reenviar, token),
            ct);
    }
    private async Task<ContabilidadRespuesta> EnviarAsync(Captura c, CancellationToken ct)
    {
        var cliente = _canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>();
        if (c.Mantener is { } mantener)
        {
            var solicitud = mantener.Clone();
            solicitud.ComandoId = new ComandoId { Valor = c.Id.ToString("D") };
            using var llamada = cliente.MantenerAsync(solicitud, deadline: Plazo(30), cancellationToken: ct);
            return await llamada.ResponseAsync.ConfigureAwait(false);
        }
        var carga = c.Cargar!.Clone();
        carga.ComandoId = new ComandoId { Valor = c.Id.ToString("D") };
        using var llamadaCarga = cliente.CargarPlanCuentasAsync(carga, deadline: Plazo(30), cancellationToken: ct);
        return await llamadaCarga.ResponseAsync.ConfigureAwait(false);
    }
    private async Task<ContabilidadRespuesta?> ConsultarAsync(Captura c, bool reenviar, CancellationToken ct)
    {
        var cliente = _canal.Cliente<ServicioComun.ServicioComunClient>();
        using var llamada = cliente.ConsultarEstadoComandoAsync(new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = c.Id.ToString("D") } }, deadline: Plazo(30), cancellationToken: ct);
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
            ? null : $"Resolución: {respuesta.ResolucionId} · Acta: {respuesta.ActaId} · Fecha: {FechaVisible.Formatear(respuesta.FechaAprobacion)}";
        if (respuesta.Error is { } error)
        {
            Mostrar(error.Codigo, error.Mensaje);
            return;
        }
        if (Errores.Count > 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Revise los errores de las filas; no se guardó el lote.");
        }
        else if (RegistrosId.Count > 0)
        {
            PublicarAviso(TipoNotificacion.Exito, "Operación registrada.");
            _planModificadoPendienteReconsulta = true;
        }
        else
        {
            PublicarAviso(TipoNotificacion.Advertencia, "El servidor no confirmó registros.");
        }
    }
    private void Mostrar(string? codigo, string? mensaje)
    {
        if (codigo is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA")
        {
            NotificarErrorSesion(codigo);
            return;
        }
        PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(mensaje) ? "No se pudo completar la operación." : mensaje, codigo);
    }
    [RelayCommand]
    private Task ElegirCsvAsync(CancellationToken ct) => EjecutarArchivoAsync(async token =>
    {
        if (_archivos is null)
        {
            PublicarAviso(TipoNotificacion.Error, "El selector de archivos no está disponible.");
            return;
        }
        await _archivos.SeleccionarAsync(CargarCsvAsync, token);
    }, ct);
    [RelayCommand]
    private Task GuardarPlantillaAsync(CancellationToken ct) => EjecutarArchivoAsync(async token =>
    {
        if (_archivos is null)
        {
            PublicarAviso(TipoNotificacion.Error, "El selector de archivos no está disponible.");
            return;
        }
        if (await _archivos.GuardarPlantillaAsync(token) && !token.IsCancellationRequested)
        {
            PublicarAviso(TipoNotificacion.Exito, "Plantilla CSV guardada.");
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
                PublicarAviso(TipoNotificacion.Error, "No se pudo acceder al archivo seleccionado.");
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
                        PublicarAviso(TipoNotificacion.Error, "El CSV supera el límite de 2 MiB.");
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
    /// <inheritdoc />
    protected override void AlLiberar()
    {
        _generacion++;
        Cancelar();
        CancelarConsultasContables();
        _csv = null;
    }
    private sealed record ResultadoConfirmado(Guid[]? RegistrosId, AprobacionConfirmada? Aprobacion);

    private sealed record AprobacionConfirmada(Guid ResolucionId, Guid ActaId, DateOnly Fecha);

    private sealed record Captura(Guid Id, string Operacion, string Tabla,
        MantenerContabilidadSolicitud? Mantener, CargarPlanCuentasSolicitud? Cargar);
}
