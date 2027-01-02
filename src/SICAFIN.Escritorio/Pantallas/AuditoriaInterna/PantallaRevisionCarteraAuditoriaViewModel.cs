using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.AuditoriaInterna;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Evaluación editable de un expediente de la muestra, con su referencia interna.</summary>
public sealed partial class EvaluacionCarteraFila(string id, string operacion, string resultado, string observaciones) : ObservableObject
{
    internal string Id { get; } = id;
    public string Operacion { get; } = operacion;
    public IReadOnlyList<string> Resultados { get; } = ["Conforme", "Observado"];
    [ObservableProperty] public partial string Resultado { get; set; } = resultado == "OBSERVADO" ? "Observado" : "Conforme";
    [ObservableProperty] public partial string Observaciones { get; set; } = observaciones;
    internal ExpedienteRevisadoEntradaContrato Solicitud() => new()
    {
        ExpedienteCreditoId = Id,
        Resultado = Resultado == "Observado" ? "OBSERVADO" : "CONFORME",
        Observaciones = Observaciones
    };
}

/// <summary>Muestreo priorizado, dictamen y consulta de revisiones de cartera.</summary>
public sealed partial class PantallaRevisionCarteraAuditoriaViewModel(CanalServicio canal)
    : PantallaOperativaViewModel(canal), IPantalla
{
    private bool _aplicandoRevision;
    /// <inheritdoc />
    public string Titulo => "Muestreo y revisión de cartera";

    /// <inheritdoc />
    public string Modulo => "Auditoría interna";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RevisarCartera];


    private ListadoAuditoriaViewModel? _listado;
    public ListadoAuditoriaViewModel Listado => _listado ??= new(
        [new(string.Empty, "Todos"), new("MENSUAL", "Mensual"), new("TRIMESTRAL", "Trimestral")],
        (busqueda, filtro, pagina, tamanoPagina, ct) => Cliente.ListarRevisionesCarteraAsync(
            new ListarRevisionesCarteraSolicitud { Busqueda = busqueda, Filtro = filtro, Pagina = pagina, TamanoPagina = tamanoPagina },
            deadline: Plazo(), cancellationToken: ct),
        async id =>
        {
            ConsultaRevisionId = id;
            await ConsultarRevisionCommand.ExecuteAsync(null);
        },
        () => ConsultaRevisionId = string.Empty,
        () => VersionSesion, EsSesionVigente, () => UsuarioActualId is not null, () => Canal.SesionBloqueada, NotificarErrorSesion);

    private ServicioAuditoriaInterna.ServicioAuditoriaInternaClient Cliente =>
        Canal.Cliente<ServicioAuditoriaInterna.ServicioAuditoriaInternaClient>();

    public IReadOnlyList<string> Periodicidades { get; } = ["MENSUAL", "TRIMESTRAL", "SEMESTRAL", "ANUAL"];

    public TablaTextoViewModel TablaMuestra { get; } = new("EXPEDIENTE", "OPERACIÓN", "SALDO", "MORA / EXCEP.", "SUGERENCIA");
    public TablaTextoViewModel TablaRevisados { get; } = new("EXPEDIENTE", "RESULTADO", "OBSERVACIONES", string.Empty, string.Empty);
    public ObservableCollection<EvaluacionCarteraFila> Evaluaciones { get; } = [];
    public PaginadorLista<EvaluacionCarteraFila> PaginadorEvaluaciones { get; } = new(8);
    public int TotalMuestra => TablaMuestra.Paginador.TotalRegistros;
    public int TotalRevisados => TablaRevisados.Paginador.TotalRegistros;
    public bool SinMuestra => TotalMuestra == 0;

    // Muestreo
    [ObservableProperty] public partial string MuestraFechaDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string MuestraFechaHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string TamanoMuestraTexto { get; set; } = "10";
    [ObservableProperty] public partial string ResumenMuestra { get; private set; } = string.Empty;

    // Registro revisión
    [ObservableProperty] public partial string Periodicidad { get; set; } = "TRIMESTRAL";
    [ObservableProperty] public partial string MorosidadAmpliadaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string CoberturaProvisionesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string Conclusiones { get; set; } = string.Empty;
    [ObservableProperty] public partial string ExpedientesTexto { get; set; } = string.Empty;

    // Consulta por UUID
    [ObservableProperty] public partial string ConsultaRevisionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenRevision { get; private set; } = string.Empty;

    [RelayCommand]
    private void PrecargarDesdeSesion() =>
        ConsultaRevisionId = Canal.Operativo.UltimaRevisionCarteraId ?? string.Empty;

    [RelayCommand]
    private Task SeleccionarMuestraAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseFechaIso(MuestraFechaDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIso(MuestraFechaHasta, out var hasta))
        {
            AvisarError("Verifique las fechas de muestreo (DD/MM/AAAA).");
            return Task.CompletedTask;
        }

        var solicitud = new SeleccionarMuestraCarteraSolicitud
        {
            FechaDesde = desde,
            FechaHasta = hasta,
        };
        if (!string.IsNullOrWhiteSpace(TamanoMuestraTexto))
        {
            if (!FormatosOperativos.TryParseEntero(TamanoMuestraTexto, 1, 500, out var tamano))
            {
                AvisarError("El tamaño de muestra debe estar entre 1 y 500.");
                return Task.CompletedTask;
            }

            solicitud.TamanoMuestra = tamano;
        }

        return LeerAsync(
            token => Cliente.SeleccionarMuestraCarteraAsync(solicitud, deadline: Plazo(), cancellationToken: token),
            static r => r.Exito && r.Muestra is not null,
            static r => r.Error,
            r =>
            {
                var m = r.Muestra;
                TablaMuestra.Cargar(m.Elementos.Select(e => new FilaTexto(
                    FormatosOperativos.FormatearReferencia(e.ExpedienteCreditoId),
                    e.NumeroOperacion,
                    FormatosOperativos.FormatearDolares(e.SaldoCapital),
                    $"{e.DiasMora} d / {e.CantidadExcepciones} excep.",
                    EtiquetaResultado(e.ResultadoSugerido),
                    e.ExpedienteCreditoId)));
                LimpiarEvaluaciones();
                foreach (var e in m.Elementos)
                {
                    var fila = new EvaluacionCarteraFila(e.ExpedienteCreditoId, e.NumeroOperacion, e.ResultadoSugerido, e.ObservacionesSugeridas);
                    fila.PropertyChanged += EvaluacionCambiada;
                    Evaluaciones.Add(fila);
                }
                OnPropertyChanged(nameof(TotalMuestra));
                OnPropertyChanged(nameof(SinMuestra));
                MorosidadAmpliadaTexto = (m.MorosidadAmpliada / 10_000m).ToString("0.00", CultureInfo.InvariantCulture);
                CoberturaProvisionesTexto = (m.CoberturaProvisiones / 10_000m).ToString("0.00", CultureInfo.InvariantCulture);
                var lineas = new StringBuilder();
                foreach (var e in m.Elementos)
                {
                    lineas.Append(e.ExpedienteCreditoId).Append('|')
                        .Append(string.IsNullOrWhiteSpace(e.ResultadoSugerido) ? "CONFORME" : e.ResultadoSugerido).Append('|')
                        .AppendLine(e.ObservacionesSugeridas);
                }

                PaginadorEvaluaciones.RefrescarFuente(Evaluaciones);
                ExpedientesTexto = lineas.ToString().TrimEnd();
                ResumenMuestra = $"Créditos período: {m.TotalCreditosPeriodo} · Morosidad ampliada: {FormatosOperativos.FormatearPorcentaje(m.MorosidadAmpliada)} · Cobertura: {FormatosOperativos.FormatearPorcentaje(m.CoberturaProvisiones)}.";
                AvisarExito($"Muestra seleccionada ({m.Elementos.Count} expediente(s)).");
            },
            "No se pudo seleccionar la muestra de cartera.",
            ct,
            LimpiarMuestra);
    }

    [RelayCommand]
    private void SolicitarRevision()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(MuestraFechaDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIso(MuestraFechaHasta, out var hasta)
            || string.IsNullOrWhiteSpace(Conclusiones)
            || !ObtenerExpedientes(out var expedientes))
        {
            AvisarError("Verifique el período, las conclusiones y los expedientes revisados.");
            return;
        }

        var solicitud = new RevisarCarteraSolicitud
        {
            Periodicidad = Periodicidad,
            FechaDesde = desde,
            FechaHasta = hasta,
            Conclusiones = Conclusiones.Trim(),
        };
        solicitud.Expedientes.AddRange(expedientes);

        if (!string.IsNullOrWhiteSpace(MorosidadAmpliadaTexto))
        {
            if (!FormatosOperativos.TryParsePorcentajeMillonesimas(MorosidadAmpliadaTexto, out var morosidad, permitirCero: true))
            {
                AvisarError("La morosidad ampliada (%) no es válida.");
                return;
            }

            solicitud.MorosidadAmpliada = morosidad;
        }

        if (!string.IsNullOrWhiteSpace(CoberturaProvisionesTexto))
        {
            if (!FormatosOperativos.TryParsePorcentajeMillonesimas(CoberturaProvisionesTexto, out var cobertura, permitirCero: true))
            {
                AvisarError("La cobertura de provisiones (%) no es válida.");
                return;
            }

            solicitud.CoberturaProvisiones = cobertura;
        }

        Confirmar(
            "Registrar revisión de cartera",
            $"Se registrará la revisión {Periodicidad} ({desde}..{hasta}) con {expedientes.Count} expediente(s) evaluado(s).",
            "Registrar revisión",
            ct => EscribirAsync(
                "D14.RevisarCartera",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.RevisarCarteraAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Revision is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar la revisión de cartera."),
                r => CargarRevision(r.Revision, "Revisión de cartera registrada."),
                ct));
    }

    [RelayCommand]
    private Task ConsultarRevisionAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuid(ConsultaRevisionId, out var revisionId))
        {
            AvisarError("Ingrese el identificador de la revisión de cartera.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token =>
            {
                LimpiarRevision();
                return Cliente.ConsultarRevisionCarteraAsync(
                    new ConsultarRevisionCarteraSolicitud { RevisionCarteraId = revisionId.ToString("D") },
                    deadline: Plazo(),
                    cancellationToken: token);
            },
            static r => r.Exito && r.Revision is not null,
            static r => r.Error,
            r => CargarRevision(r.Revision, "Revisión de cartera consultada."),
            "No se pudo consultar la revisión de cartera.",
            ct,
            LimpiarRevision);
    }

    private void CargarRevision(RevisionCarteraContrato r, string aviso)
    {
        Canal.Operativo.UltimaRevisionCarteraId = r.RevisionCarteraId;
        _aplicandoRevision = true;
        try { ConsultaRevisionId = r.RevisionCarteraId; }
        finally { _aplicandoRevision = false; }
        TablaRevisados.Cargar(r.Expedientes.Select(e => new FilaTexto(
            FormatosOperativos.FormatearReferencia(e.ExpedienteCreditoId),
            EtiquetaResultado(e.Resultado),
            e.Observaciones)));
        OnPropertyChanged(nameof(TotalRevisados));
        ResumenRevision =
            $"Revisión {FormatosOperativos.FormatearReferencia(r.RevisionCarteraId)} ({EtiquetaPeriodicidad(r.Periodicidad)} · Corte {FechaVisible.Formatear(r.FechaCorte)}) · " +
            $"Morosidad {FormatosOperativos.FormatearPorcentaje(r.MorosidadAmpliada)} · " +
            $"Cobertura {FormatosOperativos.FormatearPorcentaje(r.CoberturaProvisiones)} · {r.Conclusiones}";
        AvisarExito(aviso);
    }

    private static string EtiquetaResultado(string valor) => valor switch
    {
        "CONFORME" => "Conforme",
        "OBSERVADO" => "Observado",
        _ => "No especificado"
    };

    private static string EtiquetaPeriodicidad(string valor) => valor switch
    {
        "MENSUAL" => "Mensual",
        "TRIMESTRAL" => "Trimestral",
        "SEMESTRAL" => "Semestral",
        "ANUAL" => "Anual",
        _ => "No especificada"
    };

    private bool ObtenerExpedientes(out List<ExpedienteRevisadoEntradaContrato> lista)
    {
        if (Evaluaciones.Count == 0)
        {
            return TryParsearExpedientes(ExpedientesTexto, out lista);
        }
        lista = Evaluaciones.Select(e => e.Solicitud()).ToList();
        return true;
    }

    private static bool TryParsearExpedientes(string texto, out List<ExpedienteRevisadoEntradaContrato> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return false;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', 3, StringSplitOptions.TrimEntries);
            if (partes.Length < 2
                || !FormatosOperativos.TryParseUuid(partes[0], out var exp)
                || string.IsNullOrWhiteSpace(partes[1]))
            {
                return false;
            }

            lista.Add(new ExpedienteRevisadoEntradaContrato
            {
                ExpedienteCreditoId = exp.ToString("D"),
                Resultado = partes[1],
                Observaciones = partes.Length > 2 ? partes[2] : string.Empty,
            });
        }

        return lista.Count > 0;
    }

    private void LimpiarMuestra()
    {
        TablaMuestra.Limpiar();
        LimpiarEvaluaciones();
        OnPropertyChanged(nameof(TotalMuestra));
        OnPropertyChanged(nameof(SinMuestra));
        ResumenMuestra = string.Empty;
    }

    private void LimpiarRevision()
    {
        TablaRevisados.Limpiar();
        OnPropertyChanged(nameof(TotalRevisados));
        ResumenRevision = string.Empty;
    }

    private void InvalidarMuestra()
    {
        CancelarConfirmacion();
        CancelarConsultaActiva(SeleccionarMuestraCommand, ConsultarRevisionCommand);
        LimpiarMuestra();
        ExpedientesTexto = string.Empty;
    }

    private void EvaluacionCambiada(object? sender, PropertyChangedEventArgs e) => CancelarConfirmacion();

    private void LimpiarEvaluaciones()
    {
        foreach (var fila in Evaluaciones)
        {
            fila.PropertyChanged -= EvaluacionCambiada;
        }
        Evaluaciones.Clear();
        PaginadorEvaluaciones.RefrescarFuente(Evaluaciones);
    }

    partial void OnPeriodicidadChanged(string value) => CancelarConfirmacion();
    partial void OnMorosidadAmpliadaTextoChanged(string value) => CancelarConfirmacion();
    partial void OnCoberturaProvisionesTextoChanged(string value) => CancelarConfirmacion();
    partial void OnConclusionesChanged(string value) => CancelarConfirmacion();
    partial void OnExpedientesTextoChanged(string value) => CancelarConfirmacion();

    partial void OnMuestraFechaDesdeChanged(string value) => InvalidarMuestra();
    partial void OnMuestraFechaHastaChanged(string value) => InvalidarMuestra();
    partial void OnTamanoMuestraTextoChanged(string value) => InvalidarMuestra();
    partial void OnConsultaRevisionIdChanged(string value)
    {
        if (_aplicandoRevision)
        {
            return;
        }
        CancelarConsultaActiva(SeleccionarMuestraCommand, ConsultarRevisionCommand);
        LimpiarRevision();
    }

    protected override void AlCambiarUsuario()
    {
        _listado?.Limpiar();
        base.AlCambiarUsuario();
        CancelarConsultaActiva(SeleccionarMuestraCommand, ConsultarRevisionCommand);
    }

    protected override void AlLiberar()
    {
        _listado?.Limpiar();
        CancelarConsultaActiva(SeleccionarMuestraCommand, ConsultarRevisionCommand);
        LimpiarEvaluaciones();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        MuestraFechaDesde = MuestraFechaHasta = MorosidadAmpliadaTexto = CoberturaProvisionesTexto =
            Conclusiones = ExpedientesTexto = ConsultaRevisionId = string.Empty;
        TamanoMuestraTexto = "10";
        Periodicidad = "TRIMESTRAL";
        LimpiarMuestra();
        LimpiarRevision();
    }
}
