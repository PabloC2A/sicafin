using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para registrar una garantía real vinculada a un crédito.</summary>
public sealed record FormularioRegistrarGarantiaReal(PantallaGarantiasYGarantesViewModel Pantalla);

/// <summary>Fila de historial de sesión para garantías reales registradas o revaluadas.</summary>
public sealed record FilaGarantiaRegistradaTabla(
    string GarantiaId,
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
    string CreditoId,
    string SocioGaranteId,
    string PorcentajeBloqueo,
    string MontoBloqueado,
    string EstadoBloqueo,
    string BloqueoId);

/// <summary>Gestión de garantías reales, revalúos, garantes solidarios y liberación al cancelar crédito.</summary>
public sealed partial class PantallaGarantiasYGarantesViewModel(CanalServicio canal)
    : PantallaConConfirmacionViewModel(canal), IPantalla
{
    private readonly List<FilaGarantiaRegistradaTabla> _garantias = [];
    private readonly List<FilaGaranteRegistradoTabla> _garantes = [];

    /// <inheritdoc />
    public string Titulo => "Garantías y garantes";

    /// <inheritdoc />
    public string Modulo => "Créditos";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarGarantia];


    private static readonly OpcionTipoGarantia[] TiposGarantiaRealFijos =
    [
        new("A12", "A12 — Hipotecaria"),
        new("A13", "A13 — Prendaria"),
        new("A22", "A22 — Otras garantías reales"),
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
    [ObservableProperty] public partial string IdentificacionGaranteBusqueda { get; set; } = string.Empty;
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

    public string ResumenCreditoGarantia => !string.IsNullOrWhiteSpace(CreditoGarantiaId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoCreditoId)
        ? "Crédito vinculado desde la sesión."
        : "Consulte o conceda un crédito primero y presione Precargar desde sesión.";

    public string ResumenPersonaPropietaria => PersonaPropietariaEncontrada is { } p
        ? $"{p.NombreCompleto} · ID {p.Identificacion}"
        : !string.IsNullOrWhiteSpace(PersonaPropietariaId)
            ? "Persona propietaria vinculada desde la sesión."
            : "Busque a la persona propietaria por cédula o RUC.";

    public string ResumenGarantiaExistente => string.IsNullOrWhiteSpace(GarantiaExistenteId)
        ? "Registro nuevo (sin garantía previa vinculada)."
        : "Actualizando garantía real existente.";

    public string ResumenGarantiaRevaluo => GarantiaSeleccionada is { } g
        ? $"{g.Tipo} · Reg. {g.NumeroRegistro} · Avalúo {g.ValorAvaluo}"
        : !string.IsNullOrWhiteSpace(GarantiaRevaluoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimaGarantiaId)
            ? "Garantía real seleccionada desde la sesión."
            : "Seleccione una garantía en la tabla superior o presione Precargar desde sesión.";

    public string ResumenCreditoGarante => !string.IsNullOrWhiteSpace(CreditoGaranteId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoCreditoId)
        ? "Crédito vinculado desde la sesión."
        : "Presione Precargar desde sesión tras consultar o conceder un crédito.";

    public string ResumenSocioGarante => SocioGaranteEncontrado is { EsSocio: true } s
        ? $"{s.NombreCompleto} · ID {s.Identificacion}"
        : !string.IsNullOrWhiteSpace(SocioGaranteId)
            ? "Socio garante vinculado."
            : "Busque al socio garante por cédula o RUC.";

    public string ResumenCreditoLiberacion => !string.IsNullOrWhiteSpace(CreditoLiberacionId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoCreditoId)
        ? "Crédito vinculado para liberación de garantías."
        : "Seleccione una garantía arriba o presione Precargar desde sesión.";

    [RelayCommand]
    private async Task BuscarPersonaPropietariaAsync(CancellationToken ct)
    {
        var entrada = IdentificacionPropietariaBusqueda.Trim();
        var tipo = entrada.Length == 13 ? "RUC" : "Cédula";
        var (persona, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(Canal, tipo, entrada, Plazo(), ct);
        PersonaPropietariaEncontrada = persona;
        if (persona is null)
        {
            PublicarAviso(TipoNotificacion.Error, aviso ?? "No se encontró la persona propietaria.");
            return;
        }

        PersonaPropietariaId = persona.PersonaId;
    }

    [RelayCommand]
    private async Task BuscarSocioGaranteAsync(CancellationToken ct)
    {
        var entrada = IdentificacionGaranteBusqueda.Trim();
        var tipo = entrada.Length == 13 ? "RUC" : "Cédula";
        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(Canal, tipo, entrada, Plazo(), ct);
        SocioGaranteEncontrado = socio;
        if (socio is null)
        {
            PublicarAviso(TipoNotificacion.Error, aviso ?? "No se encontró el socio garante.");
            return;
        }

        if (!socio.EsSocio)
        {
            SocioGaranteId = string.Empty;
            PublicarAviso(TipoNotificacion.Advertencia, "La persona encontrada aún no está admitida como socio.");
            return;
        }

        SocioGaranteId = socio.SocioId!;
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
        var credTexto = string.IsNullOrWhiteSpace(CreditoGarantiaId) ? Canal.Operativo.UltimoCreditoId : CreditoGarantiaId;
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
                    g.CreditoId,
                    g.Tipo,
                    g.NumeroRegistro,
                    FormatosOperativos.FormatearDolares(g.ValorAvaluo?.Centavos ?? avaluo),
                    FormatosOperativos.FormatearDolares(g.ValorRealizacion?.Centavos ?? realizacion),
                    FormatosOperativos.FormatearDolares(g.ValorCubierto?.Centavos ?? cubierto),
                    g.FechaAvaluo,
                    g.Perito);
                ActualizarGarantiaEnSesion(fila);
                ResumenGarantia = $"Garantía {g.GarantiaId} ({g.Tipo}) registrada · Cobertura {FormatosOperativos.FormatearDolares(g.ValorCubierto?.Centavos ?? 0)} · Vigente desde {g.Desde}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Garantía real registrada ({g.Tipo}).");
            },
            ct);
    }

    [RelayCommand]
    private async Task RevaluarGarantiaRealAsync(CancellationToken ct)
    {
        var garTexto = string.IsNullOrWhiteSpace(GarantiaRevaluoId) ? Canal.Operativo.UltimaGarantiaId : GarantiaRevaluoId;
        if (!FormatosOperativos.TryParseUuid(garTexto, out var garantiaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la garantía real a revaluar.");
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
                    existente >= 0 ? _garantias[existente].CreditoId : CreditoGarantiaId.Trim(),
                    g.Tipo,
                    g.NumeroRegistro,
                    FormatosOperativos.FormatearDolares(g.ValorAvaluo?.Centavos ?? avaluo),
                    FormatosOperativos.FormatearDolares(g.ValorRealizacion?.Centavos ?? realizacion),
                    existente >= 0 ? _garantias[existente].ValorCubierto : "—",
                    g.FechaAvaluo,
                    g.Perito);
                ActualizarGarantiaEnSesion(fila);
                ResumenRevaluo = $"Garantía {g.GarantiaId} revaluada ({FechaVisible.Formatear(g.FechaAvaluo)}) · Nuevo avalúo {FormatosOperativos.FormatearDolares(g.ValorAvaluo?.Centavos ?? avaluo)}";
                PublicarAviso(TipoNotificacion.Exito, "Garantía real revaluada.");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarGaranteCreditoAsync(CancellationToken ct)
    {
        var credTexto = string.IsNullOrWhiteSpace(CreditoGaranteId) ? Canal.Operativo.UltimoCreditoId : CreditoGaranteId;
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
                    g.CreditoId,
                    g.SocioGaranteId,
                    FormatosOperativos.FormatearPorcentaje(g.PctBloqueo?.Millonesimas ?? pctMillonesimas),
                    FormatosOperativos.FormatearDolares(g.MontoBloqueado?.Centavos ?? 0),
                    g.EstadoBloqueo,
                    g.BloqueoId));
                PaginadorGarantes.RefrescarFuente(_garantes);

                ResumenGarante = $"Garante {g.GaranteId} registrado · Bloqueo {g.BloqueoId} ({FormatosOperativos.FormatearDolares(g.MontoBloqueado?.Centavos ?? 0)}) · Saldo bloqueado cuenta {FormatosOperativos.FormatearDolares(g.SaldoBloqueadoCuenta?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, "Garante solidario registrado y ahorro bloqueado.");
            },
            ct);
    }

    [RelayCommand]
    private void LiberarGarantiasCredito()
    {
        var credTexto = string.IsNullOrWhiteSpace(CreditoLiberacionId)
            ? string.IsNullOrWhiteSpace(CreditoGaranteId) ? Canal.Operativo.UltimoCreditoId : CreditoGaranteId
            : CreditoLiberacionId;
        if (!FormatosOperativos.TryParseUuid(credTexto, out var creditoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del crédito cancelado.");
            return;
        }

        PrepararConfirmacion(
            "Confirmar liberación de garantías y bloqueos",
            "Esta acción libera las garantías reales vigentes y los bloqueos de ahorro de garantes del crédito cancelado.",
            $"Crédito ID: {creditoId:D}",
            "Liberar garantías",
            token => EnviarLiberacionAsync(creditoId.ToString("D"), token),
            () => UsuarioActualId is not null && PuedeEditar);
    }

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
                ResumenLiberacion = $"Crédito {l.CreditoId} · Garantías reales liberadas: {l.GarantiasRealesLiberadas} · Bloqueos de garantes liberados: {l.BloqueosGarantesLiberados} ({FormatosOperativos.FormatearDolares(l.MontoBloqueosLiberados?.Centavos ?? 0)}) · Fecha {FechaVisible.Formatear(l.FechaLiberacion)}";
                PublicarAviso(TipoNotificacion.Exito, "Garantías y bloqueos liberados correctamente.");
            },
            ct);

    private void ActualizarGarantiaEnSesion(FilaGarantiaRegistradaTabla fila)
    {
        _garantias.RemoveAll(item => string.Equals(item.GarantiaId, fila.GarantiaId, StringComparison.OrdinalIgnoreCase));
        _garantias.Insert(0, fila);
        PaginadorGarantias.RefrescarFuente(_garantias);
    }

    protected override void LimpiarFormulario()
    {
        CancelarConfirmacion();
        IdentificacionPropietariaBusqueda = IdentificacionGaranteBusqueda = string.Empty;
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
