using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para registrar una garantía real vinculada a un crédito.</summary>
public sealed record FormularioRegistrarGarantiaReal(PantallaGarantiasYGarantesViewModel Pantalla);
public sealed record FormularioRevaluarGarantiaReal(PantallaGarantiasYGarantesViewModel Pantalla);
public sealed record FormularioLiberarGarantias(PantallaGarantiasYGarantesViewModel Pantalla);

/// <summary>Fila de historial de sesión para garantías reales registradas o revaluadas.</summary>
public sealed record FilaGarantiaRegistradaTabla(
    string GarantiaId,
    string ReferenciaLegible,
    string CreditoId,
    string Tipo,
    string NumeroRegistro,
    string ValorAvaluo,
    string ValorRealizacion,
    string ValorCubierto,
    string FechaAvaluo,
    string Perito);

/// <summary>Fila de historial de sesión para garantes solidarios con bloqueo de ahorro.</summary>
public sealed record FilaGaranteRegistradoTabla(
    string GaranteId,
    string ReferenciaLegible,
    string CreditoId,
    string SocioGaranteId,
    string SocioLegible,
    string PorcentajeBloqueo,
    string MontoBloqueado,
    string EstadoBloqueo,
    string BloqueoId)
{
    public string TipoEstadoBloqueo => EstadoBloqueo switch
    {
        "Activo" => "activa",
        "Liberado" => "inactiva",
        "Pendiente" => "pendiente",
        _ => "inactiva",
    };
}

/// <summary>Gestión de garantías reales, revalúos, garantes solidarios y liberación al cancelar crédito.</summary>
public sealed partial class PantallaGarantiasYGarantesViewModel : PantallaConConfirmacionViewModel, IPantalla
{
    internal void AlDesmontarVista()
    {
        CancelarBusquedaPropietaria();
        CancelarConfirmacion();
        BuscadorCreditoGarantia.CancelarConsultas();
        BuscadorCreditoGarante.CancelarConsultas();
        BuscadorCreditoLiberacion.CancelarConsultas();
    }

    private readonly List<FilaGarantiaRegistradaTabla> _garantias = [];
    private readonly List<FilaGaranteRegistradoTabla> _garantes = [];
    private CancellationTokenSource? _busquedaPropietariaCts;
    private int _revisionBusquedaPropietaria;
    private string? _textoPropietariaConfirmado;

    public PantallaGarantiasYGarantesViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorCreditoGarantia = new BuscadorCreditoPredictivoViewModel(canal, credito => { CreditoGarantiaId = credito.CreditoId; return Task.CompletedTask; }, alInvalidarSeleccion: InvalidarCreditoGarantia);
        BuscadorCreditoGarante = new BuscadorCreditoPredictivoViewModel(canal, credito => { CreditoGaranteId = credito.CreditoId; return Task.CompletedTask; }, alInvalidarSeleccion: InvalidarCreditoGarante);
        BuscadorCreditoLiberacion = new BuscadorCreditoPredictivoViewModel(canal, credito => { CreditoLiberacionId = credito.CreditoId; return Task.CompletedTask; }, estado: "CANCELADO", alInvalidarSeleccion: InvalidarCreditoLiberacion);
        BuscadorSocioGarante = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioGaranteAsync, TextoSocioGaranteEditadoAsync);
        BuscadorSocioGarante.PropertyChanged += AlCambiarTextoSocioGarante;
        BuscadorPropietaria = new BuscadorSocioPredictivoViewModel(canal, SeleccionarPropietariaAsync, BuscarTextoPropietariaAsync);
        BuscadorPropietaria.PropertyChanged += AlCambiarTextoPropietaria;
    }

    public BuscadorSocioPredictivoViewModel BuscadorSocioGarante { get; }
    public BuscadorSocioPredictivoViewModel BuscadorPropietaria { get; }
    public BuscadorCreditoPredictivoViewModel BuscadorCreditoGarantia { get; }
    public BuscadorCreditoPredictivoViewModel BuscadorCreditoGarante { get; }
    public BuscadorCreditoPredictivoViewModel BuscadorCreditoLiberacion { get; }

    private void InvalidarCreditoGarantia() { CreditoGarantiaId = string.Empty; CancelarConfirmacion(); }
    private void InvalidarCreditoGarante() { CreditoGaranteId = string.Empty; CancelarConfirmacion(); }
    private void InvalidarCreditoLiberacion() { CreditoLiberacionId = string.Empty; CancelarConfirmacion(); }

    /// <inheritdoc />
    public string Titulo => "Garantías y garantes";

    /// <inheritdoc />
    public string Modulo => "Créditos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarGarantia];


    private static readonly OpcionTipoGarantia[] TiposGarantiaRealFijos =
    [
        new("A12", "Hipotecaria"),
        new("A13", "Prendaria"),
        new("A22", "Otras garantías reales"),
    ];

    public IReadOnlyList<OpcionTipoGarantia> TiposGarantiaReal { get; } = TiposGarantiaRealFijos;

    public PaginadorLista<FilaGarantiaRegistradaTabla> PaginadorGarantias { get; } = new(8);
    public PaginadorLista<FilaGaranteRegistradoTabla> PaginadorGarantes { get; } = new(8);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenGarantiaRevaluo), nameof(ResumenCreditoGarantia), nameof(ResumenCreditoLiberacion))]
    public partial FilaGarantiaRegistradaTabla? GarantiaSeleccionada { get; set; }

    // --- Tab 0: Garantías reales y revalúo ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCreditoGarantia))]
    public partial string CreditoGarantiaId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionTipoGarantia? TipoGarantiaActual { get; set; } = TiposGarantiaRealFijos[0];
    [ObservableProperty] public partial string NumeroRegistro { get; set; } = string.Empty;
    private const string DeteccionDocumentoPropietaria = "Cédula o RUC";
    public IReadOnlyList<string> TiposDocumentoPropietaria { get; } = [DeteccionDocumentoPropietaria, "Pasaporte", "Refugiado"];
    [ObservableProperty] public partial string TipoIdentificacionPropietaria { get; set; } = DeteccionDocumentoPropietaria;
    [ObservableProperty] public partial string IdentificacionPropietariaBusqueda { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaPropietaria))]
    public partial SocioRapidoEncontrado? PersonaPropietariaEncontrada { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaPropietaria))]
    public partial string PersonaPropietariaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string DescripcionGarantia { get; set; } = string.Empty;
    [ObservableProperty] public partial string ValorAvaluoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ValorRealizacionTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ValorCubiertoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaAvaluo { get; set; } = string.Empty;
    [ObservableProperty] public partial string Perito { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenGarantiaExistente))]
    public partial string GarantiaExistenteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenGarantia { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenGarantiaRevaluo))]
    public partial string GarantiaRevaluoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevoValorAvaluoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevoValorRealizacionTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevaFechaAvaluo { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevoPerito { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenRevaluo { get; private set; } = string.Empty;

    // --- Tab 1: Garantes y liberación ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCreditoGarante))]
    public partial string CreditoGaranteId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioGarante))]
    public partial SocioRapidoEncontrado? SocioGaranteEncontrado { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioGarante))]
    public partial string SocioGaranteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string PctBloqueoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenGarante { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCreditoLiberacion))]
    public partial string CreditoLiberacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenLiberacion { get; private set; } = string.Empty;

    public string ResumenCreditoGarantia => !string.IsNullOrWhiteSpace(CreditoGarantiaId)
        ? "Crédito seleccionado."
        : "Seleccione un crédito para vincular la garantía.";

    public string ResumenPersonaPropietaria => PersonaPropietariaEncontrada is { } p
        ? $"{p.NombreCompleto} · ID {p.Identificacion}"
        : !string.IsNullOrWhiteSpace(PersonaPropietariaId)
            ? "Persona propietaria vinculada desde la sesión."
            : string.Empty;

    public string ResumenGarantiaExistente => string.IsNullOrWhiteSpace(GarantiaExistenteId)
        ? "Registro nuevo (sin garantía previa vinculada)."
        : "Actualizando garantía real existente.";

    public string ResumenGarantiaRevaluo => GarantiaSeleccionada is { } g
        ? $"{g.Tipo} · Reg. {g.NumeroRegistro} · Avalúo {g.ValorAvaluo}"
        : !string.IsNullOrWhiteSpace(GarantiaRevaluoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimaGarantiaId)
            ? "Garantía real seleccionada desde la sesión."
            : "Seleccione una garantía en la tabla.";

    public string ResumenCreditoGarante => !string.IsNullOrWhiteSpace(CreditoGaranteId)
        ? "Crédito seleccionado."
        : "Seleccione el crédito del garante.";

    public string ResumenSocioGarante => SocioGaranteEncontrado is { EsSocio: true } s
        ? $"{s.NombreCompleto} · ID {s.Identificacion}"
        : !string.IsNullOrWhiteSpace(SocioGaranteId)
            ? "Socio garante vinculado."
            : "Busque al socio garante por cédula o RUC.";

    public string ResumenCreditoLiberacion => !string.IsNullOrWhiteSpace(CreditoLiberacionId)
        ? "Crédito seleccionado."
        : "Seleccione un crédito cancelado.";

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task BuscarPersonaPropietariaAsync(CancellationToken ct)
    {
        var entrada = IdentificacionPropietariaBusqueda.Trim();
        if (entrada.Length == 0 || !PuedeEditar || UsuarioActualId is null)
        {
            return;
        }

        CancelarBusquedaPropietaria();
        var revision = ++_revisionBusquedaPropietaria;
        using var consulta = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _busquedaPropietariaCts = consulta;
        var version = VersionSesion;
        var tipo = TipoIdentificacionPropietaria == DeteccionDocumentoPropietaria
            ? entrada.Length == 13 ? "RUC" : "Cédula"
            : TipoIdentificacionPropietaria;
        try
        {
            var (persona, _) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(Canal, tipo, entrada, Plazo(), consulta.Token);
            if (!EsSesionVigente(version) || !PuedeAplicarRespuestaPropietaria(revision, _revisionBusquedaPropietaria, entrada,
                    IdentificacionPropietariaBusqueda.Trim(), consulta.Token))
            {
                return;
            }

            PersonaPropietariaEncontrada = persona;
            if (persona is null)
            {
                PublicarAviso(TipoNotificacion.Error, "No se pudo confirmar el documento de la persona propietaria. Revise el tipo y el número o seleccione una sugerencia.");
                return;
            }

            PersonaPropietariaId = persona.PersonaId;
        }
        finally
        {
            Interlocked.CompareExchange(ref _busquedaPropietariaCts, null, consulta);
        }
    }

    private Task SeleccionarPropietariaAsync(OpcionBusquedaSocio opcion)
    {
        if (!PuedeEditar || string.IsNullOrWhiteSpace(opcion.PersonaId))
        {
            return Task.CompletedTask;
        }

        CancelarBusquedaPropietaria();
        _textoPropietariaConfirmado = opcion.Identificacion;
        BuscadorPropietaria.Texto = opcion.Identificacion;
        IdentificacionPropietariaBusqueda = opcion.Identificacion;
        PersonaPropietariaEncontrada = new SocioRapidoEncontrado(
            opcion.PersonaId, opcion.NombreCompleto, opcion.Identificacion,
            string.Empty,
            opcion.SocioId, opcion.NumeroSocio, opcion.Estado);
        PersonaPropietariaId = opcion.PersonaId;
        return Task.CompletedTask;
    }

    private Task BuscarTextoPropietariaAsync(string texto)
    {
        IdentificacionPropietariaBusqueda = texto;
        return string.IsNullOrWhiteSpace(texto)
            ? Task.CompletedTask
            : BuscarPersonaPropietariaCommand.ExecuteAsync(null);
    }

    private void AlCambiarTextoPropietaria(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            return;
        }

        if (!string.Equals(BuscadorPropietaria.Texto, _textoPropietariaConfirmado, StringComparison.Ordinal))
        {
            _textoPropietariaConfirmado = null;
            IdentificacionPropietariaBusqueda = BuscadorPropietaria.Texto;
        }
    }

    private Task SeleccionarSocioGaranteAsync(OpcionBusquedaSocio opcion)
    {
        SocioGaranteEncontrado = new SocioRapidoEncontrado(
            opcion.PersonaId, opcion.NombreCompleto, opcion.Identificacion,
            string.Empty,
            opcion.SocioId, opcion.NumeroSocio, opcion.Estado);
        SocioGaranteId = opcion.SocioId;
        return Task.CompletedTask;
    }

    private Task TextoSocioGaranteEditadoAsync(string texto)
    {
        SocioGaranteEncontrado = null;
        SocioGaranteId = string.Empty;
        return Task.CompletedTask;
    }

    partial void OnTipoIdentificacionPropietariaChanged(string value)
    {
        CancelarBusquedaPropietaria();
        _textoPropietariaConfirmado = null;
        PersonaPropietariaEncontrada = null;
        PersonaPropietariaId = string.Empty;
    }

    partial void OnIdentificacionPropietariaBusquedaChanged(string value)
    {
        CancelarBusquedaPropietaria();
        PersonaPropietariaEncontrada = null;
        PersonaPropietariaId = string.Empty;
    }

    private void AlCambiarTextoSocioGarante(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            SocioGaranteEncontrado = null;
            SocioGaranteId = string.Empty;
        }
    }

    partial void OnGarantiaSeleccionadaChanged(FilaGarantiaRegistradaTabla? value)
    {
        if (value is not null)
        {
            GarantiaRevaluoId = value.GarantiaId;
            CreditoGarantiaId = value.CreditoId;
            CreditoLiberacionId = value.CreditoId;
        }
    }

    [RelayCommand]
    private void AbrirRegistrarGarantiaReal()
    {
        if (PuedeEditar)
        {
            AbrirDrawerFlotante(new FormularioRegistrarGarantiaReal(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoCreditoId is { Length: > 0 } creditoId)
        {
            CreditoGarantiaId = creditoId;
            CreditoGaranteId = creditoId;
            CreditoLiberacionId = creditoId;
        }

        if (Canal.Operativo.UltimaGarantiaId is { Length: > 0 } garantiaId)
        {
            GarantiaRevaluoId = garantiaId;
        }

        if (Canal.Operativo.UltimoSocioId is { Length: > 0 } socioId && string.IsNullOrWhiteSpace(PersonaPropietariaId))
        {
            PersonaPropietariaId = socioId;
        }
    }

    [RelayCommand]
    private async Task RegistrarGarantiaRealAsync(CancellationToken ct)
    {
        var credTexto = CreditoGarantiaId;
        if (!FormatosOperativos.TryParseUuid(credTexto, out var creditoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del crédito.");
            return;
        }

        if (!FormatosOperativos.TryParseUuid(PersonaPropietariaId, out var propietariaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido de la persona propietaria de la garantía.");
            return;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(GarantiaExistenteId, out var garantiaExistente))
        {
            PublicarAviso(TipoNotificacion.Error, "El identificador de garantía existente es inválido.");
            return;
        }

        var tipo = (TipoGarantiaActual ?? TiposGarantiaReal[0]).Codigo;
        var registro = NumeroRegistro.Trim();
        var descripcion = DescripcionGarantia.Trim();
        var fechaTexto = FechaAvaluo.Trim();
        var perito = Perito.Trim();
        if (registro.Length == 0 || descripcion.Length == 0 || fechaTexto.Length == 0 || perito.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Complete número de registro, descripción, fecha del avalúo y perito.");
            return;
        }

        if (!DateOnly.TryParseExact(fechaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaAvaluo))
        {
            PublicarAviso(TipoNotificacion.Error, "La fecha del avalúo debe usar formato DD/MM/AAAA.");
            return;
        }

        var fecha = fechaAvaluo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        if (!FormatosOperativos.TryParseCentavos(ValorAvaluoTexto, out var avaluo)
            || !FormatosOperativos.TryParseCentavos(ValorRealizacionTexto, out var realizacion)
            || !FormatosOperativos.TryParseCentavos(ValorCubiertoTexto, out var cubierto))
        {
            PublicarAviso(TipoNotificacion.Error, "Los valores de avalúo, realización y cobertura deben ser montos positivos en USD.");
            return;
        }

        var solicitud = new RegistrarGarantiaRealSolicitud
        {
            CreditoId = creditoId.ToString("D"),
            Tipo = tipo,
            NumeroRegistro = registro,
            PersonaPropietariaId = propietariaId.ToString("D"),
            Descripcion = descripcion,
            ValorAvaluo = new Dinero { Centavos = avaluo },
            ValorRealizacion = new Dinero { Centavos = realizacion },
            FechaAvaluo = fecha,
            Perito = perito,
            ValorCubierto = new Dinero { Centavos = cubierto },
            GarantiaExistenteId = garantiaExistente,
        };

        await EjecutarEscrituraAsync(
            "D6.RegistrarGarantiaReal",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                    .RegistrarGarantiaRealAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Garantia is not null
                ? null
                : r.Error ?? new Error { Mensaje = "No se pudo registrar la garantía real." },
            r =>
            {
                var g = r.Garantia!;
                Canal.Operativo.UltimaGarantiaId = g.GarantiaId;
                Canal.Operativo.UltimoCreditoId = g.CreditoId;
                GarantiaRevaluoId = g.GarantiaId;
                CreditoGaranteId = g.CreditoId;
                CreditoLiberacionId = g.CreditoId;

                var fila = new FilaGarantiaRegistradaTabla(
                    g.GarantiaId,
                    ReferenciaLegible("Garantía", g.GarantiaId),
                    g.CreditoId,
                    EtiquetaTipoGarantia(g.Tipo),
                    g.NumeroRegistro,
                    FormatosOperativos.FormatearDolares(g.ValorAvaluo?.Centavos ?? avaluo),
                    FormatosOperativos.FormatearDolares(g.ValorRealizacion?.Centavos ?? realizacion),
                    FormatosOperativos.FormatearDolares(g.ValorCubierto?.Centavos ?? cubierto),
                    g.FechaAvaluo,
                    g.Perito);
                ActualizarGarantiaEnSesion(fila);
                ResumenGarantia = $"{ReferenciaLegible("Garantía", g.GarantiaId)} ({EtiquetaTipoGarantia(g.Tipo)}) registrada · Cobertura {FormatosOperativos.FormatearDolares(g.ValorCubierto?.Centavos ?? 0)} · Vigente desde {FechaVisible.Formatear(g.Desde)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Garantía real registrada ({EtiquetaTipoGarantia(g.Tipo)}).");
            },
            ct);
    }

    [RelayCommand]
    private async Task RevaluarGarantiaRealAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(GarantiaRevaluoId, out var garantiaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione la garantía real a revaluar.");
            return;
        }

        var fechaTexto = NuevaFechaAvaluo.Trim();
        var perito = NuevoPerito.Trim();
        if (fechaTexto.Length == 0 || perito.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la nueva fecha del avalúo y el perito.");
            return;
        }

        if (!DateOnly.TryParseExact(fechaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaRevaluo))
        {
            PublicarAviso(TipoNotificacion.Error, "La nueva fecha del avalúo debe usar formato DD/MM/AAAA.");
            return;
        }

        var fecha = fechaRevaluo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        if (!FormatosOperativos.TryParseCentavos(NuevoValorAvaluoTexto, out var avaluo)
            || !FormatosOperativos.TryParseCentavos(NuevoValorRealizacionTexto, out var realizacion))
        {
            PublicarAviso(TipoNotificacion.Error, "Los nuevos valores de avalúo y realización deben ser montos positivos en USD.");
            return;
        }

        var solicitud = new RevaluarGarantiaRealSolicitud
        {
            GarantiaId = garantiaId.ToString("D"),
            NuevoValorAvaluo = new Dinero { Centavos = avaluo },
            NuevoValorRealizacion = new Dinero { Centavos = realizacion },
            NuevaFechaAvaluo = fecha,
            NuevoPerito = perito,
        };

        await EjecutarEscrituraAsync(
            "D6.RevaluarGarantiaReal",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                    .RevaluarGarantiaRealAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Garantia is not null
                ? null
                : r.Error ?? new Error { Mensaje = "No se pudo revaluar la garantía real." },
            r =>
            {
                var g = r.Garantia!;
                Canal.Operativo.UltimaGarantiaId = g.GarantiaId;
                var existente = _garantias.FindIndex(item => string.Equals(item.GarantiaId, g.GarantiaId, StringComparison.OrdinalIgnoreCase));
                var fila = new FilaGarantiaRegistradaTabla(
                    g.GarantiaId,
                    ReferenciaLegible("Garantía", g.GarantiaId),
                    existente >= 0 ? _garantias[existente].CreditoId : CreditoGarantiaId.Trim(),
                    EtiquetaTipoGarantia(g.Tipo),
                    g.NumeroRegistro,
                    FormatosOperativos.FormatearDolares(g.ValorAvaluo?.Centavos ?? avaluo),
                    FormatosOperativos.FormatearDolares(g.ValorRealizacion?.Centavos ?? realizacion),
                    existente >= 0 ? _garantias[existente].ValorCubierto : "—",
                    g.FechaAvaluo,
                    g.Perito);
                ActualizarGarantiaEnSesion(fila);
                ResumenRevaluo = $"Garantía {ReferenciaLegible("Garantía", g.GarantiaId)} revaluada ({FechaVisible.Formatear(g.FechaAvaluo)}) · Nuevo avalúo {FormatosOperativos.FormatearDolares(g.ValorAvaluo?.Centavos ?? avaluo)}";
                if (ModeloFormularioFlotante is FormularioRevaluarGarantiaReal)
                {
                    CerrarFormularioFlotanteAlExito();
                }

                PublicarAviso(TipoNotificacion.Exito, "Garantía real revaluada.");
            },
            ct);
    }

    [RelayCommand]
    private void AbrirRevaluarGarantia(FilaGarantiaRegistradaTabla? garantia)
    {
        if (!PuedeEditar || garantia is null || !_garantias.Contains(garantia))
        {
            return;
        }
        NuevoValorAvaluoTexto = NuevoValorRealizacionTexto = NuevaFechaAvaluo = NuevoPerito = string.Empty;
        GarantiaSeleccionada = garantia;
        GarantiaRevaluoId = garantia.GarantiaId;
        AbrirModalFlotante(new FormularioRevaluarGarantiaReal(this), 680);
    }

    [RelayCommand]
    private void AbrirLiberarGarantias()
    {
        if (!PuedeEditar)
        {
            return;
        }
        BuscadorCreditoLiberacion.Limpiar();
        AbrirModalFlotante(new FormularioLiberarGarantias(this), 680);
    }

    [RelayCommand]
    private async Task RegistrarGaranteCreditoAsync(CancellationToken ct)
    {
        var credTexto = CreditoGaranteId;
        if (!FormatosOperativos.TryParseUuid(credTexto, out var creditoId)
            || !FormatosOperativos.TryParseUuid(SocioGaranteId, out var socioGaranteId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificadores válidos para el crédito y el socio garante.");
            return;
        }

        if (!FormatosOperativos.TryParsePorcentajeMillonesimas(PctBloqueoTexto, out var pctMillonesimas)
            || pctMillonesimas > 1_000_000)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un porcentaje de bloqueo válido mayor a 0 y hasta 100 %.");
            return;
        }

        var solicitud = new RegistrarGaranteCreditoSolicitud
        {
            CreditoId = creditoId.ToString("D"),
            SocioGaranteId = socioGaranteId.ToString("D"),
            PctBloqueo = new Tasa { Millonesimas = pctMillonesimas },
        };

        await EjecutarEscrituraAsync(
            "D6.RegistrarGaranteCredito",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                    .RegistrarGaranteCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Garante is not null
                ? null
                : r.Error ?? new Error { Mensaje = "No se pudo registrar al garante solidario." },
            r =>
            {
                var g = r.Garante!;
                Canal.Operativo.UltimoCreditoId = g.CreditoId;
                CreditoLiberacionId = g.CreditoId;

                _garantes.RemoveAll(item => string.Equals(item.GaranteId, g.GaranteId, StringComparison.OrdinalIgnoreCase));
                _garantes.Insert(0, new FilaGaranteRegistradoTabla(
                    g.GaranteId,
                    ReferenciaLegible("Garante", g.GaranteId),
                    g.CreditoId,
                    g.SocioGaranteId,
                    SocioGaranteEncontrado is { } socio
                        ? $"{socio.NombreCompleto} · {socio.Identificacion}"
                        : ReferenciaLegible("Socio", g.SocioGaranteId),
                    FormatosOperativos.FormatearPorcentaje(g.PctBloqueo?.Millonesimas ?? pctMillonesimas),
                    FormatosOperativos.FormatearDolares(g.MontoBloqueado?.Centavos ?? 0),
                    EtiquetaEstadoBloqueo(g.EstadoBloqueo),
                    g.BloqueoId));
                PaginadorGarantes.RefrescarFuente(_garantes);

                ResumenGarante = $"Garante {ReferenciaLegible("Garante", g.GaranteId)} registrado · Bloqueo aplicado: {FormatosOperativos.FormatearDolares(g.MontoBloqueado?.Centavos ?? 0)} · Saldo bloqueado de la cuenta: {FormatosOperativos.FormatearDolares(g.SaldoBloqueadoCuenta?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, "Garante solidario registrado y ahorro bloqueado.");
            },
            ct);
    }

    [RelayCommand]
    private void LiberarGarantiasCredito()
    {
        var credTexto = ObtenerCreditoEfectivoLiberacion();
        if (!FormatosOperativos.TryParseUuid(credTexto, out var creditoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del crédito cancelado.");
            return;
        }

        var creditoCapturado = credTexto;
        var garantiaCapturada = GarantiaSeleccionada?.GarantiaId;

        PrepararConfirmacion(
            "Confirmar liberación de garantías y bloqueos",
            "Esta acción libera las garantías reales vigentes y los bloqueos de ahorro de garantes del crédito cancelado.",
            "Se liberarán las garantías reales y los bloqueos de ahorro vigentes asociados al crédito seleccionado.",
            "Liberar garantías",
            token => EnviarLiberacionAsync(creditoId.ToString("D"), token),
            () => UsuarioActualId is not null
                && PuedeEditar
                && ContextoLiberacionVigente(
                    creditoCapturado,
                    garantiaCapturada,
                    ObtenerCreditoEfectivoLiberacion(),
                    GarantiaSeleccionada?.GarantiaId));
    }

    private string? ObtenerCreditoEfectivoLiberacion() => CreditoLiberacionId;

    internal static bool ContextoLiberacionVigente(
        string? creditoCapturado,
        string? garantiaCapturada,
        string? creditoActual,
        string? garantiaActual) =>
        string.Equals(creditoCapturado, creditoActual, StringComparison.Ordinal)
        && string.Equals(garantiaCapturada, garantiaActual, StringComparison.Ordinal);

    private Task EnviarLiberacionAsync(string creditoId, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            "D6.LiberarGarantiasCredito",
            async (id, token) =>
            {
                using var llamada = Canal.Cliente<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                    .LiberarGarantiasCreditoAsync(
                        new LiberarGarantiasCreditoSolicitud
                        {
                            ComandoId = new ComandoId { Valor = id.ToString("D") },
                            CreditoId = creditoId,
                        },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Liberacion is not null
                ? null
                : r.Error ?? new Error { Mensaje = "No se pudieron liberar las garantías del crédito." },
            r =>
            {
                var l = r.Liberacion!;
                ResumenLiberacion = $"Garantías reales liberadas: {l.GarantiasRealesLiberadas} · Bloqueos de garantes liberados: {l.BloqueosGarantesLiberados} ({FormatosOperativos.FormatearDolares(l.MontoBloqueosLiberados?.Centavos ?? 0)}) · Fecha {FechaVisible.Formatear(l.FechaLiberacion)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, "Garantías y bloqueos liberados correctamente.");
            },
            ct);

    private void ActualizarGarantiaEnSesion(FilaGarantiaRegistradaTabla fila)
    {
        _garantias.RemoveAll(item => string.Equals(item.GarantiaId, fila.GarantiaId, StringComparison.OrdinalIgnoreCase));
        _garantias.Insert(0, fila);
        PaginadorGarantias.RefrescarFuente(_garantias);
    }

    private void CancelarBusquedaPropietaria()
    {
        _revisionBusquedaPropietaria++;
        var consulta = Interlocked.Exchange(ref _busquedaPropietariaCts, null);
        if (consulta is not null)
        {
            try
            {
                consulta.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // La respuesta completó justo antes de invalidarse el texto.
            }

        }
    }

    internal static bool PuedeAplicarRespuestaPropietaria(
        int revision,
        int revisionActual,
        string textoConsultado,
        string textoActual,
        CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested
        && revision == revisionActual
        && string.Equals(textoConsultado, textoActual, StringComparison.Ordinal);

    private static string ReferenciaLegible(string entidad, string? id) =>
        FormatosOperativos.TryParseUuid(id, out var guid)
            ? $"{entidad} · {guid.ToString("N")[^8..].ToUpperInvariant()}"
            : entidad;

    private static string EtiquetaTipoGarantia(string tipo) => tipo switch
    {
        "A12" => "Hipotecaria",
        "A13" => "Prendaria",
        "A22" => "Otras garantías reales",
        _ => "Garantía real",
    };

    private static string EtiquetaEstadoBloqueo(string estado) => estado switch
    {
        "ACTIVO" => "Activo",
        "LIBERADO" => "Liberado",
        "PENDIENTE" => "Pendiente",
        _ => "Estado no disponible",
    };

    protected override void AlCambiarUsuario()
    {
        CancelarBusquedaPropietaria();
        _textoPropietariaConfirmado = null;
        PersonaPropietariaEncontrada = SocioGaranteEncontrado = null;
        PersonaPropietariaId = SocioGaranteId = string.Empty;
        BuscadorPropietaria.Texto = string.Empty;
        BuscadorSocioGarante.Texto = string.Empty;
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        CancelarBusquedaPropietaria();
        BuscadorSocioGarante.PropertyChanged -= AlCambiarTextoSocioGarante;
        BuscadorPropietaria.PropertyChanged -= AlCambiarTextoPropietaria;
        BuscadorCreditoGarantia.Dispose();
        BuscadorCreditoGarante.Dispose();
        BuscadorCreditoLiberacion.Dispose();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        CancelarConfirmacion();
        BuscadorCreditoGarantia.Limpiar();
        BuscadorCreditoGarante.Limpiar();
        BuscadorCreditoLiberacion.Limpiar();
        TipoIdentificacionPropietaria = DeteccionDocumentoPropietaria;
        IdentificacionPropietariaBusqueda = string.Empty;
        _textoPropietariaConfirmado = null;
        BuscadorPropietaria.Texto = string.Empty;
        PersonaPropietariaEncontrada = SocioGaranteEncontrado = null;
        CreditoGarantiaId = NumeroRegistro = PersonaPropietariaId = DescripcionGarantia =
            ValorAvaluoTexto = ValorRealizacionTexto = ValorCubiertoTexto = FechaAvaluo = Perito =
            GarantiaExistenteId = ResumenGarantia = string.Empty;
        TipoGarantiaActual = TiposGarantiaReal[0];

        GarantiaRevaluoId = NuevoValorAvaluoTexto = NuevoValorRealizacionTexto =
            NuevaFechaAvaluo = NuevoPerito = ResumenRevaluo = string.Empty;

        CreditoGaranteId = SocioGaranteId = PctBloqueoTexto = ResumenGarante =
            CreditoLiberacionId = ResumenLiberacion = string.Empty;

        GarantiaSeleccionada = null;
        _garantias.Clear();
        _garantes.Clear();
        PaginadorGarantias.RefrescarFuente(_garantias);
        PaginadorGarantes.RefrescarFuente(_garantes);
    }

    public sealed record OpcionTipoGarantia(string Codigo, string Etiqueta);
}
