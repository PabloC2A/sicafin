using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Línea capturada en el comprobante de asiento manual antes de enviar.</summary>
public sealed record FilaLineaAsientoEntrada(
    string CuentaContableId,
    long DebeCentavos,
    long HaberCentavos,
    string DebeTexto,
    string HaberTexto,
    string SocioId,
    string Referencia,
    string EtiquetaCuenta = "")
{
    public string CuentaMostrar => string.IsNullOrWhiteSpace(EtiquetaCuenta) ? "Cuenta seleccionada" : EtiquetaCuenta;
}

/// <summary>Asiento registrado o corregido durante la sesión operativa.</summary>
public sealed record FilaAsientoSesionTabla(
    string AsientoId,
    string Numero,
    string Fecha,
    string Tipo,
    string Estado,
    string TotalDebe,
    string TotalHaber)
{
    public string TipoVisible => Tipo switch
    {
        "DIARIO" => "Diario",
        "AJUSTE" => "Ajuste",
        "PROVISION" => "Provisión",
        "DEPRECIACION" => "Depreciación",
        "CIERRE" => "Cierre",
        _ => "Otro",
    };

    public string EstadoVisible => TraducirEstadoAsiento(Estado);

    public string TipoEstadoVisible => Estado switch
    {
        "APROBADO" or "CONTABILIZADO" => "aprobada",
        "RECHAZADO" => "rechazada",
        "REVERSADO" => "anulada",
        _ => "pendiente",
    };

    internal static string TraducirEstadoAsiento(string estado) => estado switch
    {
        "BORRADOR" => "Borrador",
        "PENDIENTE" or "PENDIENTE_APROBACION" => "Pendiente de aprobación",
        "APROBADO" or "CONTABILIZADO" => "Contabilizado",
        "RECHAZADO" => "Rechazado",
        "REVERSADO" => "Reversado",
        _ => "En revisión",
    };
}

public sealed record OpcionTipoAsiento(string Codigo, string Etiqueta);

/// <summary>Contenedor del cajón lateral para registrar un asiento manual.</summary>
public sealed record FormularioAsientoManual(PantallaAsientosContablesViewModel Pantalla);

/// <summary>Contenedor del modal para aprobar o rechazar un asiento manual.</summary>
public sealed record FormularioRevisarAsiento(PantallaAsientosContablesViewModel Pantalla);

/// <summary>Contenedor del modal para corregir, revertir o aprobar el reverso de un asiento.</summary>
public sealed record FormularioReversoAsiento(PantallaAsientosContablesViewModel Pantalla);

/// <summary>Registro contable manual, aprobación/rechazo y reverso de asientos.</summary>
public sealed partial class PantallaAsientosContablesViewModel
    : PantallaEscrituraViewModel, IPantalla
{
    public PantallaAsientosContablesViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorSocioLinea = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioLineaAsync, ConfirmarTextoSocioLineaAsync);
        BuscadorSocioLinea.PropertyChanged += AlEditarBusquedaSocio;
    }

    private readonly List<FilaAsientoSesionTabla> _asientosSesion = [];

    /// <inheritdoc />
    public string Titulo => "Registro contable y revisión de asientos";

    /// <inheritdoc />
    public string Modulo => "Registro y cierre";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.RegistrarAsientoManual,
        CatalogoPermisos.CorregirAsiento,
    ];


    public IReadOnlyList<OpcionTipoAsiento> TiposAsiento { get; } =
    [
        new("DIARIO", "Diario"),
        new("AJUSTE", "Ajuste"),
        new("PROVISION", "Provisión"),
        new("DEPRECIACION", "Depreciación"),
        new("CIERRE", "Cierre"),
    ];

    public ObservableCollection<OpcionCuentaContableCatalogo> CuentasContablesDisponibles { get; } =
        [new OpcionCuentaContableCatalogo(string.Empty, "Seleccione una cuenta contable")];

    public ObservableCollection<FilaLineaAsientoEntrada> LineasEntrada { get; } = [];
    public PaginadorLista<FilaAsientoSesionTabla> PaginadorAsientos { get; } = new(8);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial string TextoBusqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial bool PuedeAsientoManual { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeCorregirAsiento { get; private set; } = true;
    [ObservableProperty] public partial FilaAsientoSesionTabla? AsientoSeleccionado { get; set; }
    [ObservableProperty] public partial FilaLineaAsientoEntrada? LineaSeleccionada { get; set; }

    // --- Tab 0: Registrar asiento manual ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPeriodoAsiento))]
    public partial string PeriodoAsientoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaAsiento { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoAsiento { get; set; } = "DIARIO";
    [ObservableProperty] public partial string GlosaAsiento { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaLineaSeleccionada { get; set; }
    [ObservableProperty] public partial string CuentaLineaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DebeLineaTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string HaberLineaTexto { get; set; } = "0.00";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioLinea))]
    public partial OpcionBusquedaSocio? SocioEncontradoLinea { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioLinea))]
    public partial string SocioLineaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ReferenciaLinea { get; set; } = string.Empty;
    [ObservableProperty] public partial string TotalDebeTexto { get; private set; } = "$ 0.00";
    [ObservableProperty] public partial string TotalHaberTexto { get; private set; } = "$ 0.00";
    [ObservableProperty] public partial string EstadoCuadreTexto { get; private set; } = "Sin líneas";
    [ObservableProperty] public partial string ResumenAsiento { get; private set; } = string.Empty;

    // --- Tab 1: Aprobar o rechazar ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAsientoRevision))]
    public partial string AsientoRevisionId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArqueoRevision))]
    public partial string ArqueoRevisionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string JustificacionExcepcion { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoRechazo { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenRevision { get; private set; } = string.Empty;

    // --- Tab 2: Corregir / aprobar reverso ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAsientoReverso))]
    public partial string AsientoReversoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoReverso { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaReverso { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPeriodoReverso))]
    public partial string PeriodoReversoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string GlosaReverso { get; set; } = string.Empty;
    [ObservableProperty] public partial string JustificacionExcepcionReverso { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCorreccion { get; private set; } = string.Empty;

    public string ResumenPeriodoAsiento => !string.IsNullOrWhiteSpace(PeriodoAsientoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoPeriodoContableId)
        ? "Período contable vinculado desde la sesión."
        : "Sin período vinculado todavía; indique la fecha contable.";

    public string ResumenSocioLinea => SocioEncontradoLinea is { } s
        ? s.Etiqueta
        : !string.IsNullOrWhiteSpace(SocioLineaId)
            ? "Socio vinculado desde la sesión (opcional)."
            : "Opcional: seleccione un socio si desea vincularlo a la línea.";

    public string ResumenAsientoRevision => AsientoSeleccionado is { } a
        ? $"Asiento {a.Numero} ({a.EstadoVisible}) · Debe {a.TotalDebe}"
        : !string.IsNullOrWhiteSpace(AsientoRevisionId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoAsientoId)
            ? "Asiento contable vinculado desde la sesión."
            : "Seleccione un asiento de la tabla para revisar.";

    public string ResumenArqueoRevision => string.IsNullOrWhiteSpace(ArqueoRevisionId)
        ? "Sin arqueo de cierre vinculado (opcional)."
        : "Arqueo de caja vinculado desde la sesión.";

    public string ResumenAsientoReverso => AsientoSeleccionado is { } a
        ? $"Asiento {a.Numero} ({a.EstadoVisible}) · Debe {a.TotalDebe}"
        : !string.IsNullOrWhiteSpace(AsientoReversoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoAsientoId)
            ? "Asiento contable listo para reverso/corrección."
            : "Seleccione un asiento de la tabla para revertir o corregir.";

    public string ResumenPeriodoReverso => !string.IsNullOrWhiteSpace(PeriodoReversoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoPeriodoContableId)
        ? "Período del reverso vinculado desde la sesión."
        : "Opcional: se usará el período de la fecha de reverso.";

    partial void OnCuentaLineaSeleccionadaChanged(OpcionCuentaContableCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.CuentaContableId) || string.IsNullOrWhiteSpace(CuentaLineaId)))
        {
            CuentaLineaId = value.CuentaContableId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(PeriodoAsientoId) && Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoAsientoId = periodoId;
            PeriodoReversoId = periodoId;
        }

        if (string.IsNullOrWhiteSpace(AsientoRevisionId) && Canal.Operativo.UltimoAsientoId is { Length: > 0 } asientoId)
        {
            AsientoRevisionId = asientoId;
            AsientoReversoId = asientoId;
        }

        var (cuentas, _) = await ConsultasRapidasCanal.ListarCuentasContablesAsync(Canal, Plazo(), ct);
        CuentasContablesDisponibles.Clear();
        CuentasContablesDisponibles.Add(new OpcionCuentaContableCatalogo(string.Empty, "Seleccione una cuenta contable"));
        foreach (var cuenta in cuentas)
        {
            CuentasContablesDisponibles.Add(cuenta);
        }

        if (string.IsNullOrWhiteSpace(CuentaLineaId))
        {
            CuentaLineaSeleccionada = CuentasContablesDisponibles[0];
        }
    }

    partial void OnTextoBusquedaChanged(string value) => AplicarFiltroAsientos();

    [RelayCommand]
    private void LimpiarBusquedaAsientos() => TextoBusqueda = string.Empty;

    [RelayCommand]
    private void BuscarAsientos() => AplicarFiltroAsientos();

    [RelayCommand]
    private void AbrirFormularioAsiento()
    {
        if (!PuedeEditar || !PuedeAsientoManual || Ocupado)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(PeriodoAsientoId) && Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoAsientoId = periodoId;
        }

        AbrirDrawerFlotante(new FormularioAsientoManual(this));
    }

    [RelayCommand]
    private void AbrirRevisionAsiento(FilaAsientoSesionTabla? fila)
    {
        if (!PuedeEditar || !PuedeAsientoManual || Ocupado || fila is null)
        {
            return;
        }

        AsientoSeleccionado = fila;
        AsientoRevisionId = fila.AsientoId;
        JustificacionExcepcion = string.Empty;
        MotivoRechazo = string.Empty;
        ResumenRevision = string.Empty;
        AbrirModalFlotante(new FormularioRevisarAsiento(this), 600);
    }

    [RelayCommand]
    private void AbrirReversoAsiento(FilaAsientoSesionTabla? fila)
    {
        if (!PuedeEditar || !PuedeCorregirAsiento || Ocupado || fila is null)
        {
            return;
        }

        AsientoSeleccionado = fila;
        AsientoReversoId = fila.AsientoId;
        MotivoReverso = string.Empty;
        FechaReverso = string.Empty;
        GlosaReverso = string.Empty;
        JustificacionExcepcionReverso = string.Empty;
        ResumenCorreccion = string.Empty;
        if (string.IsNullOrWhiteSpace(PeriodoReversoId) && Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoReversoId = periodoId;
        }

        AbrirModalFlotante(new FormularioReversoAsiento(this), 620);
    }

    public BuscadorSocioPredictivoViewModel BuscadorSocioLinea { get; }

    private Task SeleccionarSocioLineaAsync(OpcionBusquedaSocio socio)
    {
        if (PuedeEditar
            && string.Equals(BuscadorSocioLinea.Texto, socio.Etiqueta, StringComparison.Ordinal)
            && FormatosOperativos.TryParseUuid(socio.SocioId, out var socioId))
        {
            SocioEncontradoLinea = socio;
            SocioLineaId = socioId.ToString("D");
        }

        return Task.CompletedTask;
    }

    private Task ConfirmarTextoSocioLineaAsync(string texto)
    {
        if (texto.Length > 0 && SocioEncontradoLinea is null)
        {
            PublicarAviso(TipoNotificacion.Informacion, "Seleccione un socio de las sugerencias.");
        }

        return Task.CompletedTask;
    }

    private void AlEditarBusquedaSocio(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            SocioEncontradoLinea = null;
            SocioLineaId = string.Empty;
        }
    }

    protected override void AlLiberar()
    {
        BuscadorSocioLinea.PropertyChanged -= AlEditarBusquedaSocio;
        base.AlLiberar();
    }

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.RegistrarAsientoManual),
            sesion.TieneCapacidad(CatalogoPermisos.CorregirAsiento));
    }

    internal void EstablecerAutorizacion(bool puedeAsientoManual, bool puedeCorregirAsiento)
    {
        PuedeAsientoManual = puedeAsientoManual;
        PuedeCorregirAsiento = puedeCorregirAsiento;
        IndicePestana = puedeAsientoManual ? 0 : 2;
    }

    partial void OnAsientoSeleccionadoChanged(FilaAsientoSesionTabla? value)
    {
        if (value is null)
        {
            return;
        }

        AsientoRevisionId = value.AsientoId;
        AsientoReversoId = value.AsientoId;
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoAsientoId = periodoId;
            PeriodoReversoId = periodoId;
        }

        if (Canal.Operativo.UltimoAsientoId is { Length: > 0 } asientoId)
        {
            AsientoRevisionId = asientoId;
            AsientoReversoId = asientoId;
        }

        if (Canal.Operativo.UltimoSocioId is { Length: > 0 } socioId && string.IsNullOrWhiteSpace(SocioLineaId))
        {
            SocioLineaId = socioId;
        }
    }

    [RelayCommand]
    private void AgregarLineaAsiento()
    {
        if (!FormatosOperativos.TryParseUuid(CuentaLineaId, out var cuentaId)
            || !FormatosOperativos.TryParseUuidOpcional(SocioLineaId, out var socioId)
            || !FormatosOperativos.TryParseCentavos(DebeLineaTexto, out var debe, permitirCero: true)
            || !FormatosOperativos.TryParseCentavos(HaberLineaTexto, out var haber, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador válido de cuenta contable, montos no negativos y identificador opcional de socio.");
            return;
        }

        if ((debe == 0 && haber == 0) || (debe > 0 && haber > 0))
        {
            PublicarAviso(TipoNotificacion.Error, "Cada línea debe registrar monto en Debe o en Haber, no en ambos ni en cero.");
            return;
        }

        LineasEntrada.Add(new FilaLineaAsientoEntrada(
            cuentaId.ToString("D"),
            debe,
            haber,
            FormatosOperativos.FormatearDolares(debe),
            FormatosOperativos.FormatearDolares(haber),
            socioId,
            ReferenciaLinea.Trim(),
            CuentaLineaSeleccionada?.Etiqueta ?? string.Empty));
        CuentaLineaSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        BuscadorSocioLinea.Texto = string.Empty;
        SocioEncontradoLinea = null;
        CuentaLineaId = SocioLineaId = ReferenciaLinea = string.Empty;
        DebeLineaTexto = "0.00";
        HaberLineaTexto = "0.00";
        RecalcularTotales();
    }

    [RelayCommand]
    private void QuitarLineaAsiento()
    {
        if (LineaSeleccionada is { } linea)
        {
            LineasEntrada.Remove(linea);
            LineaSeleccionada = null;
            RecalcularTotales();
        }
    }

    [RelayCommand]
    private async Task RegistrarAsientoManualAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeAsientoManual)
        {
            return;
        }

        var perTexto = string.IsNullOrWhiteSpace(PeriodoAsientoId) ? Canal.Operativo.UltimoPeriodoContableId : PeriodoAsientoId;
        if (!FormatosOperativos.TryParseUuid(perTexto, out var periodoId)
            || !FormatosOperativos.TryParseFechaIso(FechaAsiento, out var fecha)
            || string.IsNullOrWhiteSpace(GlosaAsiento))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador del período contable, fecha (DD/MM/AAAA) y glosa del asiento.");
            return;
        }

        if (LineasEntrada.Count < 2)
        {
            PublicarAviso(TipoNotificacion.Error, "Agregue al menos dos líneas para registrar un asiento cuadrado.");
            return;
        }

        if (!LineasEntrada.Any(static l => !string.IsNullOrWhiteSpace(l.Referencia)))
        {
            PublicarAviso(TipoNotificacion.Error, "El asiento manual requiere un documento soporte o referencia en al menos una partida.");
            return;
        }

        var totalDebe = LineasEntrada.Sum(static l => l.DebeCentavos);
        var totalHaber = LineasEntrada.Sum(static l => l.HaberCentavos);
        if (totalDebe <= 0 || totalDebe != totalHaber)
        {
            PublicarAviso(TipoNotificacion.Error, "El total del Debe debe coincidir exactamente con el total del Haber.");
            return;
        }

        var solicitud = new RegistrarAsientoManualSolicitud
        {
            PeriodoContableId = periodoId.ToString("D"),
            Fecha = fecha,
            Tipo = string.IsNullOrWhiteSpace(TipoAsiento) ? "DIARIO" : TipoAsiento,
            Glosa = GlosaAsiento.Trim(),
        };
        solicitud.Lineas.AddRange(LineasEntrada.Select(static l => new LineaAsientoManualDatos
        {
            CuentaContableId = l.CuentaContableId,
            Debe = new Dinero { Centavos = l.DebeCentavos },
            Haber = new Dinero { Centavos = l.HaberCentavos },
            SocioId = l.SocioId,
            Referencia = l.Referencia,
        }));

        await EjecutarEscrituraAsync(
            "D8.RegistrarAsientoManual",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .RegistrarAsientoManualAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar el asiento manual." },
            r =>
            {
                Canal.Operativo.UltimoPeriodoContableId = r.PeriodoContableId;
                Canal.Operativo.UltimoAsientoId = r.AsientoId;
                AsientoRevisionId = r.AsientoId;
                AsientoReversoId = r.AsientoId;
                AgregarOActualizarAsiento(r.AsientoId, r.Numero, r.Fecha, r.Tipo, r.Estado, r.TotalDebe?.Centavos ?? 0, r.TotalHaber?.Centavos ?? 0);
                ResumenAsiento = $"Asiento {r.Numero} ({FilaAsientoSesionTabla.TraducirEstadoAsiento(r.Estado)}) · Cuadra: {(r.Cuadra ? "Sí" : "No")} · Debe {FormatosOperativos.FormatearDolares(r.TotalDebe?.Centavos ?? 0)} · Haber {FormatosOperativos.FormatearDolares(r.TotalHaber?.Centavos ?? 0)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Asiento manual registrado ({r.Numero}).");
            },
            ct);
    }

    [RelayCommand]
    private async Task AprobarAsientoManualAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeAsientoManual)
        {
            return;
        }

        var asTexto = string.IsNullOrWhiteSpace(AsientoRevisionId) ? Canal.Operativo.UltimoAsientoId : AsientoRevisionId;
        if (!FormatosOperativos.TryParseUuid(asTexto, out var asientoId)
            || !FormatosOperativos.TryParseUuidOpcional(ArqueoRevisionId, out var arqueoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del asiento manual (y de arqueo si aplica).");
            return;
        }

        var solicitud = new AprobarAsientoManualSolicitud
        {
            AsientoId = asientoId.ToString("D"),
            ArqueoId = arqueoId,
            JustificacionExcepcion = JustificacionExcepcion.Trim(),
        };

        await EjecutarEscrituraAsync(
            "D8.AprobarAsientoManual",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .AprobarAsientoManualAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo aprobar el asiento manual." },
            r =>
            {
                Canal.Operativo.UltimoAsientoId = r.AsientoId;
                AgregarOActualizarAsiento(r.AsientoId, r.Numero, r.Fecha, r.Tipo, r.Estado, r.TotalDebe?.Centavos ?? 0, r.TotalHaber?.Centavos ?? 0);
                ResumenRevision = $"Asiento {r.Numero} · Estado {FilaAsientoSesionTabla.TraducirEstadoAsiento(r.Estado)} · Excepción segunda persona: {(r.ExcepcionSinSegundaPersona ? "Sí" : "No")}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Asiento aprobado ({r.Numero}).");
            },
            ct);
    }

    [RelayCommand]
    private async Task RechazarAsientoManualAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeAsientoManual)
        {
            return;
        }

        var asTexto = string.IsNullOrWhiteSpace(AsientoRevisionId) ? Canal.Operativo.UltimoAsientoId : AsientoRevisionId;
        if (!FormatosOperativos.TryParseUuid(asTexto, out var asientoId) || string.IsNullOrWhiteSpace(MotivoRechazo))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador del asiento y el motivo de rechazo.");
            return;
        }

        var solicitud = new RechazarAsientoManualSolicitud
        {
            AsientoId = asientoId.ToString("D"),
            Motivo = MotivoRechazo.Trim(),
        };

        await EjecutarEscrituraAsync(
            "D8.RechazarAsientoManual",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .RechazarAsientoManualAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo rechazar el asiento manual." },
            r =>
            {
                AgregarOActualizarAsiento(r.AsientoId, r.Numero, r.Fecha, r.Tipo, r.Estado, r.TotalDebe?.Centavos ?? 0, r.TotalHaber?.Centavos ?? 0);
                ResumenRevision = $"Asiento {r.Numero} rechazado · Estado {FilaAsientoSesionTabla.TraducirEstadoAsiento(r.Estado)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Advertencia, $"Asiento {r.Numero} rechazado.");
            },
            ct);
    }

    [RelayCommand]
    private async Task CorregirAsientoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeCorregirAsiento)
        {
            return;
        }

        var asTexto = string.IsNullOrWhiteSpace(AsientoReversoId) ? Canal.Operativo.UltimoAsientoId : AsientoReversoId;
        if (!FormatosOperativos.TryParseUuid(asTexto, out var asientoId)
            || string.IsNullOrWhiteSpace(MotivoReverso)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaReverso, out var fechaReverso)
            || !FormatosOperativos.TryParseUuidOpcional(PeriodoReversoId, out var periodoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador válido del asiento, motivo del reverso y fecha/período opcionales válidos.");
            return;
        }

        var solicitud = new CorregirAsientoSolicitud
        {
            AsientoId = asientoId.ToString("D"),
            Motivo = MotivoReverso.Trim(),
            FechaReverso = fechaReverso,
            PeriodoContableId = periodoId,
            GlosaReverso = GlosaReverso.Trim(),
        };

        await EjecutarEscrituraAsync(
            "D8.CorregirAsiento",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .CorregirAsientoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo emitir la corrección o reverso del asiento." },
            r =>
            {
                Canal.Operativo.UltimoAsientoId = r.AsientoResultanteId;
                AsientoReversoId = r.AsientoResultanteId;
                AgregarOActualizarAsiento(r.AsientoResultanteId, r.Numero, r.Fecha, r.Tipo, r.Estado, r.TotalDebe?.Centavos ?? 0, r.TotalHaber?.Centavos ?? 0);
                ResumenCorreccion = $"Asiento resultante {r.Numero} ({FilaAsientoSesionTabla.TraducirEstadoAsiento(r.Estado)})";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Corrección contable registrada ({r.Numero}).");
            },
            ct);
    }

    [RelayCommand]
    private async Task AprobarReversoAsientoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeCorregirAsiento)
        {
            return;
        }

        var asTexto = string.IsNullOrWhiteSpace(AsientoReversoId) ? Canal.Operativo.UltimoAsientoId : AsientoReversoId;
        if (!FormatosOperativos.TryParseUuid(asTexto, out var asientoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del asiento de reverso.");
            return;
        }

        var solicitud = new AprobarReversoAsientoSolicitud
        {
            AsientoId = asientoId.ToString("D"),
            JustificacionExcepcion = JustificacionExcepcionReverso.Trim(),
        };

        await EjecutarEscrituraAsync(
            "D8.AprobarReversoAsiento",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .AprobarReversoAsientoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo aprobar el reverso del asiento." },
            r =>
            {
                AgregarOActualizarAsiento(r.AsientoResultanteId, r.Numero, r.Fecha, r.Tipo, r.Estado, r.TotalDebe?.Centavos ?? 0, r.TotalHaber?.Centavos ?? 0);
                ResumenCorreccion = $"Reverso {r.Numero} aprobado ({FilaAsientoSesionTabla.TraducirEstadoAsiento(r.Estado)}) · Cuadra: {(r.Cuadra ? "Sí" : "No")}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Reverso aprobado ({r.Numero}).");
            },
            ct);
    }

    private void RecalcularTotales()
    {
        var debe = LineasEntrada.Sum(static l => l.DebeCentavos);
        var haber = LineasEntrada.Sum(static l => l.HaberCentavos);
        TotalDebeTexto = FormatosOperativos.FormatearDolares(debe);
        TotalHaberTexto = FormatosOperativos.FormatearDolares(haber);
        EstadoCuadreTexto = LineasEntrada.Count == 0
            ? "Sin líneas"
            : debe == haber && debe > 0
                ? "Cuadrado (Debe = Haber)"
                : $"Descuadrado (dif. {FormatosOperativos.FormatearDolares(Math.Abs(debe - haber))})";
    }

    private void AgregarOActualizarAsiento(string id, string numero, string fecha, string tipo, string estado, long debe, long haber)
    {
        _asientosSesion.RemoveAll(a => string.Equals(a.AsientoId, id, StringComparison.OrdinalIgnoreCase));
        _asientosSesion.Insert(0, new FilaAsientoSesionTabla(
            id,
            numero,
            fecha,
            tipo,
            estado,
            FormatosOperativos.FormatearDolares(debe),
            FormatosOperativos.FormatearDolares(haber)));
        AplicarFiltroAsientos();
    }

    private void AplicarFiltroAsientos()
    {
        var termino = TextoBusqueda.Trim();
        if (termino.Length == 0)
        {
            PaginadorAsientos.RefrescarFuente(_asientosSesion);
            return;
        }

        var filtrados = _asientosSesion.Where(a =>
            a.Numero.Contains(termino, StringComparison.OrdinalIgnoreCase)
            || a.TipoVisible.Contains(termino, StringComparison.OrdinalIgnoreCase)
            || a.EstadoVisible.Contains(termino, StringComparison.OrdinalIgnoreCase)
            || a.Fecha.Contains(termino, StringComparison.OrdinalIgnoreCase)).ToList();
        PaginadorAsientos.RefrescarFuente(filtrados);
    }

    protected override void LimpiarFormulario()
    {
        TextoBusqueda = string.Empty;
        PeriodoAsientoId = FechaAsiento = GlosaAsiento = CuentaLineaId = SocioLineaId = ReferenciaLinea = ResumenAsiento =
            AsientoRevisionId = ArqueoRevisionId = JustificacionExcepcion = MotivoRechazo = ResumenRevision =
            AsientoReversoId = MotivoReverso = FechaReverso = PeriodoReversoId = GlosaReverso =
            JustificacionExcepcionReverso = ResumenCorreccion = string.Empty;
        BuscadorSocioLinea.Texto = string.Empty;
        SocioEncontradoLinea = null;
        CuentaLineaSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        TipoAsiento = "DIARIO";
        DebeLineaTexto = "0.00";
        HaberLineaTexto = "0.00";
        LineasEntrada.Clear();
        LineaSeleccionada = null;
        AsientoSeleccionado = null;
        _asientosSesion.Clear();
        PaginadorAsientos.RefrescarFuente(_asientosSesion);
        RecalcularTotales();
    }
}
