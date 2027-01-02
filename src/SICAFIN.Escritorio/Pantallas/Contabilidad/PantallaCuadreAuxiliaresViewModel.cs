using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Partida comparada entre auxiliar operativo y mayor contable.</summary>
public sealed record FilaDiferenciaAuxiliarTabla(
    string Auxiliar,
    string CodigoCuenta,
    string NombreCuenta,
    string SaldoAuxiliar,
    string SaldoMayor,
    string Diferencia,
    string Cuadra,
    string FuenteMayor)
{
    public string TipoCuadre => Cuadra == "Sí" ? "aprobada" : "pendiente";
}

/// <summary>Cuadre diario de auxiliares con contabilidad.</summary>
public sealed partial class PantallaCuadreAuxiliaresViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    private readonly List<FilaDiferenciaAuxiliarTabla> _partidas = [];

    /// <inheritdoc />
    public string Titulo => "Cuadre de auxiliares";

    /// <inheritdoc />
    public string Modulo => "Registro y cierre";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.CuadrarAuxiliaresConLaContabilidad];


    public PaginadorLista<FilaDiferenciaAuxiliarTabla> PaginadorPartidas { get; } = new(8);

    [ObservableProperty] public partial string FechaCorte { get; set; } = string.Empty;
    [ObservableProperty] public partial string TextoBusquedaPartidas { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPeriodoCuadre))]
    public partial string PeriodoContableId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCuadre { get; private set; } = string.Empty;
    [ObservableProperty] public partial int CantidadConDiferencias { get; private set; }

    public string ResumenPeriodoCuadre => !string.IsNullOrWhiteSpace(PeriodoContableId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoPeriodoContableId)
        ? "Período contable vinculado desde la sesión."
        : "Opcional: si ingresa fecha de corte, el servidor identifica el período.";

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(PeriodoContableId) && Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoContableId = periodoId;
        }

        return Task.CompletedTask;
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoContableId = periodoId;
        }
    }

    [RelayCommand]
    private async Task CuadrarAuxiliaresAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaCorte, out var fecha)
            || !FormatosOperativos.TryParseUuidOpcional(PeriodoContableId, out var periodoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese fecha de corte (DD/MM/AAAA) y identificador opcional de período válidos.");
            return;
        }

        if (fecha.Length == 0 && periodoId.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Indique la fecha de corte o el identificador del período contable.");
            return;
        }

        var solicitud = new CuadrarAuxiliaresSolicitud { FechaCorte = fecha, PeriodoContableId = periodoId };
        _ultimaConsulta = solicitud;
        await EjecutarUltimaConsultaAsync(solicitud, ct);
    }

    private CuadrarAuxiliaresSolicitud? _ultimaConsulta;

    private Task EjecutarUltimaConsultaAsync(CuadrarAuxiliaresSolicitud solicitud, CancellationToken ct) =>
        EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .CuadrarAuxiliaresAsync(
                        solicitud,
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                if (!string.IsNullOrWhiteSpace(r.PeriodoContableId))
                {
                    Canal.Operativo.UltimoPeriodoContableId = r.PeriodoContableId;
                }

                _partidas.Clear();
                foreach (var p in r.Partidas)
                {
                    _partidas.Add(new FilaDiferenciaAuxiliarTabla(
                        TraducirAuxiliar(p.Auxiliar),
                        p.CodigoCuenta,
                        p.NombreCuenta,
                        FormatosOperativos.FormatearDolares(p.SaldoAuxiliar?.Centavos ?? 0),
                        FormatosOperativos.FormatearDolares(p.SaldoMayor?.Centavos ?? 0),
                        FormatosOperativos.FormatearDolares(p.Diferencia?.Centavos ?? 0),
                        p.Cuadra ? "Sí" : "No",
                        p.FuenteMayor));
                }

                CantidadConDiferencias = _partidas.Count(static p => p.Cuadra != "Sí");
                AplicarFiltroPartidas();
                ResumenCuadre =
                    $"Corte {FechaVisible.Formatear(r.FechaCorte)} · Integridad aprobada: {(r.IntegridadAprobada ? "Sí" : "No")} · Auxiliares cuadrados: {(r.AuxiliaresCuadrados ? "Sí" : "No")} · " +
                    $"Transacciones sin asiento: {r.TransaccionesSinAsiento.Count} · Discrepancias ahorro: {r.DiscrepanciasAhorro.Count} · Diferencias: {r.Diferencias.Count}";
                PublicarAviso(
                    r.IntegridadAprobada && r.AuxiliaresCuadrados ? TipoNotificacion.Exito : TipoNotificacion.Advertencia,
                    r.IntegridadAprobada && r.AuxiliaresCuadrados
                        ? "Cuadre de auxiliares aprobado sin discrepancias."
                        : "Se detectaron discrepancias entre auxiliares y contabilidad.");
            },
            LimpiarResultados,
            () => _partidas.Count > 0,
            "No se pudo ejecutar el cuadre de auxiliares.",
            ct);

    internal void AlDesmontarVista() => CancelarConsultaActiva(CuadrarAuxiliaresCommand, ReintentarConsultaCommand);

    partial void OnFechaCorteChanged(string value) => InvalidarConsultaPorFiltro();
    partial void OnPeriodoContableIdChanged(string value) => InvalidarConsultaPorFiltro();

    private void InvalidarConsultaPorFiltro()
    {
        AlDesmontarVista();
        _ultimaConsulta = null;
        Mensaje = null;
        LimpiarResultados();
    }

    [RelayCommand]
    private Task ReintentarConsultaAsync(CancellationToken ct) => _ultimaConsulta is { } solicitud
        ? EjecutarUltimaConsultaAsync(solicitud, ct)
        : Task.CompletedTask;

    [RelayCommand]
    private void LimpiarCuadre()
    {
        FechaCorte = string.Empty;
        PeriodoContableId = string.Empty;
        LimpiarResultados();
    }

    private static string TraducirAuxiliar(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return "—";
        }

        return codigo.Trim().ToUpperInvariant() switch
        {
            "AHORRO" or "AHORROS" => "Ahorros",
            "CREDITO" or "CREDITOS" or "CARTERA" => "Cartera de crédito",
            "APORTACION" or "APORTACIONES" => "Aportaciones",
            "CAJA" or "CAJAS" => "Caja",
            "ACTIVOS_FIJOS" => "Activos fijos",
            "DEPRECIACION_ACUMULADA" => "Depreciación acumulada",
            "INVERSIONES" => "Inversiones",
            "OBLIGACIONES" => "Obligaciones",
            "TESORERIA" => "Tesorería",
            var otro => char.ToUpperInvariant(otro.Replace('_', ' ').ToLowerInvariant()[0]) + otro.Replace('_', ' ').ToLowerInvariant()[1..],
        };
    }

    private void LimpiarResultados()
    {
        _partidas.Clear();
        CantidadConDiferencias = 0;
        ResumenCuadre = string.Empty;
        AplicarFiltroPartidas();
    }

    partial void OnTextoBusquedaPartidasChanged(string value) => AplicarFiltroPartidas();

    [RelayCommand]
    private void AplicarBusquedaPartidas() => AplicarFiltroPartidas();

    private void AplicarFiltroPartidas()
    {
        var termino = TextoBusquedaPartidas.Trim();
        IEnumerable<FilaDiferenciaAuxiliarTabla> filas = string.IsNullOrWhiteSpace(termino)
            ? _partidas
            : _partidas.Where(p => $"{p.Auxiliar} {p.CodigoCuenta} {p.NombreCuenta} {p.FuenteMayor} {p.Cuadra}"
                .Contains(termino, StringComparison.OrdinalIgnoreCase));
        PaginadorPartidas.RefrescarFuente(filas);
    }

    [RelayCommand]
    private void LimpiarBusquedaPartidas() => TextoBusquedaPartidas = string.Empty;

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        AlDesmontarVista();
    }

    protected override void AlLiberar()
    {
        AlDesmontarVista();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        _ultimaConsulta = null;
        TextoBusquedaPartidas = string.Empty;
        FechaCorte = PeriodoContableId = string.Empty;
        LimpiarResultados();
    }
}
