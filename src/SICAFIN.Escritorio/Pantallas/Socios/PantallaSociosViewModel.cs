using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Consulta el padrón, registra personas y enlaza sus pantallas de Socios.</summary>
public sealed partial class PantallaSociosViewModel : PantallaEscrituraViewModel, IPantalla, IPantallaConIntencionSocios
{
    private readonly DebouncerConsulta _debouncePadron;
    private Busca? _busquedaActual;
    private int _generacion;

    public PantallaSociosViewModel(CanalServicio canal) : base(canal)
    {
        _debouncePadron = new DebouncerConsulta(canal.Reloj);
        Buscador = new BuscadorSocioPredictivoViewModel(canal, AbrirFichaSugeridaAsync, BuscarPadronTextoAsync);
        Buscador.PropertyChanged += AlCambiarBuscador;
    }

    private void AlCambiarBuscador(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(Buscador.Texto))
        {
            return;
        }

        if (BusquedaPadron != Buscador.Texto)
        {
            BusquedaPadron = Buscador.Texto;
        }

        var texto = Buscador.Texto;
        _debouncePadron.Programar(() => BuscarPadronPorDebounceAsync(texto));
    }

    public string Titulo => "Lista de socios";
    public bool EsAccesoPrincipalDeSeccion => true;
    public string Modulo => "Socios";
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.RegistrarPersona,
        CatalogoPermisos.AdmitirSocio,
        CatalogoPermisos.DarDeBajaSocio,
        CatalogoPermisos.LiquidarHaberes,
    ];


    public IReadOnlyList<Opcion> TiposIdentificacion { get; } =
        [new("C", "Cédula"), new("R", "RUC"), new("P", "Pasaporte"), new("F", "Refugiado")];

    public IReadOnlyList<Opcion> TiposContacto { get; } =
        [new("CELULAR", "Celular"), new("FIJO", "Teléfono fijo"), new("EMAIL", "Correo electrónico")];

    public Opcion? TipoIdentificacion { get; set; }
    public string Identificacion { get; set; } = string.Empty;
    public BuscadorSocioPredictivoViewModel Buscador { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NombrePersona))]
    public partial PersonaResumen? Persona { get; private set; }

    public string NombrePersona => Persona is { } persona
        ? (string.IsNullOrWhiteSpace(persona.RazonSocial) ? $"{persona.Nombres} {persona.Apellidos}".Trim() : persona.RazonSocial)
        : string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarBotonNuevaPersona), nameof(MostrarAccionPadronVacio))]
    public partial bool PuedeGestionarPersona { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeAdmitirSocio { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeDarDeBajaSocio { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeLiquidarHaberes { get; private set; } = true;
    [ObservableProperty] public partial bool PuedePagarLiquidacion { get; private set; } = true;

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        PuedeGestionarPersona = sesion.TieneCapacidad(CatalogoPermisos.RegistrarPersona);
        PuedeAdmitirSocio = sesion.TieneCapacidad(CatalogoPermisos.AdmitirSocio);
        PuedeDarDeBajaSocio = sesion.TieneCapacidad(CatalogoPermisos.DarDeBajaSocio);
        PuedeLiquidarHaberes = sesion.TieneCapacidad(CatalogoPermisos.LiquidarHaberesCalcular);
        PuedePagarLiquidacion = sesion.TieneCapacidad(CatalogoPermisos.LiquidarHaberesPagar);
    }

    DestinoSocios IPantallaConIntencionSocios.DestinoSocios => DestinoSocios.Padron;
    Func<DestinoSocios, OpcionBusquedaSocio?, Task>? IPantallaConIntencionSocios.SolicitarNavegacionSocios { get; set; }
    Task IPantallaConIntencionSocios.AplicarIntencionSociosAsync(IntencionSocios intencion) => Task.CompletedTask;

    private Task NavegarAsync(DestinoSocios destino, OpcionBusquedaSocio opcion) =>
        ((IPantallaConIntencionSocios)this).SolicitarNavegacionSocios?.Invoke(destino, opcion) ?? Task.CompletedTask;

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        await ConsultarPadronAsync(ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version) || !PuedeGestionarPersona)
        {
            return;
        }

        var (parroquias, _) = await ConsultasRapidasCanal.ListarParroquiasAsync(Canal, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        ParroquiasDisponibles.Clear();
        foreach (var parroquia in parroquias)
        {
            ParroquiasDisponibles.Add(parroquia);
        }

        if (AltaPersona is { } alta)
        {
            ParroquiaAltaSeleccionada = !string.IsNullOrWhiteSpace(alta.Direccion.ParroquiaId)
                ? ParroquiasDisponibles.FirstOrDefault(p => string.Equals(p.ParroquiaId, alta.Direccion.ParroquiaId, StringComparison.OrdinalIgnoreCase))
                : ParroquiasDisponibles.FirstOrDefault();
        }
    }

    protected override Task AlConfirmarVerificacionAsync(string operacion, CancellationToken ct) =>
        _altaPendiente is { } alta ? RecargarAltaConfirmadaAsync(alta, ct) : Task.CompletedTask;

    protected override void AlCambiarUsuario()
    {
        _generacion++;
        CancelarDebouncePadron();
        if (Canal.ComandoPendienteId is null)
        {
            _altaPendiente = null;
        }
    }

    protected override void AlLiberar()
    {
        _generacion++;
        _textoPadronPendiente = null;
        _debouncePadron.Dispose();
        Buscador.PropertyChanged -= AlCambiarBuscador;
    }

    protected override void LimpiarFormulario()
    {
        AltaPersona = null;
        ParroquiaAltaSeleccionada = null;
        TipoIdentificacion = null;
        Identificacion = string.Empty;
        LimpiarResultado();
        ReiniciarPadron();
    }

    private void LimpiarResultado()
    {
        Persona = null;
        _busquedaActual = null;
    }

    private async Task ConsultarAsync(Busca busqueda, int generacion, CancellationToken ct)
    {
        try
        {
            using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>().BuscarPersonaAsync(
                new BuscarPersonaSolicitud { Identificacion = busqueda.Numero, TipoIdentificacion = busqueda.Tipo },
                deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (generacion != _generacion)
            {
                return;
            }

            if (!respuesta.Exito)
            {
                PublicarAviso(TipoNotificacion.Error, respuesta.Error?.Mensaje ?? "No se pudo consultar a la persona.", respuesta.Error?.Codigo);
                NotificarErrorSesion(respuesta.Error?.Codigo);
            }
            else if (!respuesta.Encontrada || respuesta.Persona is null)
            {
                Mensaje = "No encontramos una persona con esa identificación.";
            }
            else
            {
                Persona = respuesta.Persona;
                _busquedaActual = busqueda;
            }
        }
        catch (RpcException error)
        {
            if (generacion == _generacion)
            {
                PublicarAviso(TipoNotificacion.Error, "No se pudo consultar a la persona. Compruebe la conexión e intente nuevamente.");
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }
        }
    }

    public sealed record Opcion(string Codigo, string Etiqueta);

    private sealed record Busca(string Tipo, string Numero);
}
