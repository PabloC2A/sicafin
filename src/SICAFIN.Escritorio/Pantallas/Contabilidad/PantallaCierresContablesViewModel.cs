using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Data.Converters;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Convierte el código de base de reparto a una etiqueta legible sin modificar el valor enlazado.</summary>
public sealed class EtiquetaBaseRepartoConverter : IValueConverter
{
    public static EtiquetaBaseRepartoConverter Instancia { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value as string)?.Trim().ToUpperInvariant() switch
        {
            "AHORRO_PROMEDIO" => "Ahorro promedio",
            "INTERESES_PAGADOS" => "Intereses pagados",
            "OPERACIONES" => "Operaciones",
            var otro when !string.IsNullOrWhiteSpace(otro) => char.ToUpperInvariant(otro.Replace('_', ' ').ToLowerInvariant()[0]) + otro.Replace('_', ' ').ToLowerInvariant()[1..],
            _ => value,
        };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Cierre mensual de período registrado durante la sesión.</summary>
public sealed record FilaCierrePeriodoSesionTabla(
    string Periodo,
    string FechaCorte,
    int SaldosCongelados,
    string SiguienteMes);

/// <summary>Participación individual por socio en la propuesta o aprobación de cierre anual.</summary>
public sealed record FilaExcedenteSocioTabla(
    int Indice,
    string SocioId,
    string BaseSocio,
    string Valor)
{
    public string ReferenciaVisible => $"Socio #{Indice}";
}

/// <summary>Cierre de período mensual y cierre anual de ejercicio con apertura del siguiente.</summary>
public sealed partial class PantallaCierresContablesViewModel(CanalServicio canal)
    : PantallaConConfirmacionViewModel(canal), IPantalla
{
    private readonly List<FilaExcedenteSocioTabla> _socios = [];
    private readonly List<FilaCierrePeriodoSesionTabla> _cierresSesion = [];
    private PropuestaCierreVigente? _propuestaVigente;

    /// <inheritdoc />
    public string Titulo => "Cierres de período y ejercicio";

    /// <inheritdoc />
    public string Modulo => "Registro y cierre";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.CerrarPeriodoContable,
        CatalogoPermisos.CerrarEjercicioYAbrirElSiguiente,
    ];


    public IReadOnlyList<string> BasesReparto { get; } = ["AHORRO_PROMEDIO", "INTERESES_PAGADOS"];

    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } =
        [new OpcionResolucionOrganoCatalogo(string.Empty, "Sin resolución vinculada")];

    public PaginadorLista<FilaExcedenteSocioTabla> PaginadorSocios { get; } = new(8);
    public PaginadorLista<FilaCierrePeriodoSesionTabla> PaginadorCierresSesion { get; } = new(8);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeCerrarPeriodo { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeCerrarEjercicio { get; private set; } = true;

    // --- Tab 0: Cierre de período ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPeriodoCierre))]
    public partial string PeriodoCierreId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DirectorioRespaldoPeriodo { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCierrePeriodo { get; private set; } = string.Empty;

    // --- Tab 1: Cierre de ejercicio ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEjercicioCierre))]
    public partial string EjercicioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string BaseReparto { get; set; } = "AHORRO_PROMEDIO";
    [ObservableProperty] public partial string PctReservaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionAsambleaSeleccionada { get; set; }
    [ObservableProperty] public partial string ResolucionAsambleaId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAuditoriaControl))]
    public partial string AuditoriaControlId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DirectorioRespaldoEjercicio { get; set; } = string.Empty;
    [ObservableProperty] public partial bool TienePropuestaVigente { get; private set; }
    [ObservableProperty] public partial string ResumenPropuestaEjercicio { get; private set; } = string.Empty;
    [ObservableProperty] public partial string TotalDistribuibleTexto { get; private set; } = "$ 0.00";
    [ObservableProperty] public partial string ResumenAprobacionEjercicio { get; private set; } = string.Empty;

    public string ResumenPeriodoCierre => !string.IsNullOrWhiteSpace(PeriodoCierreId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoPeriodoContableId)
        ? "Período contable activo listo para cierre."
        : "No hay período activo vinculado en la sesión todavía.";

    public string ResumenEjercicioCierre => !string.IsNullOrWhiteSpace(EjercicioId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoEjercicioId)
        ? "Ejercicio contable vinculado desde la sesión."
        : "Cierre primero el último período para vincular el ejercicio.";

    public string ResumenAuditoriaControl => string.IsNullOrWhiteSpace(AuditoriaControlId)
        ? "Sin auditoría de control vinculada (opcional)."
        : "Auditoría de control vinculada desde la sesión.";

    partial void OnResolucionAsambleaSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionAsambleaId)))
        {
            ResolucionAsambleaId = value.ResolucionId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(PeriodoCierreId) && Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoCierreId = periodoId;
        }

        if (string.IsNullOrWhiteSpace(EjercicioId) && Canal.Operativo.UltimoEjercicioId is { Length: > 0 } ejercicioId)
        {
            EjercicioId = ejercicioId;
        }

        var (_, resoluciones, _) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        ResolucionesDisponibles.Clear();
        ResolucionesDisponibles.Add(new OpcionResolucionOrganoCatalogo(string.Empty, "Sin resolución vinculada"));
        foreach (var res in resoluciones)
        {
            ResolucionesDisponibles.Add(res);
        }

        if (string.IsNullOrWhiteSpace(ResolucionAsambleaId))
        {
            ResolucionAsambleaSeleccionada = ResolucionesDisponibles[0];
        }
    }

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.CerrarPeriodoContable),
            sesion.TieneCapacidad(CatalogoPermisos.CerrarEjercicioYAbrirElSiguiente));
    }

    internal void EstablecerAutorizacion(bool puedeCerrarPeriodo, bool puedeCerrarEjercicio)
    {
        PuedeCerrarPeriodo = puedeCerrarPeriodo;
        PuedeCerrarEjercicio = puedeCerrarEjercicio;
        IndicePestana = puedeCerrarPeriodo ? 0 : 1;
        if (!puedeCerrarEjercicio)
        {
            InvalidarPropuesta();
        }
    }

    partial void OnEjercicioIdChanged(string value) => InvalidarPropuesta();
    partial void OnBaseRepartoChanged(string value) => InvalidarPropuesta();
    partial void OnPctReservaTextoChanged(string value) => InvalidarPropuesta();

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoCierreId = periodoId;
        }

        if (Canal.Operativo.UltimoEjercicioId is { Length: > 0 } ejercicioId)
        {
            EjercicioId = ejercicioId;
        }
    }

    [RelayCommand]
    private void CerrarPeriodoContable()
    {
        if (!PuedeEditar || !PuedeCerrarPeriodo)
        {
            return;
        }

        var perTexto = string.IsNullOrWhiteSpace(PeriodoCierreId) ? Canal.Operativo.UltimoPeriodoContableId : PeriodoCierreId;
        if (!FormatosOperativos.TryParseUuid(perTexto, out var periodoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del período contable a cerrar.");
            return;
        }

        var solicitud = new CerrarPeriodoContableSolicitud
        {
            PeriodoContableId = periodoId.ToString("D"),
            DirectorioRespaldo = string.Empty,
        };

        PrepararConfirmacion(
            "Confirmar cierre de período contable",
            "Esta acción congela saldos del período, genera respaldo cifrado y abre el período siguiente.",
            $"Período contable seleccionado\nDirectorio de respaldo: configurado en el servidor",
            "Cerrar período",
            token => EnviarCierrePeriodoAsync(solicitud, token),
            () => PuedeCerrarPeriodo
                && string.Equals(
                    string.IsNullOrWhiteSpace(PeriodoCierreId) ? Canal.Operativo.UltimoPeriodoContableId : PeriodoCierreId,
                    solicitud.PeriodoContableId,
                    StringComparison.OrdinalIgnoreCase));
    }

    private Task EnviarCierrePeriodoAsync(CerrarPeriodoContableSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            "D8.CerrarPeriodoContable",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .CerrarPeriodoContableAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo cerrar el período contable." },
            r =>
            {
                Canal.Operativo.UltimoEjercicioId = r.EjercicioId;
                Canal.Operativo.UltimoPeriodoContableId = string.IsNullOrWhiteSpace(r.SiguientePeriodoContableId)
                    ? r.PeriodoContableId
                    : r.SiguientePeriodoContableId;
                ResumenCierrePeriodo =
                    $"Período {r.Anio}-{r.Mes:D2} · Corte {FechaVisible.Formatear(r.FechaCorte)} · Saldos congelados: {r.CantidadSaldosCongelados} · " +
                    $"Siguiente período: mes {r.SiguienteMes}";
                _cierresSesion.Insert(0, new FilaCierrePeriodoSesionTabla(
                    $"{r.Anio}-{r.Mes:D2}",
                    FechaVisible.Formatear(r.FechaCorte),
                    r.CantidadSaldosCongelados,
                    $"Mes {r.SiguienteMes}"));
                PaginadorCierresSesion.RefrescarFuente(_cierresSesion);
                PublicarAviso(TipoNotificacion.Exito, $"Período {r.Anio}-{r.Mes:D2} cerrado.");
            },
            ct);

    [RelayCommand]
    private async Task ConsultarPropuestaCierreAsync(CancellationToken ct)
    {
        if (!TryLeerParametrosEjercicio(out var ejercicioId, out var baseReparto, out var pctReserva))
        {
            return;
        }

        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado && PuedeCerrarEjercicio,
            async token =>
            {
                var solicitud = new CerrarEjercicioSolicitud
                {
                    EjercicioId = ejercicioId,
                    BaseReparto = baseReparto,
                };
                if (pctReserva is { } pct)
                {
                    solicitud.PctReservaAprobadoMillonesimas = pct;
                }

                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .CerrarEjercicioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                Canal.Operativo.UltimoEjercicioId = r.EjercicioId;
                _propuestaVigente = new PropuestaCierreVigente(r, ejercicioId, baseReparto, pctReserva);
                TienePropuestaVigente = true;
                _socios.Clear();
                var indice = 1;
                foreach (var s in r.Socios)
                {
                    _socios.Add(new FilaExcedenteSocioTabla(
                        indice++,
                        s.SocioId,
                        FormatosOperativos.FormatearDolares(s.BaseSocio?.Centavos ?? 0),
                        FormatosOperativos.FormatearDolares(s.Valor?.Centavos ?? 0)));
                }

                TotalDistribuibleTexto = FormatosOperativos.FormatearDolares(r.MontoDistribuible?.Centavos ?? 0);
                PaginadorSocios.RefrescarFuente(_socios);
                ResumenPropuestaEjercicio =
                    $"Ejercicio {r.Anio} · {(r.EsExcedente ? "Excedente" : "Pérdida/Resultado")}: {FormatosOperativos.FormatearDolares(r.Resultado?.Centavos ?? 0)} · " +
                    $"Reserva ({FormatosOperativos.FormatearPorcentaje(r.PctReservaAplicadoMillonesimas)}): {FormatosOperativos.FormatearDolares(r.ValorReservaLegal?.Centavos ?? 0)} · " +
                    $"Distribuible: {FormatosOperativos.FormatearDolares(r.MontoDistribuible?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Informacion, $"Propuesta de cierre de ejercicio {r.Anio} calculada.");
            },
            InvalidarPropuesta,
            () => TienePropuestaVigente,
            "No se pudo calcular la propuesta de cierre de ejercicio.",
            ct);
    }

    [RelayCommand]
    private void AprobarCierreEjercicio()
    {
        if (!PuedeEditar || !PuedeCerrarEjercicio)
        {
            return;
        }

        if (!TryLeerParametrosEjercicio(out var ejercicioId, out var baseReparto, out var pctReserva))
        {
            return;
        }

        var propuesta = _propuestaVigente;
        if (propuesta is null
            || !string.Equals(propuesta.EjercicioId, ejercicioId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(propuesta.BaseReparto, baseReparto, StringComparison.Ordinal)
            || propuesta.PctReserva != pctReserva)
        {
            InvalidarPropuesta();
            PublicarAviso(TipoNotificacion.Error, "Calcule primero la propuesta de cierre con los parámetros actuales antes de aprobar.");
            return;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(ResolucionAsambleaId, out var resolucionId)
            || !FormatosOperativos.TryParseUuidOpcional(AuditoriaControlId, out var auditoriaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Los identificador opcionales de resolución o auditoría de control son inválidos.");
            return;
        }

        var solicitud = new AprobarCierreEjercicioSolicitud
        {
            EjercicioId = ejercicioId,
            ResolucionAsambleaId = resolucionId,
            AuditoriaControlId = auditoriaId,
            BaseReparto = baseReparto,
            DirectorioRespaldo = string.Empty,
        };
        if (pctReserva is { } pct)
        {
            solicitud.PctReservaAprobadoMillonesimas = pct;
        }

        var r = propuesta.Respuesta;
        PrepararConfirmacion(
            "Confirmar aprobación de cierre de ejercicio",
            "Esta acción contabiliza el cierre anual, distribuye excedentes si aplica y abre el nuevo ejercicio.",
            $"Ejercicio {r.Anio}\nReserva legal: {FormatosOperativos.FormatearDolares(r.ValorReservaLegal?.Centavos ?? 0)}\nDistribuible: {FormatosOperativos.FormatearDolares(r.MontoDistribuible?.Centavos ?? 0)}",
            "Aprobar cierre",
            token => EnviarAprobacionEjercicioAsync(solicitud, token),
            () => PuedeCerrarEjercicio
                && TryLeerParametrosEjercicio(out var ejercicioActual, out var baseActual, out var reservaActual)
                && ejercicioActual == ejercicioId
                && baseActual == baseReparto
                && reservaActual == pctReserva
                && FormatosOperativos.TryParseUuidOpcional(ResolucionAsambleaId, out var resolucionActual)
                && resolucionActual == resolucionId
                && FormatosOperativos.TryParseUuidOpcional(AuditoriaControlId, out var auditoriaActual)
                && auditoriaActual == auditoriaId
                && propuesta == _propuestaVigente);
    }

    private Task EnviarAprobacionEjercicioAsync(AprobarCierreEjercicioSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            "D8.AprobarCierreEjercicio",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .AprobarCierreEjercicioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo aprobar el cierre de ejercicio." },
            r =>
            {
                InvalidarPropuesta();
                if (!string.IsNullOrWhiteSpace(r.SiguienteEjercicioId))
                {
                    Canal.Operativo.UltimoEjercicioId = r.SiguienteEjercicioId;
                }

                if (!string.IsNullOrWhiteSpace(r.SiguientePrimerPeriodoId))
                {
                    Canal.Operativo.UltimoPeriodoContableId = r.SiguientePrimerPeriodoId;
                }

                ResumenAprobacionEjercicio =
                    $"Cierre anual contabilizado · Siguiente ejercicio {r.SiguienteAnio}";
                PublicarAviso(TipoNotificacion.Exito, $"Ejercicio {r.Anio} cerrado y ejercicio {r.SiguienteAnio} abierto.");
            },
            ct);

    private bool TryLeerParametrosEjercicio(out string ejercicioId, out string baseReparto, out long? pctReserva)
    {
        ejercicioId = string.Empty;
        baseReparto = string.IsNullOrWhiteSpace(BaseReparto) ? "OPERACIONES" : BaseReparto;
        pctReserva = null;

        var ejTexto = string.IsNullOrWhiteSpace(EjercicioId) ? Canal.Operativo.UltimoEjercicioId : EjercicioId;
        if (!FormatosOperativos.TryParseUuid(ejTexto, out var ejUuid))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del ejercicio contable.");
            return false;
        }

        ejercicioId = ejUuid.ToString("D");
        if (!string.IsNullOrWhiteSpace(PctReservaTexto))
        {
            if (!FormatosOperativos.TryParsePorcentajeMillonesimas(PctReservaTexto, out var pct, permitirCero: true) || pct > 1_000_000)
            {
                PublicarAviso(TipoNotificacion.Error, "El porcentaje de reserva legal debe estar entre 0 y 100 %.");
                return false;
            }

            pctReserva = pct;
        }

        return true;
    }

    private void InvalidarPropuesta()
    {
        _propuestaVigente = null;
        TienePropuestaVigente = false;
        ResumenPropuestaEjercicio = string.Empty;
        TotalDistribuibleTexto = "$ 0.00";
        _socios.Clear();
        PaginadorSocios.RefrescarFuente(_socios);
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarPropuestaCierreCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarPropuestaCierreCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        CancelarConfirmacion();
        PeriodoCierreId = DirectorioRespaldoPeriodo = ResumenCierrePeriodo =
            EjercicioId = PctReservaTexto = ResolucionAsambleaId = AuditoriaControlId =
            DirectorioRespaldoEjercicio = ResumenAprobacionEjercicio = string.Empty;
        BaseReparto = "AHORRO_PROMEDIO";
        ResolucionAsambleaSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        _cierresSesion.Clear();
        PaginadorCierresSesion.RefrescarFuente(_cierresSesion);
        InvalidarPropuesta();
    }

    private sealed record PropuestaCierreVigente(
        PropuestaCierreEjercicioRespuesta Respuesta,
        string EjercicioId,
        string BaseReparto,
        long? PctReserva);
}
