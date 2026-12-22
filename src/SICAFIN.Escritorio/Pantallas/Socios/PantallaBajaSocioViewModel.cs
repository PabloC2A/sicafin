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

public sealed partial class PantallaBajaSocioViewModel(CanalServicio canal) : PantallaPersonaBaseViewModel(canal)
{
    public override string Titulo => "Baja de socio";
    public override IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.DarDeBajaSocio];
    internal override DestinoSocios Destino => DestinoSocios.Baja;

    private const long LimiteArchivoD3Bytes = 10 * 1024 * 1024;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionarRespaldoBaja;
    private ArchivoDigitalCargado? _archivoRespaldoBaja;

    public IReadOnlyList<Opcion> CausasBaja { get; } =
    [
        new("RETIRO", "Retiro voluntario"),
        new("EXCLUSION", "Exclusión por resolución"),
        new("PERDIDA_DE_VINCULO", "Pérdida de vínculo"),
        new("FALLECIMIENTO", "Fallecimiento"),
    ];

    public IReadOnlyList<OpcionPoliticaRetencion> PoliticasRetencion { get; } = CatalogoPoliticasRetencion.Predeterminadas;
    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } =
        [new OpcionResolucionOrganoCatalogo(string.Empty, "Sin resolución vinculada")];
    public bool PuedeDarDeBajaSocio { get; private set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioBaja))]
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

    public string ResumenSocioBaja => SocioBajaEncontrado is { } socio
        ? $"{socio.NombreCompleto} · {socio.Identificacion}"
        : "Seleccione un socio activo.";

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        PuedeDarDeBajaSocio = sesion.TieneCapacidad(CatalogoPermisos.DarDeBajaSocio);
    }

    protected override Task SeleccionarSocioAsync(OpcionBusquedaSocio opcion)
    {
        if (!PuedeEditar || !PuedeDarDeBajaSocio)
        {
            return Task.CompletedTask;
        }

        LimpiarFormulario();
        if (opcion.SocioId.Length == 0 || opcion.Estado != "ACTIVO")
        {
            PublicarAviso(TipoNotificacion.Advertencia, "Seleccione un socio activo para registrar la baja.");
            return Task.CompletedTask;
        }

        BajaSocioId = opcion.SocioId;
        SocioBajaEncontrado = new SocioRapidoEncontrado(opcion.PersonaId, opcion.NombreCompleto,
            opcion.Identificacion, string.Empty, opcion.SocioId, opcion.NumeroSocio, opcion.Estado);
        Buscador.Texto = opcion.Identificacion;
        return Task.CompletedTask;
    }

    internal async Task AbrirBajaContextualAsync(OpcionBusquedaSocio socio)
    {
        await SeleccionarSocioAsync(socio);
        if (!PuedeEditar || !PuedeDarDeBajaSocio || SocioBajaEncontrado is null
            || string.IsNullOrEmpty(BajaSocioId) || BajaSocioId != socio.SocioId)
        {
            return;
        }

        AbrirDrawerFlotante(this);
        NotificarApertura();
    }

    internal void ConectarSelector(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> respaldo) =>
        _seleccionarRespaldoBaja = respaldo;

    internal void DesconectarSelector(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> respaldo)
    {
        if (ReferenceEquals(_seleccionarRespaldoBaja, respaldo))
        {
            _seleccionarRespaldoBaja = null;
        }
    }

    protected override void AlLiberar()
    {
        base.AlLiberar();
        _seleccionarRespaldoBaja = null;
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (BajaSocioId.Length == 0 && Canal.Operativo.SocioAdmitidoReciente is { } reciente)
        {
            await SeleccionarSocioAsync(reciente);
        }

        var version = VersionSesion;
        var plazo = Plazo();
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

        if (string.IsNullOrWhiteSpace(BajaResolucionId))
        {
            BajaResolucionSeleccionada = ResolucionesDisponibles[0];
        }
    }

    partial void OnBajaResolucionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value) =>
        BajaResolucionId = value?.ResolucionId ?? string.Empty;

    partial void OnBajaPoliticaRetencionSeleccionadaChanged(OpcionPoliticaRetencion? value)
    {
        if (value is not null)
        {
            BajaPoliticaRetencionId = value.PoliticaId;
        }
    }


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
    private Task DarDeBajaSocioAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeDarDeBajaSocio)
        {
            return Task.CompletedTask;
        }

        var socioTexto = BajaSocioId;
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
                Canal.Operativo.SocioConBajaRecienteId = b.SocioId;
                if (Canal.Operativo.SocioAdmitidoReciente?.SocioId == b.SocioId)
                {
                    Canal.Operativo.SocioAdmitidoReciente = null;
                }
                var alertas = string.Join(" · ",
                    new[] { b.AvisoGarante, b.MensajeAlertaMinimoSocios }.Where(static s => !string.IsNullOrWhiteSpace(s)));
                ResumenBajaSocio = $"Estado: {b.EstadoAnterior} -> {b.EstadoNuevo} · Liquidación pendiente: {(b.LiquidacionPendiente ? "Sí" : "No")}"
                    + (alertas.Length > 0 ? $" · {alertas}" : string.Empty);
                PublicarAviso(TipoNotificacion.Exito, $"Baja registrada ({b.EstadoNuevo}) para socio {b.NumeroSocio}.");
            },
            ct);
    }

    protected override void LimpiarFormulario()
    {
        Buscador.Texto = string.Empty;
        _archivoRespaldoBaja = null;
        NombreArchivoRespaldoBaja = string.Empty;
        BajaSocioId = BajaMotivoSalida = BajaResolucionId = ResumenBajaSocio = string.Empty;
        SocioBajaEncontrado = null;
        BajaResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        BajaPoliticaRetencionSeleccionada = CatalogoPoliticasRetencion.PorDefectoDigital;
        BajaPoliticaRetencionId = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
        BajaCausa = null;
        BajaFechaSolicitud = DateOnly.FromDateTime(Canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
