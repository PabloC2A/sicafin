using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Formatos;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaSociosViewModel
{
    private const string IdentificacionDuplicada = "E-PER-IDENTIFICACION-DUPLICADA";
    private Busca? _altaPendiente;

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(MostrarAltaPersona), nameof(ContenidoAltaPersona), nameof(MostrarPadron), nameof(MostrarBotonNuevaPersona),
        nameof(MostrarAccionPadronVacio), nameof(TituloVistaSocios), nameof(RutaVistaSocios), nameof(SubtituloVistaSocios))]
    public partial CapturaAltaPersona? AltaPersona { get; private set; }

    public bool MostrarAltaPersona => AltaPersona is not null;
    public string TituloVistaSocios => MostrarAltaPersona ? "Registrar persona" : "Socios";
    public string RutaVistaSocios => MostrarAltaPersona ? "Inicio › Institución › Socios › Registrar" : "Inicio › Institución › Socios › Padrón";
    public string SubtituloVistaSocios => MostrarAltaPersona
        ? "Complete los datos de identificación, actividad, dirección y contacto."
        : "Busque por nombre, documento o número de socio y abra su ficha.";

    /// <summary>Abre el editor con el mismo propietario de captura solo cuando hay un borrador.</summary>
    public PantallaSociosViewModel? ContenidoAltaPersona => MostrarAltaPersona ? this : null;

    public IReadOnlyList<Opcion> TiposContactoAlta => [new("", "Sin contacto"), .. TiposContacto];

    public ObservableCollection<OpcionParroquiaCatalogo> ParroquiasDisponibles { get; } = [];

    [ObservableProperty]
    public partial OpcionParroquiaCatalogo? ParroquiaAltaSeleccionada { get; set; }

    partial void OnParroquiaAltaSeleccionadaChanged(OpcionParroquiaCatalogo? value)
    {
        if (AltaPersona is not null && value is not null
            && (!string.IsNullOrWhiteSpace(value.ParroquiaId) || string.IsNullOrWhiteSpace(AltaPersona.Direccion.ParroquiaId)))
        {
            AltaPersona.Direccion.ParroquiaId = value.ParroquiaId;
        }
    }

    [RelayCommand]
    private void NuevaPersona()
    {
        if (!PuedeEditar || !PuedeGestionarPersona || MostrarAltaPersona)
        {
            return;
        }

        var documentoBuscado = BusquedaPadron.Trim();
        var tipoSugerido = EsDocumentoExacto(documentoBuscado, out var tipo)
            ? TiposIdentificacion.FirstOrDefault(opcion => opcion.Codigo == tipo) : null;
        var alta = new CapturaAltaPersona
        {
            Documento = tipoSugerido ?? TipoIdentificacion,
        };
        alta.Datos.Identificacion = tipoSugerido is null ? Identificacion.Trim() : documentoBuscado;
        Mensaje = null;
        AltaPersona = alta;
        ParroquiaAltaSeleccionada = !string.IsNullOrWhiteSpace(alta.Direccion.ParroquiaId)
            ? ParroquiasDisponibles.FirstOrDefault(p => string.Equals(p.ParroquiaId, alta.Direccion.ParroquiaId, StringComparison.OrdinalIgnoreCase))
            : ParroquiasDisponibles.FirstOrDefault();
    }

    [RelayCommand]
    private void CancelarAltaPersona()
    {
        if (PuedeEditar)
        {
            AltaPersona = null;
            ParroquiaAltaSeleccionada = null;
            Mensaje = null;
        }
    }

    [RelayCommand]
    private async Task GuardarPersonaAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeGestionarPersona || AltaPersona is not { } captura || PrepararRegistro(captura) is not { } solicitud)
        {
            return;
        }

        var busqueda = new Busca(solicitud.TipoIdentificacion, solicitud.Identificacion);
        var generacion = _generacion;
        var duplicada = false;
        PersonaResumen? registrada = null;
        await EjecutarEscrituraAsync(
            "D3.RegistrarPersona",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .RegistrarPersonaAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta =>
            {
                duplicada = respuesta.Error?.Codigo == IdentificacionDuplicada;
                return respuesta.Error ?? (respuesta.Exito && respuesta.Persona is { PersonaId.Length: > 0 }
                    ? null : new Error { Mensaje = "No se pudo confirmar el registro de la persona." });
            },
            respuesta =>
            {
                registrada = respuesta.Persona;
                PublicarAviso(TipoNotificacion.Exito, "Persona registrada. Puede revisar o actualizar sus contactos.");
            },
            ct, () => _altaPendiente = busqueda);

        if (Canal.ComandoPendienteId is null)
        {
            _altaPendiente = null;
        }

        if (registrada is not null && generacion == _generacion)
        {
            await MostrarFichaDelAltaAsync(busqueda, registrada);
        }

        if (duplicada && generacion == _generacion && ReferenceEquals(AltaPersona, captura))
        {
            Ocupado = true;
            try
            {
                await CargarFichaDelAltaAsync(busqueda, ct);
            }
            finally
            {
                Ocupado = false;
            }
        }
    }

    private async Task RecargarAltaConfirmadaAsync(Busca busqueda, CancellationToken ct)
    {
        _altaPendiente = null;
        await CargarFichaDelAltaAsync(busqueda, ct);
    }

    private async Task CargarFichaDelAltaAsync(Busca busqueda, CancellationToken ct)
    {
        LimpiarResultado();
        var generacion = _generacion;
        await ConsultarAsync(busqueda, generacion, ct);
        if (generacion == _generacion && Persona is { } persona && _busquedaActual == busqueda)
        {
            await MostrarFichaDelAltaAsync(busqueda, persona);
        }
    }

    private Task MostrarFichaDelAltaAsync(Busca busqueda, PersonaResumen persona)
    {
        AltaPersona = null;
        TipoIdentificacion = TiposIdentificacion.First(t => t.Codigo == busqueda.Tipo);
        Identificacion = busqueda.Numero;
        Persona = persona;
        _busquedaActual = busqueda;
        var nombre = string.IsNullOrWhiteSpace(persona.RazonSocial) ? $"{persona.Nombres} {persona.Apellidos}".Trim() : persona.RazonSocial;
        return NavegarAsync(DestinoSocios.Ficha, new OpcionBusquedaSocio(persona.PersonaId, persona.SocioId,
            persona.NumeroSocio, busqueda.Tipo, busqueda.Numero, nombre, persona.EstadoSocio));
    }

    private RegistrarPersonaSolicitud? PrepararRegistro(CapturaAltaPersona captura)
    {
        var solicitud = captura.Datos.Clone();
        if (captura.ClasePersona is not { } clase || captura.Documento is not { } documento ||
            string.IsNullOrWhiteSpace(solicitud.Identificacion) || captura.Nacimiento is not { } nacimiento ||
            string.IsNullOrWhiteSpace(solicitud.Nombres) ||
            (captura.EsJuridica ? string.IsNullOrWhiteSpace(solicitud.RazonSocial) : string.IsNullOrWhiteSpace(solicitud.Apellidos)))
        {
            return AvisarAlta("Complete el tipo de persona, el documento, los nombres o denominación y la fecha de nacimiento.");
        }

        if (captura.EstadoCivil is not { } estadoCivil || new[] { solicitud.Genero, solicitud.Nacionalidad,
            solicitud.PaisNacimiento, solicitud.NivelInstruccion, solicitud.ActividadSujeto, solicitud.ActividadEconomica }
            .Any(string.IsNullOrWhiteSpace))
        {
            return AvisarAlta("Complete los datos personales y la actividad económica.");
        }

        if (!ParseadorMontos.IntentarConvertirDolaresACentavos(captura.Ingreso, out var ingresoCentavos))
        {
            return AvisarAlta("Ingrese el ingreso mensual en dólares, con hasta dos decimales y sin separadores de miles.");
        }

        var direccion = captura.Direccion.Clone();
        if (captura.TipoDireccion is not { } tipoDireccion || captura.VigenciaDireccion is not { } vigencia ||
            string.IsNullOrWhiteSpace(direccion.ParroquiaId) || string.IsNullOrWhiteSpace(direccion.Direccion))
        {
            return AvisarAlta("Ingrese el tipo de dirección, el código de parroquia, la dirección y su inicio de vigencia.");
        }

        solicitud.TipoPersona = clase.Codigo;
        solicitud.TipoIdentificacion = documento.Codigo;
        solicitud.Identificacion = solicitud.Identificacion.Trim();
        solicitud.FechaNacimiento = FechaIso(nacimiento);
        solicitud.EstadoCivil = estadoCivil.Codigo;
        solicitud.IngresoMensualCentavos = ingresoCentavos;
        if (captura.EsJuridica)
        {
            solicitud.Apellidos = string.Empty;
            solicitud.RucPersonaNatural = string.Empty;
        }
        else
        {
            solicitud.RazonSocial = string.Empty;
        }

        if (captura.Pep is { Codigo: "SI" or "NO" } pep)
        {
            solicitud.EsPep = pep.Codigo == "SI";
        }

        direccion.Tipo = tipoDireccion.Codigo;
        direccion.VigenteDesde = FechaIso(vigencia);
        solicitud.Direcciones.Add(direccion);
        var codigoContacto = captura.TipoContacto?.Codigo ?? string.Empty;
        if (codigoContacto.Length > 0 || !string.IsNullOrWhiteSpace(captura.ValorContacto))
        {
            if (codigoContacto.Length == 0 || string.IsNullOrWhiteSpace(captura.ValorContacto))
            {
                return AvisarAlta("Complete el tipo y el valor del contacto, o deje ambos campos vacíos.");
            }

            solicitud.Contactos.Add(new ContactoPersonaEntrada
            {
                Tipo = codigoContacto,
                Valor = captura.ValorContacto.Trim(),
                Principal = captura.ContactoPrincipal,
            });
        }
        return solicitud;
    }

    private RegistrarPersonaSolicitud? AvisarAlta(string mensaje)
    {
        PublicarAviso(TipoNotificacion.Error, mensaje);
        return null;
    }
}
