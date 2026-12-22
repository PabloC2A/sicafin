using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaAdmisionSocioViewModel(CanalServicio canal) : PantallaPersonaBaseViewModel(canal)
{
    public override string Titulo => "Admisión de socio";
    public override IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.AdmitirSocio];
    internal override DestinoSocios Destino => DestinoSocios.Admision;

    private const long LimiteArchivoD3Bytes = 10 * 1024 * 1024;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionarSolicitudAdmision;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionarEvidenciaAdmision;
    private ArchivoDigitalCargado? _archivoSolicitudAdmision;
    private ArchivoDigitalCargado? _archivoEvidenciaAdmision;
    public IReadOnlyList<OpcionPoliticaRetencion> PoliticasRetencion { get; } = CatalogoPoliticasRetencion.Predeterminadas;
    public ObservableCollection<OpcionVinculoComunCatalogo> VinculosComunesDisponibles { get; } =
        [new OpcionVinculoComunCatalogo(string.Empty, "Seleccione el vínculo común")];

    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } =
        [new OpcionResolucionOrganoCatalogo(string.Empty, "Sin resolución vinculada")];

    public ObservableCollection<OpcionUsuarioCatalogo> UsuariosDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin selección")];
    private OpcionBusquedaSocio? _opcionAdmision;

    public bool PuedeAdmitirSocio { get; private set; } = true;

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

    public string ResumenPersonaAdmision => PersonaAdmisionEncontrada is { } persona
        ? $"{persona.NombreCompleto} · {persona.Identificacion}"
        : string.Empty;

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        PuedeAdmitirSocio = sesion.TieneCapacidad(CatalogoPermisos.AdmitirSocio);
    }

    protected override Task SeleccionarSocioAsync(OpcionBusquedaSocio opcion)
    {
        if (PuedeEditar && PuedeAdmitirSocio)
        {
            if (AdmisionPersonaId != opcion.PersonaId)
            {
                LimpiarFormulario();
            }

            _opcionAdmision = opcion;
            AdmisionPersonaId = opcion.PersonaId;
            PersonaAdmisionEncontrada = new SocioRapidoEncontrado(opcion.PersonaId, opcion.NombreCompleto,
                opcion.Identificacion, string.Empty, opcion.SocioId, opcion.NumeroSocio, opcion.Estado);
            MostrarDocumentoConfirmado(opcion.Identificacion);
        }

        return Task.CompletedTask;
    }

    protected override void InvalidarSeleccionPorEdicion()
    {
        if (AdmisionPersonaId.Length != 0)
        {
            LimpiarFormulario(limpiarBusqueda: false);
        }
    }

    internal void ConectarSelectores(
        Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? solicitud,
        Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? evidencia)
    {
        _seleccionarSolicitudAdmision = solicitud;
        _seleccionarEvidenciaAdmision = evidencia;
    }

    internal void DesconectarSelectores(
        Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> solicitud)
    {
        if (ReferenceEquals(_seleccionarSolicitudAdmision, solicitud))
        {
            _seleccionarSolicitudAdmision = null;
            _seleccionarEvidenciaAdmision = null;
        }
    }

    protected override void AlLiberar()
    {
        base.AlLiberar();
        _seleccionarSolicitudAdmision = null;
        _seleccionarEvidenciaAdmision = null;
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var plazo = Plazo();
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
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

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

        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, plazo, ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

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

    }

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
                Canal.Operativo.SocioAdmitidoReciente = _opcionAdmision is { } opcion
                    && string.Equals(opcion.PersonaId, solicitud.PersonaId, StringComparison.OrdinalIgnoreCase)
                    ? opcion with { SocioId = socio.SocioId, NumeroSocio = socio.NumeroSocio, Estado = socio.Estado }
                    : null;
                var avisoCumplimiento = string.IsNullOrWhiteSpace(r.AvisoOficialCumplimiento)
                    ? string.Empty
                    : $" · {r.AvisoOficialCumplimiento}";
                ResumenSocioAdmitido = $"Socio {socio.NumeroSocio} ({socio.Estado}) · ID {socio.SocioId}{avisoCumplimiento}";
                PublicarAviso(TipoNotificacion.Exito, $"Socio admitido: {socio.NumeroSocio} ({socio.Estado}).");
            },
            ct);
    }

    protected override void LimpiarFormulario() => LimpiarFormulario(limpiarBusqueda: true);

    private void LimpiarFormulario(bool limpiarBusqueda)
    {
        if (limpiarBusqueda)
        {
            Buscador.Texto = string.Empty;
        }

        _opcionAdmision = null;
        _archivoSolicitudAdmision = null;
        _archivoEvidenciaAdmision = null;
        NombreArchivoSolicitudAdmision = NombreArchivoEvidenciaAdmision = string.Empty;
        AdmisionPersonaId = AdmisionVinculoId = AdmisionResolucionId = AdmisionDignatarioId =
            AdmisionDescripcionEvidencia = ResumenSocioAdmitido = string.Empty;
        PersonaAdmisionEncontrada = null;
        AdmisionVinculoSeleccionado = VinculosComunesDisponibles.FirstOrDefault(v => v.VinculoId.Length > 0) ?? VinculosComunesDisponibles.FirstOrDefault();
        AdmisionVinculoId = AdmisionVinculoSeleccionado?.VinculoId ?? string.Empty;
        AdmisionResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        AdmisionDignatarioSeleccionado = UsuariosDisponibles.FirstOrDefault();
        AdmisionPoliticaRetencionSeleccionada = CatalogoPoliticasRetencion.PorDefectoDigital;
        AdmisionPoliticaRetencionId = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
        AdmisionEsFundador = false;
        AdmisionFechaSolicitud = DateOnly.FromDateTime(Canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
