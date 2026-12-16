using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaSociosViewModel
{
    private const long LimiteArchivoD3Bytes = 10 * 1024 * 1024;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionarSolicitudAdmision;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionarEvidenciaAdmision;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionarRespaldoBaja;
    private ArchivoDigitalCargado? _archivoSolicitudAdmision;
    private ArchivoDigitalCargado? _archivoEvidenciaAdmision;
    private ArchivoDigitalCargado? _archivoRespaldoBaja;

    public IReadOnlyList<Opcion> CausasBaja { get; } =
    [
        new("RETIRO", "Retiro voluntario"),
        new("EXCLUSION", "Exclusión por resolución"),
        new("PERDIDA_DE_VINCULO", "Pérdida de vínculo"),
        new("FALLECIMIENTO", "Fallecimiento"),
    ];

    public IReadOnlyList<Opcion> MediosPagoLiquidacion { get; } =
    [
        new("EFECTIVO", "Efectivo en caja"),
        new("TRANSFERENCIA", "Transferencia"),
    ];

    public IReadOnlyList<OpcionPoliticaRetencion> PoliticasRetencion { get; } = CatalogoPoliticasRetencion.Predeterminadas;
    public IReadOnlyList<string> TiposIdentificacionBusqueda { get; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda;

    public ObservableCollection<OpcionVinculoComunCatalogo> VinculosComunesDisponibles { get; } =
        [new OpcionVinculoComunCatalogo(string.Empty, "Seleccione el vínculo común")];

    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } =
        [new OpcionResolucionOrganoCatalogo(string.Empty, "Sin resolución vinculada")];

    public ObservableCollection<OpcionUsuarioCatalogo> UsuariosDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin selección")];

    [ObservableProperty] public partial int IndicePestana { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarBotonNuevaPersona), nameof(MostrarAccionPadronVacio))]
    public partial bool PuedeGestionarPersona { get; private set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarAccionAdmitir), nameof(MostrarMenuOperacionesPadron))]
    public partial bool PuedeAdmitirSocio { get; private set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarAccionBaja), nameof(MostrarMenuOperacionesPadron))]
    public partial bool PuedeDarDeBajaSocio { get; private set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeVerLiquidacion), nameof(MostrarAccionLiquidacion), nameof(MostrarMenuOperacionesPadron))]
    public partial bool PuedeLiquidarHaberes { get; private set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeVerLiquidacion), nameof(MostrarAccionLiquidacion), nameof(MostrarMenuOperacionesPadron))]
    public partial bool PuedePagarLiquidacion { get; private set; } = true;

    public bool MostrarBotonNuevaPersona => PuedeGestionarPersona && MostrarPadron;
    public bool PuedeVerLiquidacion => PuedeLiquidarHaberes || PuedePagarLiquidacion;

    // --- Admisión ---
    [ObservableProperty] public partial string TipoIdentificacionAdmisionBusqueda { get; set; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda[0];
    [ObservableProperty] public partial string IdentificacionAdmisionBusqueda { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaAdmision))]
    public partial SocioRapidoEncontrado? PersonaAdmisionEncontrada { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaAdmision))]
    public partial string AdmisionPersonaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AdmisionFechaSolicitud { get; set; } = DateOnly.FromDateTime(canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    [ObservableProperty] public partial OpcionVinculoComunCatalogo? AdmisionVinculoSeleccionado { get; set; }
    [ObservableProperty] public partial string AdmisionVinculoId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool AdmisionEsFundador { get; set; }
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? AdmisionResolucionSeleccionada { get; set; }
    [ObservableProperty] public partial string AdmisionResolucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? AdmisionDignatarioSeleccionado { get; set; }
    [ObservableProperty] public partial string AdmisionDignatarioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AdmisionDescripcionEvidencia { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionPoliticaRetencion? AdmisionPoliticaRetencionSeleccionada { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital;
    [ObservableProperty] public partial string AdmisionPoliticaRetencionId { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
    [ObservableProperty] public partial string NombreArchivoSolicitudAdmision { get; private set; } = string.Empty;
    [ObservableProperty] public partial string NombreArchivoEvidenciaAdmision { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ResumenSocioAdmitido { get; private set; } = string.Empty;

    // --- Baja ---
    [ObservableProperty] public partial string TipoIdentificacionBajaBusqueda { get; set; } = ConsultasRapidasCanal.TiposIdentificacionBusqueda[0];
    [ObservableProperty] public partial string IdentificacionBajaBusqueda { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioBaja), nameof(ResumenSocioLiquidacion))]
    public partial SocioRapidoEncontrado? SocioBajaEncontrado { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioBaja))]
    public partial string BajaSocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial Opcion? BajaCausa { get; set; }
    [ObservableProperty] public partial string BajaFechaSolicitud { get; set; } = DateOnly.FromDateTime(canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    [ObservableProperty] public partial string BajaMotivoSalida { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? BajaResolucionSeleccionada { get; set; }
    [ObservableProperty] public partial string BajaResolucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionPoliticaRetencion? BajaPoliticaRetencionSeleccionada { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital;
    [ObservableProperty] public partial string BajaPoliticaRetencionId { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
    [ObservableProperty] public partial string NombreArchivoRespaldoBaja { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ResumenBajaSocio { get; private set; } = string.Empty;

    // --- Liquidación y pago ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioLiquidacion))]
    public partial string LiquidacionSocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string PlazoDiasEstatutoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string FirmaCompensacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenLiquidacion { get; private set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenLiquidacionAPagar))]
    public partial string PagoLiquidacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial Opcion? PagoMedio { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPagoTurno))]
    public partial string PagoTurnoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoDocumentoSoporte { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPagoAprobacion))]
    public partial string PagoSolicitudAprobacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? PagoAprobadoPorSeleccionado { get; set; }
    [ObservableProperty] public partial string PagoAprobadoPor { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoBeneficiarioFinal { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoOrigenFondos { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoDestinoFondos { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoFormaLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoArchivoLicitudId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenPagoLiquidacion { get; private set; } = string.Empty;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.RegistrarPersona),
            sesion.TieneCapacidad(CatalogoPermisos.AdmitirSocio),
            sesion.TieneCapacidad(CatalogoPermisos.DarDeBajaSocio),
            sesion.TieneCapacidad(CatalogoPermisos.LiquidarHaberesCalcular),
            sesion.TieneCapacidad(CatalogoPermisos.LiquidarHaberesPagar));
    }

    internal void EstablecerAutorizacion(
        bool puedePersona,
        bool puedeAdmitir,
        bool puedeDarBaja,
        bool puedeLiquidar,
        bool puedePagarLiquidacion)
    {
        PuedeGestionarPersona = puedePersona;
        PuedeAdmitirSocio = puedeAdmitir;
        PuedeDarDeBajaSocio = puedeDarBaja;
        PuedeLiquidarHaberes = puedeLiquidar;
        PuedePagarLiquidacion = puedePagarLiquidacion;
        IndicePestana = puedePersona ? 0 : puedeAdmitir ? 1 : puedeDarBaja ? 2 : 3;
    }

    internal void ConectarSelectoresCicloSocio(
        Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> solicitudAdmision,
        Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> evidenciaAdmision,
        Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> respaldoBaja)
    {
        _seleccionarSolicitudAdmision = solicitudAdmision;
        _seleccionarEvidenciaAdmision = evidenciaAdmision;
        _seleccionarRespaldoBaja = respaldoBaja;
    }

    private string? _socioDeUltimaLiquidacion;

    private string? SocioOperativoParaFicha => Persona is null ? Canal.Operativo.UltimoSocioId : Persona.SocioId;

    private string? LiquidacionOperativaParaFicha =>
        Persona is null || string.Equals(_socioDeUltimaLiquidacion, Persona.SocioId, StringComparison.Ordinal)
            ? Canal.Operativo.UltimaLiquidacionId
            : null;

    public string ResumenPersonaAdmision => PersonaAdmisionEncontrada is { } p
        ? $"{p.NombreCompleto} · ID {p.Identificacion}"
        : Persona is { PersonaId.Length: > 0 } ficha
            ? $"{NombrePersona} · ID {ficha.Identificacion}"
            : !string.IsNullOrWhiteSpace(AdmisionPersonaId)
                ? "Persona vinculada desde la ficha."
                : "Busque por cédula o RUC en el padrón o en esta tarjeta.";

    public string ResumenSocioBaja => SocioBajaEncontrado is { EsSocio: true } s
        ? $"{s.NombreCompleto} · ID {s.Identificacion}"
        : !string.IsNullOrWhiteSpace(BajaSocioId) || !string.IsNullOrWhiteSpace(SocioOperativoParaFicha)
            ? "Socio vinculado desde la sesión."
            : "Busque al socio por cédula o admítalo en la pestaña anterior.";

    public string ResumenSocioLiquidacion => SocioBajaEncontrado is { EsSocio: true } s
        ? $"{s.NombreCompleto} · ID {s.Identificacion}"
        : !string.IsNullOrWhiteSpace(LiquidacionSocioId) || !string.IsNullOrWhiteSpace(SocioOperativoParaFicha)
            ? "Socio dado de baja vinculado desde la sesión."
            : "Registre la baja en la pestaña anterior o busque al socio.";

    public string ResumenLiquidacionAPagar => !string.IsNullOrWhiteSpace(PagoLiquidacionId) || !string.IsNullOrWhiteSpace(LiquidacionOperativaParaFicha)
        ? "Liquidación calculada lista para pago."
        : "Calcule primero la liquidación en la tarjeta superior.";

    public string ResumenPagoTurno => !string.IsNullOrWhiteSpace(PagoTurnoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Si el pago es en efectivo, se utilizará el turno abierto de su usuario.";

    public string ResumenPagoAprobacion => string.IsNullOrWhiteSpace(PagoSolicitudAprobacionId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada desde la sesión.";

    partial void OnAdmisionVinculoSeleccionadoChanged(OpcionVinculoComunCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.VinculoId) || string.IsNullOrWhiteSpace(AdmisionVinculoId)))
        {
            AdmisionVinculoId = value.VinculoId;
        }
    }

    partial void OnAdmisionPoliticaRetencionSeleccionadaChanged(OpcionPoliticaRetencion? value)
    {
        if (value is not null)
        {
            AdmisionPoliticaRetencionId = value.PoliticaId;
        }
    }

    partial void OnAdmisionResolucionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value) =>
        AdmisionResolucionId = value?.ResolucionId ?? string.Empty;

    partial void OnAdmisionDignatarioSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        AdmisionDignatarioId = value?.UsuarioId ?? string.Empty;

    partial void OnBajaResolucionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value) =>
        BajaResolucionId = value?.ResolucionId ?? string.Empty;

    partial void OnBajaPoliticaRetencionSeleccionadaChanged(OpcionPoliticaRetencion? value)
    {
        if (value is not null)
        {
            BajaPoliticaRetencionId = value.PoliticaId;
        }
    }

    partial void OnPagoAprobadoPorSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        PagoAprobadoPor = value?.UsuarioId ?? string.Empty;

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        await ConsultarPadronAsync(ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        var plazo = Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15));
        var (parroquias, _) = await ConsultasRapidasCanal.ListarParroquiasAsync(Canal, plazo, ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        ParroquiasDisponibles.Clear();
        foreach (var p in parroquias)
        {
            ParroquiasDisponibles.Add(p);
        }

        if (AltaPersona is { } alta)
        {
            ParroquiaAltaSeleccionada = !string.IsNullOrWhiteSpace(alta.Direccion.ParroquiaId)
                ? ParroquiasDisponibles.FirstOrDefault(p => string.Equals(p.ParroquiaId, alta.Direccion.ParroquiaId, StringComparison.OrdinalIgnoreCase))
                : ParroquiasDisponibles.FirstOrDefault();
        }

        var (vinculos, _) = await ConsultasRapidasCanal.ListarVinculosComunesAsync(Canal, plazo, ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }
        VinculosComunesDisponibles.Clear();
        VinculosComunesDisponibles.Add(new OpcionVinculoComunCatalogo(string.Empty, "Seleccione el vínculo común"));
        foreach (var v in vinculos)
        {
            VinculosComunesDisponibles.Add(v);
        }

        if (string.IsNullOrWhiteSpace(AdmisionVinculoId))
        {
            AdmisionVinculoSeleccionado = VinculosComunesDisponibles.Count > 1
                ? VinculosComunesDisponibles[1]
                : VinculosComunesDisponibles[0];
        }

        var (_, resoluciones, _) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, plazo, ct);
        ResolucionesDisponibles.Clear();
        ResolucionesDisponibles.Add(new OpcionResolucionOrganoCatalogo(string.Empty, "Sin resolución vinculada"));
        foreach (var r in resoluciones)
        {
            ResolucionesDisponibles.Add(r);
        }

        if (string.IsNullOrWhiteSpace(AdmisionResolucionId))
        {
            AdmisionResolucionSeleccionada = ResolucionesDisponibles[0];
        }

        if (string.IsNullOrWhiteSpace(BajaResolucionId))
        {
            BajaResolucionSeleccionada = ResolucionesDisponibles[0];
        }

        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, plazo, ct);
        UsuariosDisponibles.Clear();
        UsuariosDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin selección"));
        foreach (var u in usuarios)
        {
            UsuariosDisponibles.Add(u);
        }

        if (string.IsNullOrWhiteSpace(AdmisionDignatarioId))
        {
            AdmisionDignatarioSeleccionado = UsuariosDisponibles[0];
        }

        if (string.IsNullOrWhiteSpace(PagoAprobadoPor))
        {
            PagoAprobadoPorSeleccionado = UsuariosDisponibles[0];
        }
    }

    [RelayCommand]
    private async Task BuscarPersonaAdmisionAsync(CancellationToken ct)
    {
        var entrada = IdentificacionAdmisionBusqueda.Trim();
        var tipo = TipoIdentificacionAdmisionBusqueda == "Cédula" && entrada.Length == 13 && entrada.All(char.IsDigit)
            ? "RUC"
            : TipoIdentificacionAdmisionBusqueda;
        var (persona, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal, tipo, entrada, Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), ct);
        PersonaAdmisionEncontrada = persona;
        if (persona is null)
        {
            PublicarAviso(TipoNotificacion.Error, aviso ?? "No se encontró la persona.");
            return;
        }

        AdmisionPersonaId = persona.PersonaId;
    }

    [RelayCommand]
    private async Task BuscarSocioBajaAsync(CancellationToken ct)
    {
        var entrada = IdentificacionBajaBusqueda.Trim();
        var tipo = TipoIdentificacionBajaBusqueda == "Cédula" && entrada.Length == 13 && entrada.All(char.IsDigit)
            ? "RUC"
            : TipoIdentificacionBajaBusqueda;
        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal, tipo, entrada, Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), ct);
        SocioBajaEncontrado = socio;
        if (socio is null)
        {
            PublicarAviso(TipoNotificacion.Error, aviso ?? "No se encontró el socio.");
            return;
        }

        if (!socio.EsSocio)
        {
            PublicarAviso(TipoNotificacion.Advertencia, "La persona encontrada no cuenta con registro de socio.");
            return;
        }

        BajaSocioId = socio.SocioId!;
        LiquidacionSocioId = socio.SocioId!;
        Canal.Operativo.UltimoSocioId = socio.SocioId!;
    }

    partial void OnPersonaChanged(PersonaResumen? value)
    {
        if (value is { PersonaId.Length: > 0 })
        {
            AdmisionPersonaId = value.PersonaId;
        }
    }

    [RelayCommand]
    private Task ElegirSolicitudAdmisionAsync(CancellationToken ct) =>
        ElegirArchivoDigitalProtegidoAsync(
            _seleccionarSolicitudAdmision,
            LimiteArchivoD3Bytes,
            archivo =>
            {
                _archivoSolicitudAdmision = archivo;
                NombreArchivoSolicitudAdmision = archivo.Nombre;
            },
            "No se pudo leer el archivo seleccionado.",
            ct);

    [RelayCommand]
    private Task ElegirEvidenciaAdmisionAsync(CancellationToken ct) =>
        ElegirArchivoDigitalProtegidoAsync(
            _seleccionarEvidenciaAdmision,
            LimiteArchivoD3Bytes,
            archivo =>
            {
                _archivoEvidenciaAdmision = archivo;
                NombreArchivoEvidenciaAdmision = archivo.Nombre;
            },
            "No se pudo leer el archivo seleccionado.",
            ct);

    [RelayCommand]
    private Task ElegirRespaldoBajaAsync(CancellationToken ct) =>
        ElegirArchivoDigitalProtegidoAsync(
            _seleccionarRespaldoBaja,
            LimiteArchivoD3Bytes,
            archivo =>
            {
                _archivoRespaldoBaja = archivo;
                NombreArchivoRespaldoBaja = archivo.Nombre;
            },
            "No se pudo leer el archivo seleccionado.",
            ct);

    internal Task CargarSolicitudAdmisionAsync(string nombre, Stream flujo, CancellationToken ct) =>
        CargarArchivoDigitalProtegidoAsync(
            nombre,
            flujo,
            LimiteArchivoD3Bytes,
            archivo =>
            {
                _archivoSolicitudAdmision = archivo;
                NombreArchivoSolicitudAdmision = archivo.Nombre;
            },
            "No se pudo leer el archivo seleccionado.",
            ct);

    internal Task CargarEvidenciaAdmisionAsync(string nombre, Stream flujo, CancellationToken ct) =>
        CargarArchivoDigitalProtegidoAsync(
            nombre,
            flujo,
            LimiteArchivoD3Bytes,
            archivo =>
            {
                _archivoEvidenciaAdmision = archivo;
                NombreArchivoEvidenciaAdmision = archivo.Nombre;
            },
            "No se pudo leer el archivo seleccionado.",
            ct);

    internal Task CargarRespaldoBajaAsync(string nombre, Stream flujo, CancellationToken ct) =>
        CargarArchivoDigitalProtegidoAsync(
            nombre,
            flujo,
            LimiteArchivoD3Bytes,
            archivo =>
            {
                _archivoRespaldoBaja = archivo;
                NombreArchivoRespaldoBaja = archivo.Nombre;
            },
            "No se pudo leer el archivo seleccionado.",
            ct);

    [RelayCommand]
    private Task AdmitirSocioAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeAdmitirSocio)
        {
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseUuid(AdmisionPersonaId, out var personaId)
            || !FormatosOperativos.TryParseUuid(AdmisionVinculoId, out var vinculoId)
            || !FormatosOperativos.TryParseUuid(AdmisionPoliticaRetencionId, out var politicaId)
            || !FormatosOperativos.TryParseUuidOpcional(AdmisionResolucionId, out var resolucionId)
            || !FormatosOperativos.TryParseUuidOpcional(AdmisionDignatarioId, out var dignatarioId)
            || !DateOnly.TryParseExact(AdmisionFechaSolicitud.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaSol))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique los identificadores de persona, vínculo, política y la fecha DD/MM/AAAA de solicitud.");
            return Task.CompletedTask;
        }

        if (_archivoSolicitudAdmision is not { } archivoSol)
        {
            PublicarAviso(TipoNotificacion.Error, "Adjunte la solicitud firmada de admisión antes de registrar.");
            return Task.CompletedTask;
        }

        if (_archivoEvidenciaAdmision is not { } archivoEv)
        {
            PublicarAviso(TipoNotificacion.Error, "Adjunte la evidencia del vínculo común antes de registrar.");
            return Task.CompletedTask;
        }

        var solicitud = new AdmitirSocioSolicitud
        {
            PersonaId = personaId.ToString("D"),
            VinculoId = vinculoId.ToString("D"),
            ResolucionId = resolucionId,
            CertificadoPorDignatarioId = dignatarioId,
            DescripcionEvidencia = AdmisionDescripcionEvidencia.Trim(),
            FechaSolicitud = fechaSol.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            EsFundador = AdmisionEsFundador,
            Solicitud = FormatosOperativos.CrearArchivoRespaldo(
                archivoSol, "FORMULARIO", "INTERNA", politicaId.ToString("D")),
            Evidencia = FormatosOperativos.CrearArchivoRespaldo(
                archivoEv, "EVIDENCIA", "INTERNA", politicaId.ToString("D")),
        };

        return EjecutarEscrituraAsync(
            "D3.AdmitirSocio",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .AdmitirSocioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Socio is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo admitir al socio." },
            r =>
            {
                var socio = r.Socio!;
                Canal.Operativo.UltimoSocioId = socio.SocioId;
                BajaSocioId = socio.SocioId;
                LiquidacionSocioId = socio.SocioId;
                var avisoCumplimiento = string.IsNullOrWhiteSpace(r.AvisoOficialCumplimiento)
                    ? string.Empty
                    : $" · {r.AvisoOficialCumplimiento}";
                ResumenSocioAdmitido = $"Socio {socio.NumeroSocio} ({socio.Estado}) · ID {socio.SocioId}{avisoCumplimiento}";
                PublicarAviso(TipoNotificacion.Exito, $"Socio admitido: {socio.NumeroSocio} ({socio.Estado}).");
            },
            ct);
    }

    [RelayCommand]
    private Task DarDeBajaSocioAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeDarDeBajaSocio)
        {
            return Task.CompletedTask;
        }

        var socioTexto = string.IsNullOrWhiteSpace(BajaSocioId) ? SocioOperativoParaFicha : BajaSocioId;
        if (!FormatosOperativos.TryParseUuid(socioTexto, out var socioId)
            || BajaCausa is not { } causa
            || !DateOnly.TryParseExact(BajaFechaSolicitud.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaSol)
            || string.IsNullOrWhiteSpace(BajaMotivoSalida)
            || !FormatosOperativos.TryParseUuidOpcional(BajaResolucionId, out var resolucionId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador del socio, causa, fecha DD/MM/AAAA y motivo de salida.");
            return Task.CompletedTask;
        }

        var solicitud = new DarDeBajaSocioSolicitud
        {
            SocioId = socioId.ToString("D"),
            Causa = causa.Codigo,
            FechaSolicitud = fechaSol.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            MotivoSalida = BajaMotivoSalida.Trim(),
            ResolucionId = resolucionId,
        };

        if (_archivoRespaldoBaja is { } archivoRespaldo)
        {
            if (!FormatosOperativos.TryParseUuid(BajaPoliticaRetencionId, out var politicaBajaId))
            {
                PublicarAviso(TipoNotificacion.Error, "Indique el identificador de la política de retención del respaldo.");
                return Task.CompletedTask;
            }

            solicitud.DocumentoRespaldo = FormatosOperativos.CrearArchivoRespaldo(
                archivoRespaldo, "FORMULARIO", "CONFIDENCIAL", politicaBajaId.ToString("D"));
        }
        else if (causa.Codigo is "RETIRO" or "FALLECIMIENTO")
        {
            PublicarAviso(TipoNotificacion.Error, "Adjunte el documento de respaldo obligatorio para registrar la baja.");
            return Task.CompletedTask;
        }

        return EjecutarEscrituraAsync(
            "D3.DarDeBajaSocio",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .DarDeBajaSocioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Baja is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo dar de baja al socio." },
            r =>
            {
                var b = r.Baja!;
                Canal.Operativo.UltimoSocioId = b.SocioId;
                LiquidacionSocioId = b.SocioId;
                var alertas = string.Join(" · ",
                    new[] { b.AvisoGarante, b.MensajeAlertaMinimoSocios }.Where(static s => !string.IsNullOrWhiteSpace(s)));
                ResumenBajaSocio = $"Estado: {b.EstadoAnterior} -> {b.EstadoNuevo} · Liquidación pendiente: {(b.LiquidacionPendiente ? "Sí" : "No")}"
                    + (alertas.Length > 0 ? $" · {alertas}" : string.Empty);
                PublicarAviso(TipoNotificacion.Exito, $"Baja registrada ({b.EstadoNuevo}) para socio {b.NumeroSocio}.");
            },
            ct);
    }

    [RelayCommand]
    private Task LiquidarHaberesAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeLiquidarHaberes)
        {
            return Task.CompletedTask;
        }

        var socioTexto = string.IsNullOrWhiteSpace(LiquidacionSocioId) ? SocioOperativoParaFicha : LiquidacionSocioId;
        if (!FormatosOperativos.TryParseUuid(socioTexto, out var socioId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del socio para liquidar haberes.");
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(FirmaCompensacionId, out var firmaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique el identificador de la firma de compensación.");
            return Task.CompletedTask;
        }

        var solicitud = new LiquidarHaberesSolicitud
        {
            SocioId = socioId.ToString("D"),
            AdmiteFirmaCompensacion = true,
            SolicitudCompensacionId = firmaId,
        };
        if (!string.IsNullOrWhiteSpace(PlazoDiasEstatutoTexto))
        {
            if (!int.TryParse(PlazoDiasEstatutoTexto.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var plazo) || plazo <= 0)
            {
                PublicarAviso(TipoNotificacion.Error, "El plazo estatutario en días debe ser un entero positivo.");
                return Task.CompletedTask;
            }

            solicitud.PlazoDiasEstatuto = plazo;
        }

        return EjecutarEscrituraAsync(
            "D3.LiquidarHaberes",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .LiquidarHaberesAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Liquidacion is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo calcular la liquidación de haberes." },
            r =>
            {
                var l = r.Liquidacion!;
                PagoSolicitudAprobacionId = PagoAprobadoPor = ResumenPagoLiquidacion = string.Empty;
                if (!string.IsNullOrEmpty(l.SolicitudCompensacionPendienteId))
                {
                    PagoLiquidacionId = string.Empty;
                    _socioDeUltimaLiquidacion = Canal.Operativo.UltimaLiquidacionId = null;
                    FirmaCompensacionId = l.SolicitudCompensacionPendienteId;
                    Canal.Operativo.UltimaSolicitudAprobacionId = FirmaCompensacionId;
                    ResumenLiquidacion = $"Compensación de {FormatosOperativos.FormatearDolares(l.DeudasCompensadasCentavos)} pendiente de firma. "
                        + $"Solicitud {FirmaCompensacionId}. Después de la aprobación, vuelva a calcular la liquidación.";
                    PublicarAviso(TipoNotificacion.Advertencia, "El supervisor debe aprobar la compensación antes de liquidar.");
                    return;
                }

                FirmaCompensacionId = string.Empty;
                _socioDeUltimaLiquidacion = solicitud.SocioId;
                Canal.Operativo.UltimaLiquidacionId = l.LiquidacionId;
                PagoLiquidacionId = l.LiquidacionId;
                ResumenLiquidacion = $"Liquidación {l.LiquidacionId} ({l.Estado}) · Bruto {FormatosOperativos.FormatearDolares(l.HaberesBrutosCentavos)} · "
                    + $"Compensado {FormatosOperativos.FormatearDolares(l.DeudasCompensadasCentavos)} · "
                    + $"Neto {FormatosOperativos.FormatearDolares(l.ValorNetoCentavos)} · Vence {FechaVisible.Formatear(l.FechaLimite)}";
                PublicarAviso(TipoNotificacion.Exito, $"Liquidación calculada: neto {FormatosOperativos.FormatearDolares(l.ValorNetoCentavos)}.");
            },
            ct);
    }

    [RelayCommand]
    private Task PagarLiquidacionAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedePagarLiquidacion)
        {
            return Task.CompletedTask;
        }

        var liqTexto = string.IsNullOrWhiteSpace(PagoLiquidacionId) ? LiquidacionOperativaParaFicha : PagoLiquidacionId;
        var turnoTexto = string.IsNullOrWhiteSpace(PagoTurnoId) ? Canal.Operativo.TurnoActivoId : PagoTurnoId;
        if (!FormatosOperativos.TryParseUuid(liqTexto, out var liquidacionId)
            || PagoMedio is not { } medio
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(PagoSolicitudAprobacionId, out var solicitudAprobacionId)
            || !FormatosOperativos.TryParseUuidOpcional(PagoAprobadoPor, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique el identificador de liquidación, medio de pago y identificadores opcionales.");
            return Task.CompletedTask;
        }

        var solicitud = new PagarLiquidacionHaberesSolicitud
        {
            LiquidacionId = liquidacionId.ToString("D"),
            MedioPago = medio.Codigo,
            TurnoId = turnoId,
            DocumentoSoporte = PagoDocumentoSoporte.Trim(),
            SolicitudAprobacionId = solicitudAprobacionId,
            AprobadoPor = aprobadoPor,
        };
        if (!string.IsNullOrWhiteSpace(PagoBeneficiarioFinal) || !string.IsNullOrWhiteSpace(PagoOrigenFondos))
        {
            if (!FormatosOperativos.TryParseUuidOpcional(PagoArchivoLicitudId, out var archivoLicitudId))
            {
                PublicarAviso(TipoNotificacion.Error, "El identificador del archivo de licitud debe ser un identificador válido.");
                return Task.CompletedTask;
            }

            solicitud.FormularioLicitud = new FormularioLicitudLiquidacionEntrada
            {
                BeneficiarioFinal = PagoBeneficiarioFinal.Trim(),
                OrigenFondos = PagoOrigenFondos.Trim(),
                DestinoFondos = PagoDestinoFondos.Trim(),
                Forma = PagoFormaLicitud.Trim(),
                ArchivoId = archivoLicitudId,
            };
        }

        return EjecutarEscrituraAsync(
            "D3.PagarLiquidacionHaberes",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .PagarLiquidacionHaberesAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Pago is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo pagar la liquidación." },
            r =>
            {
                var p = r.Pago!;
                if (p.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = p.SolicitudAprobacionId;
                    PagoSolicitudAprobacionId = p.SolicitudAprobacionId;
                    ResumenPagoLiquidacion = $"Pendiente de doble firma · Solicitud {p.SolicitudAprobacionId}";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Pago requiere autorización de supervisor (solicitud {p.SolicitudAprobacionId}).");
                    return;
                }

                ResumenPagoLiquidacion = $"Comprobante {p.Comprobante} · Asiento {p.NumeroAsiento} · Neto {FormatosOperativos.FormatearDolares(p.ValorNetoPagadoCentavos)} · Cuenta {p.EstadoCuenta}";
                PublicarAviso(TipoNotificacion.Exito, $"Liquidación pagada · Comprobante {p.Comprobante}.");
            },
            ct);
    }

    private void LimpiarCicloSocio()
    {
        _archivoSolicitudAdmision = null;
        _archivoEvidenciaAdmision = null;
        _archivoRespaldoBaja = null;
        NombreArchivoSolicitudAdmision = NombreArchivoEvidenciaAdmision = NombreArchivoRespaldoBaja = string.Empty;
        TipoIdentificacionAdmisionBusqueda = ConsultasRapidasCanal.TiposIdentificacionBusqueda[0];
        IdentificacionAdmisionBusqueda = AdmisionPersonaId = AdmisionVinculoId = AdmisionResolucionId = AdmisionDignatarioId =
            AdmisionDescripcionEvidencia = ResumenSocioAdmitido = string.Empty;
        PersonaAdmisionEncontrada = null;
        AdmisionVinculoSeleccionado = VinculosComunesDisponibles.FirstOrDefault();
        AdmisionResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        AdmisionDignatarioSeleccionado = UsuariosDisponibles.FirstOrDefault();
        AdmisionPoliticaRetencionSeleccionada = CatalogoPoliticasRetencion.PorDefectoDigital;
        AdmisionPoliticaRetencionId = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
        AdmisionEsFundador = false;
        AdmisionFechaSolicitud = DateOnly.FromDateTime(Canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        TipoIdentificacionBajaBusqueda = ConsultasRapidasCanal.TiposIdentificacionBusqueda[0];
        IdentificacionBajaBusqueda = BajaSocioId = BajaMotivoSalida = BajaResolucionId = ResumenBajaSocio = string.Empty;
        SocioBajaEncontrado = null;
        BajaResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        BajaPoliticaRetencionSeleccionada = CatalogoPoliticasRetencion.PorDefectoDigital;
        BajaPoliticaRetencionId = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
        BajaCausa = null;
        BajaFechaSolicitud = DateOnly.FromDateTime(Canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        LiquidacionSocioId = PlazoDiasEstatutoTexto = FirmaCompensacionId = ResumenLiquidacion = string.Empty;
        PagoLiquidacionId = PagoTurnoId = PagoDocumentoSoporte = PagoSolicitudAprobacionId = PagoAprobadoPor =
            PagoBeneficiarioFinal = PagoOrigenFondos = PagoDestinoFondos = PagoFormaLicitud = PagoArchivoLicitudId =
            ResumenPagoLiquidacion = string.Empty;
        PagoAprobadoPorSeleccionado = UsuariosDisponibles.FirstOrDefault();
        PagoMedio = null;
    }
}
