using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Aportaciones;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Regla de distribución agregada para definir una política de cuota compuesta.</summary>
public sealed record FilaReglaCuotaEntrada(
    int Orden,
    string TipoDestino,
    string Modo,
    long ValorFijoCentavos,
    long PorcentajeMillonesimas,
    string DestinoId)
{
    public string Descripcion => string.Equals(Modo, "PORCENTAJE", StringComparison.OrdinalIgnoreCase)
        ? $"#{Orden} · {TipoDestino} · {PorcentajeMillonesimas / 10_000m:0.00}%"
        : $"#{Orden} · {TipoDestino} · ${ValorFijoCentavos / 100m:0.00} fijo";
}

/// <summary>Opción legible para listas desplegables en Recaudación Compuesta, Aportaciones y Fondos.</summary>
public sealed record OpcionRecaudacionCatalogo(string Id, string Etiqueta)
{
    public override string ToString() => Etiqueta;
}

public sealed record FormularioRecaudacionCompuesta(PantallaRecaudacionCompuestaViewModel Pantalla);
public sealed record FormularioPoliticaCuotaCompuesta(PantallaRecaudacionCompuestaViewModel Pantalla);
public sealed record FormularioProductoAportacion(PantallaRecaudacionCompuestaViewModel Pantalla);
public sealed record FormularioFondoInstitucional(PantallaRecaudacionCompuestaViewModel Pantalla);
public sealed record FormularioOperacionFondo(PantallaRecaudacionCompuestaViewModel Pantalla);

/// <summary>
/// Pantalla operativa para Recaudación Compuesta, Aportaciones Patrimoniales y Fondos Institucionales
/// conectada a <see cref="AportacionesYFondosServicio.AportacionesYFondosServicioClient"/>.
/// </summary>
public sealed partial class PantallaRecaudacionCompuestaViewModel : PantallaOperativaViewModel, IPantalla
{
    public PantallaRecaudacionCompuestaViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorSocio = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioAsync, TextoSocioEditadoAsync);
        BuscadorSocio.PropertyChanged += AlEditarSocio;
    }

    public BuscadorSocioPredictivoViewModel BuscadorSocio { get; }
    private readonly Dictionary<TablaTextoViewModel, FilaTexto[]> _fuentesTablas = [];
    [ObservableProperty] public partial string FiltroPoliticas { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroProductos { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroFondos { get; set; } = string.Empty;

    private void CargarTabla(TablaTextoViewModel tabla, IEnumerable<FilaTexto> filas)
    {
        _fuentesTablas[tabla] = [.. filas];
        FiltrarTabla(tabla, tabla == TablaPoliticas ? FiltroPoliticas : tabla == TablaProductosAportacion ? FiltroProductos : FiltroFondos);
    }

    private void FiltrarTabla(TablaTextoViewModel tabla, string filtro)
    {
        if (!_fuentesTablas.TryGetValue(tabla, out var filas))
        {
            return;
        }

        var texto = filtro.Trim();
        tabla.Cargar(filas.Where(f => texto.Length == 0 || new[] { f.C1, f.C2, f.C3, f.C4, f.C5 }
            .Any(c => c.Contains(texto, StringComparison.OrdinalIgnoreCase))));
    }

    partial void OnFiltroPoliticasChanged(string value) => FiltrarTabla(TablaPoliticas, value);
    partial void OnFiltroProductosChanged(string value) => FiltrarTabla(TablaProductosAportacion, value);
    partial void OnFiltroFondosChanged(string value) => FiltrarTabla(TablaFondos, value);

    private bool _asignandoSocio;
    private string? _textoSocioConfirmado;

    private Task SeleccionarSocioAsync(OpcionBusquedaSocio socio)
    {
        _asignandoSocio = true;
        try
        {
            _textoSocioConfirmado = BuscadorSocio.Texto;
            SocioRecaudacionId = SocioAportacionId = SocioFondoId = socio.SocioId;
        }
        finally
        {
            _asignandoSocio = false;
        }
        ResumenSocioSeleccionado = $"{socio.NombreCompleto} · Socio N.º {socio.NumeroSocio}";
        return Task.CompletedTask;
    }

    private Task TextoSocioEditadoAsync(string texto)
    {
        if (_asignandoSocio)
        {
            return Task.CompletedTask;
        }

        _textoSocioConfirmado = null;
        SocioRecaudacionId = SocioAportacionId = SocioFondoId = string.Empty;
        ResumenSocioSeleccionado = "Seleccione un socio para operar.";
        return Task.CompletedTask;
    }

    private void AlEditarSocio(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (!_asignandoSocio
            && e.PropertyName == nameof(BuscadorSocioPredictivoViewModel.Texto)
            && !string.Equals(BuscadorSocio.Texto, _textoSocioConfirmado, StringComparison.Ordinal))
        {
            _textoSocioConfirmado = null;
            SocioRecaudacionId = SocioAportacionId = SocioFondoId = string.Empty;
            ResumenSocioSeleccionado = "Seleccione un socio para operar.";
        }
    }

    protected override void AlLiberar()
    {
        BuscadorSocio.PropertyChanged -= AlEditarSocio;
        base.AlLiberar();
    }

    [RelayCommand]
    private void AbrirRecaudacionCompuesta()
    {
        if (PuedeEscribir)
        {
            AbrirModalFlotante(new FormularioRecaudacionCompuesta(this), 720);
        }
    }
    [RelayCommand]
    private void AbrirPoliticaCuotaCompuesta()
    {
        if (PuedeEscribir)
        {
            AbrirModalFlotante(new FormularioPoliticaCuotaCompuesta(this), 720);
        }
    }
    [RelayCommand]
    private void AbrirProductoAportacion()
    {
        if (PuedeEscribir)
        {
            AbrirModalFlotante(new FormularioProductoAportacion(this), 720);
        }
    }
    [RelayCommand]
    private void AbrirFondoInstitucional()
    {
        if (PuedeEscribir)
        {
            AbrirModalFlotante(new FormularioFondoInstitucional(this), 720);
        }
    }
    [RelayCommand]
    private void AbrirOperacionFondo(string? codigo)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (codigo is not null)
        {
            FondoSeleccionado = FondosDisponibles.FirstOrDefault(x => x.Etiqueta.StartsWith(codigo + " ·", StringComparison.Ordinal) || x.Etiqueta.StartsWith(codigo + " —", StringComparison.Ordinal) || x.Etiqueta == codigo);
        }

        AbrirModalFlotante(new FormularioOperacionFondo(this), 720);
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (UsuarioActualId is null)
        {
            return;
        }

        await CargarCatalogosAsync(ct);
    }

    public IReadOnlyList<string> TiposIdentificacionBusqueda { get; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda;

    public ObservableCollection<OpcionRecaudacionCatalogo> PoliticasDisponibles { get; } = [];
    public ObservableCollection<OpcionRecaudacionCatalogo> ProductosAportacionDisponibles { get; } = [];
    public ObservableCollection<OpcionRecaudacionCatalogo> FondosDisponibles { get; } = [];
    public ObservableCollection<OpcionRecaudacionCatalogo> DestinosReglaDisponibles { get; } =
    [
        new(string.Empty, "Sin destino específico"),
    ];
    public ObservableCollection<OpcionTipoTransaccionCatalogo> TiposTransaccionDisponibles { get; } = [];

    [ObservableProperty] public partial string TipoIdentificacionSocio { get; set; } = "Cédula";
    [ObservableProperty] public partial string IdentificacionSocioBusqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenSocioSeleccionado { get; private set; } = "Busque un socio por cédula, RUC o pasaporte.";

    [ObservableProperty] public partial OpcionRecaudacionCatalogo? PoliticaSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionRecaudacionCatalogo? ProductoAportacionSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionRecaudacionCatalogo? FondoSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionRecaudacionCatalogo? DestinoReglaSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionTipoTransaccionCatalogo? TipoTransaccionRecaudacionSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionTipoTransaccionCatalogo? TipoTransaccionAportacionSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionTipoTransaccionCatalogo? TipoTransaccionFondoSeleccionado { get; set; }

    partial void OnPoliticaSeleccionadaChanged(OpcionRecaudacionCatalogo? value)
    {
        if (value is { Id.Length: > 0 })
        {
            PoliticaRecaudacionId = value.Id;
        }
    }

    partial void OnProductoAportacionSeleccionadoChanged(OpcionRecaudacionCatalogo? value)
    {
        if (value is { Id.Length: > 0 })
        {
            ProductoAportacionId = value.Id;
        }
    }

    partial void OnFondoSeleccionadoChanged(OpcionRecaudacionCatalogo? value)
    {
        if (value is { Id.Length: > 0 })
        {
            FondoOperacionId = value.Id;
        }
    }

    partial void OnDestinoReglaSeleccionadoChanged(OpcionRecaudacionCatalogo? value)
    {
        if (value is not null)
        {
            DestinoReglaId = value.Id;
        }
    }

    private void RefrescarDestinosRegla()
    {
        DestinosReglaDisponibles.Clear();
        DestinosReglaDisponibles.Add(new OpcionRecaudacionCatalogo(string.Empty, "Sin destino específico"));
        foreach (var f in FondosDisponibles)
        {
            DestinosReglaDisponibles.Add(new OpcionRecaudacionCatalogo(f.Id, $"Fondo: {f.Etiqueta}"));
        }

        foreach (var p in ProductosAportacionDisponibles)
        {
            DestinosReglaDisponibles.Add(new OpcionRecaudacionCatalogo(p.Id, $"Aportación: {p.Etiqueta}"));
        }

        DestinoReglaSeleccionado = DestinosReglaDisponibles.FirstOrDefault(x => x.Id == DestinoReglaId)
            ?? DestinosReglaDisponibles[0];
    }

    partial void OnTipoTransaccionRecaudacionSeleccionadoChanged(OpcionTipoTransaccionCatalogo? value)
    {
        if (value is { TipoId.Length: > 0 })
        {
            TipoTransaccionRecaudacionId = value.TipoId;
        }
    }

    partial void OnTipoTransaccionAportacionSeleccionadoChanged(OpcionTipoTransaccionCatalogo? value)
    {
        if (value is { TipoId.Length: > 0 })
        {
            TipoTransaccionAportacionId = value.TipoId;
        }
    }

    partial void OnTipoTransaccionFondoSeleccionadoChanged(OpcionTipoTransaccionCatalogo? value)
    {
        if (value is { TipoId.Length: > 0 })
        {
            TipoTransaccionFondoId = value.TipoId;
        }
    }

    [RelayCommand]
    private async Task BuscarSocioPorIdentificacionAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal,
            TipoIdentificacionSocio,
            IdentificacionSocioBusqueda,
            Plazo(15),
            ct).ConfigureAwait(false);

        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        if (socio is null)
        {
            AvisarError(aviso ?? "No se encontró el socio.");
            return;
        }

        if (!socio.EsSocio || string.IsNullOrWhiteSpace(socio.SocioId))
        {
            AvisarError($"La persona {socio.NombreCompleto} ({socio.Identificacion}) aún no está admitida como socia.");
            return;
        }

        SocioRecaudacionId = socio.SocioId;
        SocioAportacionId = socio.SocioId;
        SocioFondoId = socio.SocioId;
        ResumenSocioSeleccionado = $"{socio.NombreCompleto} · {socio.Identificacion}" +
            (string.IsNullOrWhiteSpace(socio.NumeroSocio) ? string.Empty : $" · Socio N.º {socio.NumeroSocio}");
        AvisarExito($"Socio seleccionado: {socio.NombreCompleto}.");
    }

    private async Task CargarCatalogosAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var (tipos, _) = await ConsultasRapidasCanal.ListarTiposTransaccionAsync(Canal, Plazo(15), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        TiposTransaccionDisponibles.Clear();
        foreach (var tipo in tipos)
        {
            TiposTransaccionDisponibles.Add(tipo);
        }

        if (TiposTransaccionDisponibles.Count > 0)
        {
            TipoTransaccionRecaudacionSeleccionado ??= TiposTransaccionDisponibles[0];
            TipoTransaccionAportacionSeleccionado ??= TiposTransaccionDisponibles[0];
            TipoTransaccionFondoSeleccionado ??= TiposTransaccionDisponibles[0];
        }

        await ListarPoliticasActivasAsync(ct).ConfigureAwait(false);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        await ListarProductosAportacionAsync(ct).ConfigureAwait(false);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        await ListarFondosAsync(ct).ConfigureAwait(false);
    }

    public string Titulo => "Recaudación compuesta y fondos";
    public string Modulo => "Caja y ventanilla";

    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.GestionarRecaudacionCompuesta,
        CatalogoPermisos.GestionarAportaciones,
        CatalogoPermisos.GestionarFondos,
    ];

    public IReadOnlyList<string> Periodicidades { get; } = ["MENSUAL", "QUINCENAL", "SEMANAL", "TRIMESTRAL", "ANUAL"];
    public IReadOnlyList<string> TiposDestinoRegla { get; } = ["AHORRO", "APORTACION", "FONDO", "CREDITO"];
    public IReadOnlyList<string> ModosRegla { get; } = ["FIJO", "PORCENTAJE"];
    public IReadOnlyList<string> ModalidadesFondo { get; } = ["CONTRIBUCION_SOCIO", "PROVISION_INSTITUCIONAL", "MIXTO"];

    private AportacionesYFondosServicio.AportacionesYFondosServicioClient Cliente =>
        Canal.Cliente<AportacionesYFondosServicio.AportacionesYFondosServicioClient>();

    public TablaTextoViewModel TablaPoliticas { get; } = new("CÓDIGO", "VERSIÓN", "MONTO REF.", "PERIODICIDAD", "VIGENTE DESDE / REGLAS");
    public TablaTextoViewModel TablaProductosAportacion { get; } = new("CÓDIGO", "NOMBRE", "VALOR NOMINAL", "APORTE PER.", "PERIODICIDAD / ESTADO");
    public TablaTextoViewModel TablaFondos { get; } = new("CÓDIGO", "NOMBRE", "MODALIDAD", "SALDO DISP.", "CONTRIBUCIÓN / DEVOLUTIVO");
    public ObservableCollection<FilaReglaCuotaEntrada> ReglasPolitica { get; } = [];

    [ObservableProperty] public partial int IndicePestana { get; set; }

    // --- Tab 0: Recaudación compuesta ---
    [ObservableProperty] public partial string PoliticaRecaudacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SocioRecaudacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoTransaccionRecaudacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoRecaudacionTexto { get; set; } = "100.00";
    [ObservableProperty] public partial string TurnoRecaudacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoporteRecaudacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenRecaudacion { get; private set; } = string.Empty;

    [ObservableProperty] public partial string CodigoPolitica { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoReferencialPoliticaTexto { get; set; } = "100.00";
    [ObservableProperty] public partial string PeriodicidadPolitica { get; set; } = "MENSUAL";
    [ObservableProperty] public partial string TipoDestinoRegla { get; set; } = "AHORRO";
    [ObservableProperty] public partial string ModoRegla { get; set; } = "FIJO";
    [ObservableProperty] public partial string ValorReglaTexto { get; set; } = "25.00";
    [ObservableProperty] public partial string DestinoReglaId { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaReglaCuotaEntrada? ReglaSeleccionada { get; set; }

    // --- Tab 1: Aportaciones patrimoniales ---
    [ObservableProperty] public partial string CodigoProductoAportacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombreProductoAportacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ValorNominalTexto { get; set; } = "20.00";
    [ObservableProperty] public partial string AportePeriodicoTexto { get; set; } = "10.00";
    [ObservableProperty] public partial string PeriodicidadAportacion { get; set; } = "MENSUAL";
    [ObservableProperty] public partial string SocioAportacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ProductoAportacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoTransaccionAportacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoAportacionTexto { get; set; } = "20.00";
    [ObservableProperty] public partial string ResumenCuentaAportaciones { get; private set; } = string.Empty;

    // --- Tab 2: Fondos institucionales ---
    [ObservableProperty] public partial string CodigoFondo { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombreFondo { get; set; } = string.Empty;
    [ObservableProperty] public partial string ModalidadFondo { get; set; } = "CONTRIBUCION_SOCIO";
    [ObservableProperty] public partial string ContribucionFondoTexto { get; set; } = "5.00";
    [ObservableProperty] public partial string PeriodicidadFondo { get; set; } = "MENSUAL";
    [ObservableProperty] public partial bool FondoDevolutivo { get; set; }
    [ObservableProperty] public partial string FondoOperacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SocioFondoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoTransaccionFondoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoFondoTexto { get; set; } = "5.00";
    [ObservableProperty] public partial string EventoBeneficioFondo { get; set; } = string.Empty;

    [RelayCommand]
    private void AgregarRegla()
    {
        if (!TryParseDecimalPositivo(ValorReglaTexto, out var valorDecimal))
        {
            AvisarError("Ingrese un valor numérico positivo para la regla de distribución.");
            return;
        }

        var esPorcentaje = string.Equals(ModoRegla, "PORCENTAJE", StringComparison.OrdinalIgnoreCase);
        var valorFijoCentavos = esPorcentaje ? 0L : (long)decimal.Round(valorDecimal * 100m, 0, MidpointRounding.AwayFromZero);
        var pctMillonesimas = esPorcentaje ? (long)decimal.Round(valorDecimal * 10_000m, 0, MidpointRounding.AwayFromZero) : 0L;

        ReglasPolitica.Add(new FilaReglaCuotaEntrada(
            ReglasPolitica.Count + 1,
            TipoDestinoRegla,
            ModoRegla,
            valorFijoCentavos,
            pctMillonesimas,
            DestinoReglaId.Trim()));
    }

    [RelayCommand]
    private void QuitarRegla()
    {
        if (ReglaSeleccionada is { } regla)
        {
            ReglasPolitica.Remove(regla);
            ReglaSeleccionada = null;
        }
    }

    [RelayCommand]
    private Task RecargarAsync(CancellationToken ct) => IndicePestana switch
    {
        0 => ListarPoliticasActivasAsync(ct),
        1 => ListarProductosAportacionAsync(ct),
        _ => ListarFondosAsync(ct),
    };

    [RelayCommand]
    private Task ListarPoliticasActivasAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.ListarPoliticasCuotaActivasAsync(
                new ConsultaVaciaSolicitud(),
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                CargarTabla(TablaPoliticas, r.Politicas.Select(static p => new FilaTexto(
                    p.Codigo,
                    $"v{p.NumeroVersion}",
                    FormatosOperativos.FormatearDolares(p.MontoReferencialCentavos),
                    p.Periodicidad,
                    $"{p.VigenteDesde} · {p.CantidadReglas.ToString(CultureInfo.InvariantCulture)} regla(s)")));
                PoliticasDisponibles.Clear();
                foreach (var p in r.Politicas)
                {
                    PoliticasDisponibles.Add(new OpcionRecaudacionCatalogo(
                        p.PoliticaCuotaId,
                        $"{p.Codigo} (v{p.NumeroVersion} · {FormatosOperativos.FormatearDolares(p.MontoReferencialCentavos)} · {p.Periodicidad})"));
                }

                if (PoliticasDisponibles.Count > 0)
                {
                    PoliticaSeleccionada = PoliticasDisponibles.FirstOrDefault(x => x.Id == PoliticaRecaudacionId)
                        ?? PoliticasDisponibles[0];
                }

                AvisarExito($"Se consultaron {r.Politicas.Count} políticas activas de cuota compuesta.");
            },
            "No se pudo consultar las políticas de cuota compuesta.",
            ct);

    [RelayCommand]
    private Task DefinirPoliticaCuotaAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(CodigoPolitica)
            || !TryParseCentavosPositivos(MontoReferencialPoliticaTexto, out var montoRefCentavos)
            || ReglasPolitica.Count == 0)
        {
            AvisarError("Ingrese código, monto referencial positivo y al menos una regla de distribución.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "D15.DefinirPoliticaCuotaCompuesta",
            (cmdId, token) =>
            {
                var req = new DefinirPoliticaCuotaSolicitud
                {
                    ComandoId = cmdId.Valor,
                    Codigo = CodigoPolitica.Trim(),
                    MontoReferencialCentavos = montoRefCentavos,
                    Periodicidad = PeriodicidadPolitica,
                };
                req.Reglas.AddRange(ReglasPolitica.Select(static r => new ReglaCuotaEntrada
                {
                    Orden = r.Orden,
                    TipoDestino = r.TipoDestino,
                    Modo = r.Modo,
                    ValorFijoCentavos = r.ValorFijoCentavos,
                    PorcentajeMillonesimas = r.PorcentajeMillonesimas,
                    DestinoId = r.DestinoId,
                }));
                return Cliente.DefinirPoliticaCuotaCompuestaAsync(req, deadline: Plazo(20), cancellationToken: token);
            },
            static r => r.Exito ? null : r.Error,
            r =>
            {
                if (r.Datos is not null)
                {
                    PoliticaRecaudacionId = r.Datos.PoliticaCuotaId;
                }

                AvisarExito($"Política de cuota compuesta registrada: {r.Datos?.Codigo ?? CodigoPolitica}.");
                if (ModeloFormularioFlotante is FormularioPoliticaCuotaCompuesta)
                {
                    CerrarFormularioFlotanteAlExito();
                }

                ReglasPolitica.Clear();
                _ = ListarPoliticasActivasAsync(ct);
            },
            ct);
    }

    [RelayCommand]
    private Task RegistrarRecaudacionCompuestaAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(PoliticaRecaudacionId.Trim(), out _)
            || !Guid.TryParse(SocioRecaudacionId.Trim(), out _)
            || !Guid.TryParse(TipoTransaccionRecaudacionId.Trim(), out _)
            || !TryParseCentavosPositivos(MontoRecaudacionTexto, out var montoCentavos))
        {
            AvisarError("Ingrese identificadores válidos de política, socio, tipo de transacción y monto positivo.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "D15.RegistrarRecaudacionCompuesta",
            (cmdId, token) => Cliente.RegistrarRecaudacionCompuestaAsync(
                new RegistrarRecaudacionSolicitud
                {
                    ComandoId = cmdId.Valor,
                    PoliticaCuotaId = PoliticaRecaudacionId.Trim(),
                    SocioId = SocioRecaudacionId.Trim(),
                    TipoTransaccionId = TipoTransaccionRecaudacionId.Trim(),
                    MontoCentavos = montoCentavos,
                    TurnoId = TurnoRecaudacionId.Trim(),
                    DocumentoSoporte = DocumentoSoporteRecaudacion.Trim(),
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                var d = r.Datos;
                ResumenRecaudacion = d is null
                    ? "Recaudación compuesta confirmada."
                    : $"Recaudación confirmada · Total {FormatosOperativos.FormatearDolares(d.MontoTotalCentavos)} · {d.Aplicaciones.Count} destino(s) aplicados.";
                AvisarExito(ResumenRecaudacion);
                if (ModeloFormularioFlotante is FormularioRecaudacionCompuesta)
                {
                    CerrarFormularioFlotanteAlExito();
                }
            },
            ct);
    }

    [RelayCommand]
    private Task ListarProductosAportacionAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.ListarProductosAportacionAsync(
                new ConsultaVaciaSolicitud(),
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                CargarTabla(TablaProductosAportacion, r.Productos.Select(static p => new FilaTexto(
                    p.Codigo,
                    p.Nombre,
                    FormatosOperativos.FormatearDolares(p.ValorNominalCentavos),
                    FormatosOperativos.FormatearDolares(p.AportePeriodicoCentavos),
                    $"{p.Periodicidad} · {p.Estado}")));
                ProductosAportacionDisponibles.Clear();
                foreach (var p in r.Productos)
                {
                    ProductosAportacionDisponibles.Add(new OpcionRecaudacionCatalogo(
                        p.ProductoAportacionId,
                        $"{p.Codigo} — {p.Nombre} ({FormatosOperativos.FormatearDolares(p.ValorNominalCentavos)})"));
                }

                if (ProductosAportacionDisponibles.Count > 0)
                {
                    ProductoAportacionSeleccionado = ProductosAportacionDisponibles.FirstOrDefault(x => x.Id == ProductoAportacionId)
                        ?? ProductosAportacionDisponibles[0];
                }

                RefrescarDestinosRegla();
                AvisarExito($"Se consultaron {r.Productos.Count} productos de aportación.");
            },
            "No se pudo listar los productos de aportación.",
            ct);

    [RelayCommand]
    private Task DefinirProductoAportacionAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(CodigoProductoAportacion)
            || string.IsNullOrWhiteSpace(NombreProductoAportacion)
            || !TryParseCentavosPositivos(ValorNominalTexto, out var valorNominalCentavos))
        {
            AvisarError("Ingrese código, nombre y valor nominal positivo para el producto de aportación.");
            return Task.CompletedTask;
        }

        _ = TryParseCentavosPositivos(AportePeriodicoTexto, out var aportePeriodicoCentavos);
        return EscribirAsync(
            "D15.DefinirProductoAportacion",
            (cmdId, token) => Cliente.DefinirProductoAportacionAsync(
                new DefinirProductoAportacionSolicitud
                {
                    ComandoId = cmdId.Valor,
                    Codigo = CodigoProductoAportacion.Trim(),
                    Nombre = NombreProductoAportacion.Trim(),
                    ValorNominalCentavos = valorNominalCentavos,
                    AportePeriodicoCentavos = aportePeriodicoCentavos,
                    Periodicidad = PeriodicidadAportacion,
                    PermiteTransferencia = true,
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                if (r.Datos is not null)
                {
                    ProductoAportacionId = r.Datos.ProductoAportacionId;
                }

                AvisarExito($"Producto de aportación registrado: {r.Datos?.Codigo ?? CodigoProductoAportacion}.");
                if (ModeloFormularioFlotante is FormularioProductoAportacion)
                {
                    CerrarFormularioFlotanteAlExito();
                }

                _ = ListarProductosAportacionAsync(ct);
            },
            ct);
    }

    [RelayCommand]
    private Task ConsultarCuentaAportacionesAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(SocioAportacionId.Trim(), out _))
        {
            AvisarError("Ingrese un identificador de socio válido para consultar su cuenta de aportaciones.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ObtenerCuentaAportacionesPorSocioAsync(
                new ObtenerPorSocioSolicitud { SocioId = SocioAportacionId.Trim() },
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                var c = r.Datos;
                ResumenCuentaAportaciones = c is null
                    ? "Sin cuenta de aportaciones registrada."
                    : $"Cuenta {c.NumeroCuenta} ({c.Estado}) · Capital {FormatosOperativos.FormatearDolares(c.CapitalAportadoCentavos)} · Certificados: {c.CertificadosEmitidos} · Remanente: {FormatosOperativos.FormatearDolares(c.RemanentePendienteCentavos)}.";
                AvisarExito(ResumenCuentaAportaciones);
            },
            "No se pudo consultar la cuenta de aportaciones.",
            ct);
    }

    [RelayCommand]
    private Task AbrirCuentaAportacionesAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(SocioAportacionId.Trim(), out _) || !Guid.TryParse(ProductoAportacionId.Trim(), out _))
        {
            AvisarError("Ingrese socio y producto de aportación válidos para abrir la cuenta.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "D15.AbrirCuentaAportaciones",
            (cmdId, token) => Cliente.AbrirCuentaAportacionesAsync(
                new AbrirCuentaAportacionesSolicitud
                {
                    ComandoId = cmdId.Valor,
                    SocioId = SocioAportacionId.Trim(),
                    ProductoAportacionId = ProductoAportacionId.Trim(),
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                ResumenCuentaAportaciones = $"Cuenta abierta: {r.Datos?.NumeroCuenta ?? "(sin número)"}.";
                AvisarExito(ResumenCuentaAportaciones);
            },
            ct);
    }

    [RelayCommand]
    private Task RegistrarAportacionAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(SocioAportacionId.Trim(), out _)
            || !Guid.TryParse(TipoTransaccionAportacionId.Trim(), out _)
            || !TryParseCentavosPositivos(MontoAportacionTexto, out var montoCentavos))
        {
            AvisarError("Ingrese socio, tipo de transacción y monto positivo para registrar la aportación.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "D15.RegistrarAportacion",
            (cmdId, token) => Cliente.RegistrarAportacionAsync(
                new RegistrarAportacionSolicitud
                {
                    ComandoId = cmdId.Valor,
                    SocioId = SocioAportacionId.Trim(),
                    TipoTransaccionId = TipoTransaccionAportacionId.Trim(),
                    MontoCentavos = montoCentavos,
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                ResumenCuentaAportaciones = $"Aportación confirmada · Certificados emitidos: {r.Datos?.CertificadosEmitidosEnOperacion ?? 0}.";
                AvisarExito(ResumenCuentaAportaciones);
            },
            ct);
    }

    [RelayCommand]
    private Task ListarFondosAsync(CancellationToken ct) =>
        LeerAsync(
            token => Cliente.ListarFondosInstitucionalesAsync(
                new ConsultaVaciaSolicitud(),
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                CargarTabla(TablaFondos, r.Fondos.Select(static f => new FilaTexto(
                    f.Codigo,
                    f.Nombre,
                    f.Modalidad,
                    FormatosOperativos.FormatearDolares(f.SaldoDisponibleCentavos),
                    $"{FormatosOperativos.FormatearDolares(f.ContribucionPeriodicaCentavos)} · {(f.Devolutivo ? "Devolutivo" : "No devolutivo")}")));
                FondosDisponibles.Clear();
                foreach (var f in r.Fondos)
                {
                    FondosDisponibles.Add(new OpcionRecaudacionCatalogo(
                        f.FondoId,
                        $"{f.Codigo} — {f.Nombre} ({FormatosOperativos.FormatearDolares(f.SaldoDisponibleCentavos)})"));
                }

                if (FondosDisponibles.Count > 0)
                {
                    FondoSeleccionado = FondosDisponibles.FirstOrDefault(x => x.Id == FondoOperacionId)
                        ?? FondosDisponibles[0];
                }

                RefrescarDestinosRegla();
                AvisarExito($"Se consultaron {r.Fondos.Count} fondos institucionales.");
            },
            "No se pudo listar los fondos institucionales.",
            ct);

    [RelayCommand]
    private Task CrearFondoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(CodigoFondo) || string.IsNullOrWhiteSpace(NombreFondo))
        {
            AvisarError("Ingrese código y nombre para el fondo institucional.");
            return Task.CompletedTask;
        }

        _ = TryParseCentavosPositivos(ContribucionFondoTexto, out var contribCentavos);
        return EscribirAsync(
            "D15.CrearFondoInstitucional",
            (cmdId, token) => Cliente.CrearFondoInstitucionalAsync(
                new CrearFondoInstitucionalSolicitud
                {
                    ComandoId = cmdId.Valor,
                    Codigo = CodigoFondo.Trim(),
                    Nombre = NombreFondo.Trim(),
                    Modalidad = ModalidadFondo,
                    ContribucionPeriodicaCentavos = contribCentavos,
                    Periodicidad = PeriodicidadFondo,
                    Devolutivo = FondoDevolutivo,
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                if (r.Datos is not null)
                {
                    FondoOperacionId = r.Datos.FondoId;
                }

                AvisarExito($"Fondo institucional creado: {r.Datos?.Codigo ?? CodigoFondo}.");
                if (ModeloFormularioFlotante is FormularioFondoInstitucional)
                {
                    CerrarFormularioFlotanteAlExito();
                }

                _ = ListarFondosAsync(ct);
            },
            ct);
    }

    [RelayCommand]
    private Task RegistrarIngresoFondoAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(FondoOperacionId.Trim(), out _)
            || !Guid.TryParse(TipoTransaccionFondoId.Trim(), out _)
            || !TryParseCentavosPositivos(MontoFondoTexto, out var montoCentavos))
        {
            AvisarError("Ingrese fondo, tipo de transacción y monto positivo para registrar el ingreso.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "D15.RegistrarIngresoFondo",
            (cmdId, token) => Cliente.RegistrarIngresoFondoAsync(
                new RegistrarIngresoFondoSolicitud
                {
                    ComandoId = cmdId.Valor,
                    FondoId = FondoOperacionId.Trim(),
                    TipoTransaccionId = TipoTransaccionFondoId.Trim(),
                    MontoCentavos = montoCentavos,
                    SocioId = SocioFondoId.Trim(),
                    EsProvisionInstitucional = string.IsNullOrWhiteSpace(SocioFondoId),
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r => AvisarExito($"Ingreso al fondo registrado · Saldo resultante: {FormatosOperativos.FormatearDolares(r.Datos?.SaldoResultanteCentavos ?? 0)}."),
            ct);
    }

    [RelayCommand]
    private Task PagarBeneficioFondoAsync(CancellationToken ct)
    {
        if (!Guid.TryParse(FondoOperacionId.Trim(), out _)
            || !Guid.TryParse(SocioFondoId.Trim(), out _)
            || !Guid.TryParse(TipoTransaccionFondoId.Trim(), out _)
            || string.IsNullOrWhiteSpace(EventoBeneficioFondo)
            || !TryParseCentavosPositivos(MontoFondoTexto, out var montoCentavos))
        {
            AvisarError("Ingrese fondo, socio beneficiario, tipo de transacción, evento clave y monto positivo.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "D15.PagarBeneficioFondo",
            (cmdId, token) => Cliente.PagarBeneficioFondoAsync(
                new PagarBeneficioFondoSolicitud
                {
                    ComandoId = cmdId.Valor,
                    FondoId = FondoOperacionId.Trim(),
                    SocioBeneficiarioId = SocioFondoId.Trim(),
                    TipoTransaccionId = TipoTransaccionFondoId.Trim(),
                    EventoClave = EventoBeneficioFondo.Trim(),
                    MontoCentavos = montoCentavos,
                },
                deadline: Plazo(20),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r => AvisarExito($"Beneficio pagado · Saldo resultante del fondo: {FormatosOperativos.FormatearDolares(r.Datos?.SaldoResultanteCentavos ?? 0)}."),
            ct);
    }

    private static bool TryParseDecimalPositivo(string? texto, out decimal valor) =>
        decimal.TryParse(texto?.Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out valor)
        && valor > 0m;

    private static bool TryParseCentavosPositivos(string? texto, out long centavos)
    {
        if (TryParseDecimalPositivo(texto, out var dolares))
        {
            centavos = (long)decimal.Round(dolares * 100m, 0, MidpointRounding.AwayFromZero);
            return centavos > 0;
        }

        centavos = 0;
        return false;
    }
}
