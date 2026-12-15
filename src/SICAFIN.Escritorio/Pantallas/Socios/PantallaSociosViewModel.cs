using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Registra personas, consulta sus fichas y actualiza sus contactos.</summary>
public sealed partial class PantallaSociosViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    private Busca? _busquedaActual;
    private Busca? _busquedaPendiente;
    private int _generacion;

    /// <inheritdoc />
    public string Titulo => "Personas y contactos";

    /// <inheritdoc />
    public string Modulo => "Socios";

    /// <inheritdoc />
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

    [ObservableProperty]
    public partial Opcion? TipoIdentificacion { get; set; }

    [ObservableProperty]
    public partial string Identificacion { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayPersona), nameof(NombrePersona), nameof(MostrarPadron), nameof(MostrarFichaSocio),
        nameof(MostrarPanelTabs), nameof(MostrarVolverALista), nameof(MostrarBotonNuevaPersona), nameof(MostrarMenuOperacionesPadron))]
    [NotifyPropertyChangedFor(nameof(TituloVistaSocios), nameof(RutaVistaSocios), nameof(SubtituloVistaSocios))]
    [NotifyPropertyChangedFor(nameof(InicialesFicha), nameof(InicialAvatarFicha), nameof(EstadoFicha), nameof(TipoInsigniaFicha), nameof(NumeroFicha),
        nameof(DocumentoFicha), nameof(CorreoFicha), nameof(CelularFicha),
        nameof(DocumentoFichaVisible), nameof(CorreoFichaVisible), nameof(CelularFichaVisible),
        nameof(TipoPersonaFicha), nameof(FechaNacimientoFicha), nameof(GeneroFicha), nameof(EstadoCivilFicha),
        nameof(NacionalidadFicha), nameof(NivelInstruccionFicha), nameof(ActividadEconomicaFicha),
        nameof(IngresoMensualFicha), nameof(CondicionPepFicha), nameof(EmprendimientoFicha),
        nameof(TieneDireccionesFicha), nameof(SinDireccionesFicha), nameof(TieneContactosFicha), nameof(SinContactosFicha),
        nameof(EsSocioActual), nameof(NoEsSocioActual),
        nameof(MostrarAccionAdmitir), nameof(MostrarAccionBaja), nameof(MostrarAccionLiquidacion))]
    [NotifyPropertyChangedFor(nameof(ResumenSocioBaja), nameof(ResumenSocioLiquidacion), nameof(ResumenLiquidacionAPagar))]
    public partial PersonaResumen? Persona { get; private set; }

    public bool HayPersona => Persona is not null;

    public string NombrePersona => Persona is { } p
        ? (string.IsNullOrWhiteSpace(p.RazonSocial) ? $"{p.Nombres} {p.Apellidos}".Trim() : p.RazonSocial)
        : string.Empty;

    [ObservableProperty]
    public partial ContactoPersonaResumen? ContactoSeleccionado { get; set; }

    [ObservableProperty]
    public partial Opcion? TipoContacto { get; set; }

    [ObservableProperty]
    public partial string Valor { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool Principal { get; set; }

    [ObservableProperty]
    public partial bool MostrarEditorContacto { get; private set; }

    [RelayCommand]
    private void AbrirNuevoContacto()
    {
        if (!PuedeEditar || !HayPersona || Ocupado)
        {
            return;
        }

        NuevoContacto();
        Mensaje = null;
        MostrarEditorContacto = true;
    }

    [RelayCommand]
    private void AbrirEdicionContacto()
    {
        if (!PuedeEditar || !HayPersona || Ocupado || ContactoSeleccionado is null)
        {
            return;
        }

        OnContactoSeleccionadoChanged(ContactoSeleccionado);
        Mensaje = null;
        MostrarEditorContacto = true;
    }

    [RelayCommand]
    private void CerrarEditorContacto()
    {
        if (Ocupado || GuardarContactoCommand.IsRunning)
        {
            return;
        }

        MostrarEditorContacto = false;
        OnContactoSeleccionadoChanged(ContactoSeleccionado);
        Mensaje = null;
    }

    partial void OnTipoIdentificacionChanged(Opcion? value) => LimpiarResultado();

    partial void OnIdentificacionChanged(string value) => LimpiarResultado();

    partial void OnContactoSeleccionadoChanged(ContactoPersonaResumen? value)
    {
        TipoContacto = TiposContacto.FirstOrDefault(t => t.Codigo == value?.Tipo);
        Valor = value?.Valor ?? string.Empty;
        Principal = value?.Principal ?? false;
    }

    [RelayCommand]
    private void NuevoContacto()
    {
        ContactoSeleccionado = null;
        OnContactoSeleccionadoChanged(null);
    }

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        LimpiarResultado();
        Mensaje = null;
        if (TipoIdentificacion is not { } tipo || string.IsNullOrWhiteSpace(Identificacion))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione el tipo e ingrese el número de identificación.");
            return;
        }

        Ocupado = true;
        try
        {
            await ConsultarAsync(new Busca(tipo.Codigo, Identificacion.Trim()), _generacion, ct);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task GuardarContactoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || Persona is not { } persona || _busquedaActual is not { } busqueda)
        {
            return;
        }

        if (TipoContacto is not { } tipo || string.IsNullOrWhiteSpace(Valor))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione el tipo de contacto e ingrese su valor.");
            return;
        }

        var solicitud = new ActualizarContactosPersonaSolicitud
        {
            PersonaId = persona.PersonaId,
            Contactos =
            {
                new ContactoPersonaEntrada
                {
                    ContactoId = ContactoSeleccionado?.ContactoId ?? string.Empty,
                    Tipo = tipo.Codigo,
                    Valor = Valor.Trim(),
                    Principal = Principal,
                },
            },
        };

        var confirmada = false;
        var generacion = _generacion;
        await EjecutarEscrituraAsync(
            "D3.ActualizarContactosPersona",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>().ActualizarContactosPersonaAsync(
                    solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo guardar el contacto." },
            _ => confirmada = true, ct, () => _busquedaPendiente = busqueda);

        if (Canal.ComandoPendienteId is null)
        {
            _busquedaPendiente = null;
        }

        if (confirmada && generacion == _generacion)
        {
            Ocupado = true;
            try
            {
                await RecargarConfirmadaAsync(busqueda, ct);
            }
            finally
            {
                Ocupado = false;
            }
        }
    }

    protected override Task AlConfirmarVerificacionAsync(CancellationToken ct) =>
        _altaPendiente is { } alta ? RecargarAltaConfirmadaAsync(alta, ct)
        : _busquedaPendiente is { } busqueda ? RecargarConfirmadaAsync(busqueda, ct) : Task.CompletedTask;

    protected override void AlCambiarUsuario()
    {
        _generacion++;
        _socioDeUltimaLiquidacion = null;
        if (Canal.ComandoPendienteId is null)
        {
            _busquedaPendiente = null;
            _altaPendiente = null;
        }
    }

    protected override void AlLiberar()
    {
        _generacion++;
        _seleccionarSolicitudAdmision = null;
        _seleccionarEvidenciaAdmision = null;
        _seleccionarRespaldoBaja = null;
    }

    protected override void LimpiarFormulario()
    {
        AltaPersona = null;
        ParroquiaAltaSeleccionada = null;
        TipoIdentificacion = null;
        Identificacion = string.Empty;
        LimpiarResultado();
        LimpiarCicloSocio();
        ReiniciarPadron();
    }

    private void LimpiarResultado()
    {
        MostrarEditorContacto = false;
        NuevoContacto();
        Persona = null;
        FilaFicha = null;
        _busquedaActual = null;
    }

    private async Task RecargarConfirmadaAsync(Busca busqueda, CancellationToken ct)
    {
        _busquedaPendiente = null;
        var filaFicha = FilaFicha;
        LimpiarResultado();
        TipoIdentificacion = TiposIdentificacion.First(t => t.Codigo == busqueda.Tipo);
        Identificacion = busqueda.Numero;
        Mensaje = null;
        var generacion = _generacion;
        await ConsultarAsync(busqueda, generacion, ct);
        if (generacion == _generacion)
        {
            if (filaFicha is not null && Persona?.PersonaId == filaFicha.Socio.PersonaId)
            {
                FilaFicha = filaFicha;
            }

            PublicarAviso(TipoMensaje == TipoNotificacion.Error ? TipoNotificacion.Advertencia : TipoNotificacion.Exito,
                Mensaje is null ? "Contacto guardado." : $"Contacto guardado. {Mensaje}");
        }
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
