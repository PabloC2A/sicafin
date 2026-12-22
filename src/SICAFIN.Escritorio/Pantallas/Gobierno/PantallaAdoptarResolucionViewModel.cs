using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para adoptar una resolución y adjuntar su acta firmada.</summary>
public sealed record FormularioAdoptarResolucion(PantallaAdoptarResolucionViewModel Pantalla);

/// <summary>Registra la resolución y su acta, sin ejecutar efectos monetarios.</summary>
public sealed partial class PantallaAdoptarResolucionViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    private const string Operacion = "ADOPTAR_RESOLUCION";

    /// <inheritdoc />
    public string Titulo => "Adoptar resolución";

    /// <inheritdoc />
    public string Modulo => "Gobierno";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarSesionYResoluciones];


    public IReadOnlyList<OpcionMateriaResolucion> Materias { get; } =
    [
        new(MateriaResolucionContrato.MateriaResolucionAprobacionEeff, "APROBACION_EEFF", "Aprobación de estados financieros"),
        new(MateriaResolucionContrato.MateriaResolucionCredito, "CREDITO", "Crédito"),
        new(MateriaResolucionContrato.MateriaResolucionTasas, "TASAS", "Tasas"),
        new(MateriaResolucionContrato.MateriaResolucionExcedentes, "EXCEDENTES", "Excedentes"),
        new(MateriaResolucionContrato.MateriaResolucionAuditor, "AUDITOR", "Auditoría"),
        new(MateriaResolucionContrato.MateriaResolucionExclusion, "EXCLUSION", "Exclusión"),
        new(MateriaResolucionContrato.MateriaResolucionReglamento, "REGLAMENTO", "Reglamento"),
        new(MateriaResolucionContrato.MateriaResolucionOtra, "OTRA", "Otra"),
        new(MateriaResolucionContrato.MateriaResolucionEleccion, "ELECCION", "Elección"),
    ];

    public IReadOnlyList<OpcionClasificacionActa> Clasificaciones { get; } =
    [
        new(ClasificacionActaContrato.ClasificacionActaPublica, "Pública"),
        new(ClasificacionActaContrato.ClasificacionActaInterna, "Interna"),
        new(ClasificacionActaContrato.ClasificacionActaConfidencial, "Confidencial"),
    ];

    [ObservableProperty] public partial string? SesionId { get; set; }
    [ObservableProperty] public partial string? Numero { get; set; }
    [ObservableProperty] public partial OpcionMateriaResolucion? Materia { get; set; }
    [ObservableProperty] public partial string? Texto { get; set; }
    [ObservableProperty] public partial string? VotosFavor { get; set; }
    [ObservableProperty] public partial string? VotosContra { get; set; }
    [ObservableProperty] public partial string? Abstenciones { get; set; }
    [ObservableProperty] public partial bool VotoSecreto { get; set; }
    [ObservableProperty] public partial bool VotoDirimente { get; set; }
    [ObservableProperty] public partial OpcionClasificacionActa? Clasificacion { get; set; }
    [ObservableProperty] public partial string? PoliticaId { get; set; }
    [ObservableProperty] public partial DateTime? ConservarHasta { get; set; }
    [ObservableProperty] public partial bool ConfirmaActaFirmada { get; set; }

    partial void OnSesionIdChanged(string? value) => InvalidarAdjunto();

    [RelayCommand]
    private void AbrirAdoptarResolucion()
    {
        if (PuedeEditar && !Ocupado)
        {
            AbrirDrawerFlotante(new FormularioAdoptarResolucion(this));
        }
    }

    [RelayCommand]
    private Task AdoptarAsync(CancellationToken ct)
    {
        if (!PuedeEditar || PrepararCaptura() is not { } solicitud)
        {
            return Task.CompletedTask;
        }

        var esperado = EvidenciaEsperada(solicitud, Materia!.Literal);
        return AdoptarYReconsultarAsync(solicitud, esperado, ct);
    }

    private async Task AdoptarYReconsultarAsync(AdoptarResolucionSolicitud solicitud, DatosComprobacion esperado, CancellationToken ct)
    {
        var generacion = GeneracionConsultaActual;
        await EjecutarEscrituraPersonalizadaAsync(Operacion, CrearEnvio(solicitud, esperado), CrearVerificador(esperado),
            (resultado, _) =>
            {
                ProcesarResultado(resultado);
                return Task.CompletedTask;
            },
            ct);

        if (_resolucionesConsultadas && TipoMensaje == TipoNotificacion.Exito
            && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            await ConsultarResolucionesAsync(_filtroResolucionesAplicado, ct, Mensaje);
        }
    }

    private AdoptarResolucionSolicitud? PrepararCaptura()
    {
        var numero = Numero?.Trim();
        var texto = Texto?.Trim();
        if (!Guid.TryParseExact(SesionId?.Trim(), "D", out var sesion) || sesion == Guid.Empty ||
            numero is not { Length: > 0 and <= 200 } || Materia is not { } materia || texto is not { Length: > 0 and <= 2000 })
        {
            return Avisar("Ingrese el código de la sesión, el número, la materia y el texto de la resolución.");
        }

        if (!LeerConteo(VotosFavor, out var favor) || !LeerConteo(VotosContra, out var contra) ||
            !LeerConteo(Abstenciones, out var abstenciones))
        {
            return Avisar("Ingrese los votos a favor, en contra y las abstenciones como números enteros no negativos.");
        }

        if ((materia.Codigo is MateriaResolucionContrato.MateriaResolucionExclusion or MateriaResolucionContrato.MateriaResolucionEleccion)
            && !VotoSecreto)
        {
            return Avisar("Las resoluciones de exclusión y elección requieren votación secreta.");
        }

        if (_acta is not { } archivo || !ConfirmaActaFirmada || Clasificacion is not { } clasificacion ||
            !Guid.TryParseExact(PoliticaId?.Trim(), "D", out var politica) || politica == Guid.Empty)
        {
            return Avisar("Adjunte el acta firmada, confirme que corresponde a la sesión e indique su clasificación y el código de la política de retención.");
        }

        return new AdoptarResolucionSolicitud
        {
            SesionId = sesion.ToString("D"),
            Numero = numero,
            Materia = materia.Codigo,
            Texto = texto,
            VotosFavor = favor,
            VotosContra = contra,
            Abstenciones = abstenciones,
            VotoSecreto = VotoSecreto,
            VotoDirimentePresidente = VotoDirimente,
            TipoEfecto = TipoEfectoMonetarioResolucionContrato.TipoEfectoMonetarioNinguno,
            Acta = new ActaFirmadaContrato
            {
                NombreArchivo = archivo.Nombre,
                Clasificacion = clasificacion.Codigo,
                Contenido = archivo.Contenido,
                HuellaSha256Esperada = archivo.Huella,
                TamanoBytesDeclarado = archivo.Contenido.Length,
                PoliticaRetencionId = politica.ToString("D"),
                ConservarHasta = ConservarHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            },
        };
    }

    private AdoptarResolucionSolicitud? Avisar(string mensaje)
    {
        PublicarAviso(TipoNotificacion.Error, mensaje);
        return null;
    }

    private static bool LeerConteo(string? entrada, out int conteo) =>
        int.TryParse(entrada?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out conteo);

    protected override void LimpiarFormulario()
    {
        PoliticaSeleccionada = null;
        SesionSeleccionada = null;
        SesionId = Numero = Texto = VotosFavor = VotosContra = Abstenciones = PoliticaId = null;
        Materia = null;
        Clasificacion = null;
        ConservarHasta = null;
        VotoSecreto = VotoDirimente = false;
        InvalidarAdjunto();
    }

    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionPoliticaRetencion> PoliticasDisponibles { get; private set; } = CatalogoPoliticasRetencion.Predeterminadas;

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionPoliticaRetencion? PoliticaSeleccionada { get; set; }

    partial void OnPoliticaSeleccionadaChanged(OpcionPoliticaRetencion? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.PoliticaId) || string.IsNullOrWhiteSpace(PoliticaId)))
        {
            PoliticaId = value.PoliticaId;
        }
    }


    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var politicas = await ConsultasRapidasCanal.ListarPoliticasRetencionAsync(Canal, Plazo(), ct);
        if (!EsSesionVigente(version) || ct.IsCancellationRequested)
        {
            return;
        }

        PoliticasDisponibles = politicas;
        await BuscarResolucionesAsync(ct);
    }


}

public sealed record OpcionMateriaResolucion(MateriaResolucionContrato Codigo, string Literal, string Etiqueta);
public sealed record OpcionClasificacionActa(ClasificacionActaContrato Codigo, string Etiqueta);
