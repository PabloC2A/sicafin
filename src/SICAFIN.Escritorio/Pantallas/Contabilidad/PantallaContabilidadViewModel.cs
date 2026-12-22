using System.Buffers;
using System.Collections.ObjectModel;
using System.Globalization;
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

/// <summary>Concepto de nómina registrado en la sesión actual.</summary>
public sealed record FilaConceptoSesionTabla(
    string Codigo,
    string Nombre,
    string Tipo,
    string Calculo,
    string VigenteDesde);

/// <summary>Contenedor del cajón lateral para crear cuentas contables.</summary>
public sealed record PanelFormularioCuentaContable(PantallaContabilidadViewModel Pantalla);

/// <summary>Contenedor del cajón lateral para configurar reglas de matriz contable.</summary>
public sealed record PanelFormularioMatrizContable(PantallaContabilidadViewModel Pantalla);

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
    private readonly CanalServicio _canal;
    private ArchivosPlanCuentasAvalonia? _archivos;
    private byte[]? _csv;
    private int _generacion;

    /// <summary>Información de la pantalla.</summary>
    public PantallaContabilidadViewModel(CanalServicio canal) : base(canal)
    {
        _canal = canal;
        _debouncePlanCuentas = new DebouncerConsulta(canal.Reloj);
        _debounceMatrizContable = new DebouncerConsulta(canal.Reloj);
    }
    /// <summary>Información de la pantalla.</summary>
    public string Titulo => "Cuentas contables";
    /// <summary>Información de la pantalla.</summary>
    public string Modulo => "Contabilidad y cierre";
    /// <summary>Información de la pantalla.</summary>
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.MantenerPlanDeCuentasYMatrizContable];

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

    /// <summary>Opciones disponibles para el formulario.</summary>
    public IReadOnlyList<OpcionContable> Naturalezas { get; } = [new("D", "Deudora"), new("A", "Acreedora")];
    /// <summary>Opciones disponibles para el formulario.</summary>
    public IReadOnlyList<OpcionContable> Componentes { get; } =
    [
        new("", "Sin componente"),
        new("CAPITAL", "Capital"),
        new("INTERES", "Interés"),
        new("MORA", "Mora"),
        new("FONDEO_EFECTIVO", "Fondeo: efectivo"),
        new("FONDEO_AHORRO", "Fondeo: ahorro"),
        new("FONDEO_BANCO", "Fondeo: banco"),
        new("FONDEO_APORTACION", "Fondeo: aportación"),
        new("AHORRO", "Ahorro"),
        new("APORTACION_PATRIMONIAL", "Aportación patrimonial"),
        new("FONDO_INSTITUCIONAL", "Fondo institucional"),
        new("CARGO_SOCIO", "Cargo al socio"),
    ];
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
    [NotifyPropertyChangedFor(nameof(TieneRegistros), nameof(ResumenRegistros))]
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

    public ObservableCollection<OpcionCuentaContableCatalogo> CuentasContablesDisponibles { get; } =
        [new OpcionCuentaContableCatalogo(string.Empty, "Seleccione una cuenta contable")];

    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } =
        [new OpcionResolucionOrganoCatalogo(string.Empty, "Sin resolución vinculada")];

    public ObservableCollection<OpcionTipoTransaccionCatalogo> TiposTransaccionDisponibles { get; } =
        [new OpcionTipoTransaccionCatalogo(string.Empty, "Seleccione tipo de transacción")];

    public ObservableCollection<OpcionProductoCreditoCatalogo> ProductosCreditoDisponibles { get; } =
        [new OpcionProductoCreditoCatalogo(string.Empty, string.Empty, "Opcional: todos los productos", "FRANCES", 0, 0, 0, 0, 0)];

    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionCuentaSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionTipoTransaccionCatalogo? TipoMatrizSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionProductoCreditoCatalogo? ProductoMatrizSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaDebeMatrizSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaHaberMatrizSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaDebeConceptoSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaHaberConceptoSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionCsvSeleccionada { get; set; }

    public string ResumenSegmentoMatriz => string.IsNullOrWhiteSpace(Matriz.SegmentoId)
        ? "Sin segmento específico (aplica general)."
        : "Segmento de crédito vinculado.";

    public string ResumenArticuloConcepto => string.IsNullOrWhiteSpace(Concepto.ArticuloId)
        ? "Sin artículo de catálogo vinculado (opcional)."
        : "Artículo de catálogo vinculado.";

    partial void OnResolucionCuentaSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value) =>
        Cuenta.ResolucionId = value?.ResolucionId ?? string.Empty;

    partial void OnTipoMatrizSeleccionadoChanged(OpcionTipoTransaccionCatalogo? value) =>
        Matriz.TipoId = value?.TipoId ?? string.Empty;

    partial void OnProductoMatrizSeleccionadoChanged(OpcionProductoCreditoCatalogo? value) =>
        Matriz.ProductoId = value?.ProductoId ?? string.Empty;

    partial void OnCuentaDebeMatrizSeleccionadaChanged(OpcionCuentaContableCatalogo? value) =>
        Matriz.CuentaDebeId = value?.CuentaContableId ?? string.Empty;

    partial void OnCuentaHaberMatrizSeleccionadaChanged(OpcionCuentaContableCatalogo? value) =>
        Matriz.CuentaHaberId = value?.CuentaContableId ?? string.Empty;

    partial void OnCuentaDebeConceptoSeleccionadaChanged(OpcionCuentaContableCatalogo? value) =>
        Concepto.CuentaDebeId = value?.CuentaContableId ?? string.Empty;

    partial void OnCuentaHaberConceptoSeleccionadaChanged(OpcionCuentaContableCatalogo? value) =>
        Concepto.CuentaHaberId = value?.CuentaContableId ?? string.Empty;

    partial void OnResolucionCsvSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value) =>
        ResolucionCsvId = value?.ResolucionId ?? string.Empty;

    private async Task CargarCatalogosFormularioAsync(CancellationToken ct)
    {
        var plazo = _canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15));
        var (cuentas, _) = await ConsultasRapidasCanal.ListarCuentasContablesAsync(_canal, plazo, ct);
        CuentasContablesDisponibles.Clear();
        CuentasContablesDisponibles.Add(new OpcionCuentaContableCatalogo(string.Empty, "Seleccione una cuenta contable"));
        foreach (var c in cuentas)
        {
            CuentasContablesDisponibles.Add(c);
        }

        if (string.IsNullOrWhiteSpace(Matriz.CuentaDebeId)) { CuentaDebeMatrizSeleccionada = CuentasContablesDisponibles[0]; }
        if (string.IsNullOrWhiteSpace(Matriz.CuentaHaberId)) { CuentaHaberMatrizSeleccionada = CuentasContablesDisponibles[0]; }
        if (string.IsNullOrWhiteSpace(Concepto.CuentaDebeId)) { CuentaDebeConceptoSeleccionada = CuentasContablesDisponibles[0]; }
        if (string.IsNullOrWhiteSpace(Concepto.CuentaHaberId)) { CuentaHaberConceptoSeleccionada = CuentasContablesDisponibles[0]; }

        var (_, resoluciones, _) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(_canal, plazo, ct);
        ResolucionesDisponibles.Clear();
        ResolucionesDisponibles.Add(new OpcionResolucionOrganoCatalogo(string.Empty, "Sin resolución vinculada"));
        foreach (var r in resoluciones)
        {
            ResolucionesDisponibles.Add(r);
        }

        if (string.IsNullOrWhiteSpace(Cuenta.ResolucionId)) { ResolucionCuentaSeleccionada = ResolucionesDisponibles[0]; }
        if (string.IsNullOrWhiteSpace(ResolucionCsvId)) { ResolucionCsvSeleccionada = ResolucionesDisponibles[0]; }

        var (tipos, _) = await ConsultasRapidasCanal.ListarTiposTransaccionAsync(_canal, plazo, ct);
        TiposTransaccionDisponibles.Clear();
        TiposTransaccionDisponibles.Add(new OpcionTipoTransaccionCatalogo(string.Empty, "Seleccione tipo de transacción"));
        foreach (var t in tipos)
        {
            TiposTransaccionDisponibles.Add(t);
        }

        if (string.IsNullOrWhiteSpace(Matriz.TipoId)) { TipoMatrizSeleccionado = TiposTransaccionDisponibles[0]; }

        var (productos, _) = await ConsultasRapidasCanal.ListarProductosCreditoActivosAsync(_canal, plazo, ct);
        ProductosCreditoDisponibles.Clear();
        ProductosCreditoDisponibles.Add(new OpcionProductoCreditoCatalogo(string.Empty, string.Empty, "Opcional: todos los productos", "FRANCES", 0, 0, 0, 0, 0));
        foreach (var p in productos)
        {
            ProductosCreditoDisponibles.Add(p);
        }

        if (string.IsNullOrWhiteSpace(Matriz.ProductoId)) { ProductoMatrizSeleccionado = ProductosCreditoDisponibles[0]; }
    }
    /// <summary>Información de la pantalla.</summary>
    public bool TieneErrores => Errores.Count > 0;
    /// <summary>Información de la pantalla.</summary>
    public bool TieneRegistros => RegistrosId.Count > 0;
    /// <summary>Resumen de registros importados sin exponer identificadores internos.</summary>
    public string ResumenRegistros => RegistrosId.Count == 1
        ? "Se guardó 1 registro."
        : $"Se guardaron {RegistrosId.Count} registros.";
    internal void ConectarArchivos(ArchivosPlanCuentasAvalonia a) => _archivos = a;
    /// <inheritdoc />
    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        SeccionActiva = SeccionContable.Cuenta;
        _generacion++;
        Cancelar();
        _debouncePlanCuentas.Cancelar();
        _debounceMatrizContable.Cancelar();
        ReiniciarConsultasContables();
        Ocupado = false;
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
        ResolucionCuentaSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        ResolucionCsvSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        TipoMatrizSeleccionado = TiposTransaccionDisponibles.FirstOrDefault();
        ProductoMatrizSeleccionado = ProductosCreditoDisponibles.FirstOrDefault();
        CuentaDebeMatrizSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        CuentaHaberMatrizSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        CuentaDebeConceptoSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        CuentaHaberConceptoSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        OnPropertyChanged(nameof(ResumenSegmentoMatriz));
        OnPropertyChanged(nameof(ResumenArticuloConcepto));
        Errores = [];
        RegistrosId = [];
        EvidenciaAprobacion = null;
        _conceptosSesion.Clear();
        PaginadorConceptosSesion.RefrescarFuente(_conceptosSesion);
    }
    private void Cancelar()
    {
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
        if (!int.TryParse(Cuenta.Nivel, NumberStyles.Integer, CultureInfo.InvariantCulture, out var nivel))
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
        return RegistrarAsync("MantenerCuentaContable", EntidadComando.PlanCuentas, new MantenerContabilidadSolicitud { Cuenta = datos, ResolucionId = Cuenta.ResolucionId ?? string.Empty }, null, ct);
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
        return RegistrarAsync("MantenerMatrizContable", EntidadComando.MatrizContable, new MantenerContabilidadSolicitud { Matriz = datos }, null, ct);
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
            if (!long.TryParse(Concepto.Porcentaje, NumberStyles.Integer, CultureInfo.InvariantCulture, out var porcentaje))
            {
                PublicarAviso(TipoNotificacion.Error, "Ingrese el porcentaje como entero en millonésimas.");
                return Task.CompletedTask;
            }
            datos.PorcentajeMillonesimas = porcentaje;
        }
        return RegistrarAsync("MantenerConceptoNomina", EntidadComando.ConceptoNomina, new MantenerContabilidadSolicitud { Concepto = datos }, null, ct);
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
        return RegistrarAsync("CargarPlanCuentas", EntidadComando.PlanCuentas, null,
            new CargarPlanCuentasSolicitud { ResolucionId = ResolucionCsvId ?? string.Empty, CsvUtf8 = ByteString.CopyFrom(_csv) }, ct);
    }
    private Task RegistrarAsync(string operacion, EntidadComando entidad, MantenerContabilidadSolicitud? mantener, CargarPlanCuentasSolicitud? cargar, CancellationToken ct)
    {
        Captura? captura = null;
        Errores = [];
        RegistrosId = [];
        EvidenciaAprobacion = null;
        _planModificadoPendienteReconsulta = false;
        return EjecutarYReconsultarContabilidadAsync(
            operacion,
            entidad,
            (id, token) => EnviarAsync(captura = new Captura(id, operacion, entidad, mantener, cargar), token),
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
        var (estado, coincide) = await VerificadorComprobanteComando.ConsultarEstadoAsync(
            _canal, c.Id, c.Operacion, c.Entidad, TimeSpan.FromSeconds(30), ct).ConfigureAwait(false);
        if (!coincide)
        {
            return null;
        }
        if (estado.Encontrado && RecuperarResultado(estado) is { } confirmado)
        {
            return confirmado;
        }

        // Sin un resultado confirmado, el usuario puede reenviar el mismo identificador y los mismos datos.
        return reenviar ? await EnviarAsync(c, ct).ConfigureAwait(false) : null;
    }
    private static ContabilidadRespuesta? RecuperarResultado(ConsultaEstadoComandoRespuesta estado)
    {
        if (!Guid.TryParseExact(estado.RegistroId, "D", out var primerId) || primerId == Guid.Empty)
        {
            return null;
        }

        var registro = VerificadorComprobanteComando.IntentarDeserializar<ResultadoConfirmado>(estado.ResultadoJson);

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

    private void Procesar(ResultadoComandoEscritura<ContabilidadRespuesta> resultado, string operacion)
    {
        if (resultado.Estado != EstadoComandoEscritura.Confirmado || resultado.Valor is not { } respuesta)
        {
            Mostrar(resultado.CodigoError, resultado.Mensaje);
            return;
        }
        Errores = respuesta.ErroresFila.Select(e => new FilaErrorContable(e.Fila, e.Error?.Codigo ?? "", e.Error?.Mensaje ?? "")).ToArray();
        RegistrosId = respuesta.RegistrosId.ToArray();
        EvidenciaAprobacion = string.IsNullOrWhiteSpace(respuesta.ResolucionId) && string.IsNullOrWhiteSpace(respuesta.ActaId) && string.IsNullOrWhiteSpace(respuesta.FechaAprobacion)
            ? null : $"Resolución y acta registradas · Fecha: {FechaVisible.Formatear(respuesta.FechaAprobacion)}";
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
            CerrarFormularioFlotanteAlExito();
            if (operacion == "MantenerConceptoNomina")
            {
                RegistrarConceptoEnSesion();
            }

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
            Ocupado = false;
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
        _debouncePlanCuentas.Dispose();
        _debounceMatrizContable.Dispose();
        CancelarConsultasContables();
        _csv = null;
        _archivos = null;
        base.AlLiberar();
    }
    private sealed record ResultadoConfirmado(Guid[]? RegistrosId, AprobacionConfirmada? Aprobacion);

    private sealed record AprobacionConfirmada(Guid ResolucionId, Guid ActaId, DateOnly Fecha);

    private sealed record Captura(Guid Id, string Operacion, EntidadComando Entidad,
        MantenerContabilidadSolicitud? Mantener, CargarPlanCuentasSolicitud? Cargar);
}
