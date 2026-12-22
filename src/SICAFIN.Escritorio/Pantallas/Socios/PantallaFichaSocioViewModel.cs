using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Formatos;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para agregar o editar un contacto del socio.</summary>
public sealed record FormularioContactoSocio(PantallaFichaSocioViewModel Pantalla);

/// <summary>Consulta una ficha y gestiona sus contactos registrados.</summary>
public sealed partial class PantallaFichaSocioViewModel(CanalServicio canal) : PantallaPersonaBaseViewModel(canal)
{
    private Busca? _busquedaActual;
    private Busca? _busquedaPendiente;
    private int _generacion;
    private CancellationTokenSource? _consultaFichaCts;
    public override string Titulo => "Ficha de socio";
    public override IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarPersona];
    internal override DestinoSocios Destino => DestinoSocios.Ficha;

    private bool _puedeGestionarPersona = true;
    private bool _puedeAdmitir;
    private bool _puedeDarBaja;
    private bool _puedeLiquidar;

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        _puedeGestionarPersona = sesion.TieneCapacidad(CatalogoPermisos.RegistrarPersona);
        _puedeAdmitir = sesion.TieneCapacidad(CatalogoPermisos.AdmitirSocio);
        _puedeDarBaja = sesion.TieneCapacidad(CatalogoPermisos.DarDeBajaSocio);
        _puedeLiquidar = sesion.TieneAlgunaCapacidad([CatalogoPermisos.LiquidarHaberesCalcular, CatalogoPermisos.LiquidarHaberesPagar]);
        OnPropertyChanged(nameof(MostrarAccionAdmitir));
        OnPropertyChanged(nameof(MostrarAccionBaja));
        OnPropertyChanged(nameof(MostrarAccionLiquidacion));
    }

    public bool MostrarAccionAdmitir => _puedeAdmitir && Persona is { SocioId.Length: 0 };
    public bool MostrarAccionBaja => _puedeDarBaja && Persona is { EstadoSocio: "ACTIVO" };
    public bool MostrarAccionLiquidacion => _puedeLiquidar && Persona is { SocioId.Length: > 0 };
    public bool SinFicha => Persona is null;
    public bool SinVinculos => Persona is { Relaciones.Count: 0 };

    private Dictionary<string, string> _tiposRelacion = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<VinculoFicha> Vinculos => Persona is { } persona
        ? [.. persona.Relaciones.Select(relacion => new VinculoFicha(
            _tiposRelacion.GetValueOrDefault(relacion.TipoRelacionId, "Vínculo registrado"),
            relacion.HasGrado ? $"Grado: {relacion.Grado}" : string.Empty,
            relacion.HasPorcentajeMillonesimas ? $"Participación: {ParseadorMontos.FormatearPorcentaje(relacion.PorcentajeMillonesimas)}" : string.Empty,
            FechaVisible.Formatear(relacion.VigenteDesde),
            string.IsNullOrWhiteSpace(relacion.VigenteHasta) ? string.Empty : FechaVisible.Formatear(relacion.VigenteHasta)))]
        : [];

    public sealed record VinculoFicha(string Tipo, string Grado, string Porcentaje, string Desde, string Hasta);

    private async Task CargarTiposRelacionAsync(PersonaResumen persona, CancellationToken ct)
    {
        if (persona.Relaciones.Count == 0 || _tiposRelacion.Count > 0)
        {
            return;
        }

        var version = VersionSesion;
        try
        {
            using var llamada = Canal.ClienteConSesionFijada<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ListarDivisionTerritorialYTiposRelacionAsync(new ListarDivisionTerritorialYTiposRelacionSolicitud(), deadline: Plazo(5), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || !EsSesionVigente(version) || !ReferenceEquals(Persona, persona))
            {
                return;
            }

            if (respuesta.Exito)
            {
                _tiposRelacion = respuesta.TiposRelacion
                    .DistinctBy(tipo => tipo.TipoRelacionId, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(tipo => tipo.TipoRelacionId, tipo => FormatearCatalogoTexto(tipo.Codigo), StringComparer.OrdinalIgnoreCase);
                OnPropertyChanged(nameof(Vinculos));
            }
            else
            {
                NotificarErrorSesion(respuesta.Error?.Codigo);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (RpcException error) when (ct.IsCancellationRequested || error.StatusCode == StatusCode.Cancelled)
        {
        }
        catch (RpcException error)
        {
            if (EsSesionVigente(version))
            {
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }
        }
    }

    [RelayCommand]
    private Task VolverAlPadronAsync() => NavegarAsync(DestinoSocios.Padron);

    [RelayCommand]
    private Task AbrirOperacionAsync(string? destino)
    {
        if (!PuedeEditar || MostrarEditorContacto || Persona is not { } persona)
        {
            return Task.CompletedTask;
        }

        DestinoSocios? accion = destino switch
        {
            "Admision" when MostrarAccionAdmitir => DestinoSocios.Admision,
            "Baja" when MostrarAccionBaja => DestinoSocios.Baja,
            "Liquidacion" when MostrarAccionLiquidacion => DestinoSocios.Liquidacion,
            _ => null,
        };

        if (accion is { } seleccionado)
        {
            return NavegarAsync(seleccionado, new OpcionBusquedaSocio(persona.PersonaId, persona.SocioId, persona.NumeroSocio,
                persona.TipoIdentificacion, persona.Identificacion, NombrePersona, persona.EstadoSocio));
        }

        return Task.CompletedTask;
    }

    public IReadOnlyList<Opcion> TiposContacto { get; } =
        [new("CELULAR", "Celular"), new("FIJO", "Teléfono fijo"), new("EMAIL", "Correo electrónico")];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayPersona), nameof(SinFicha), nameof(SinVinculos), nameof(Vinculos), nameof(NombrePersona))]
    [NotifyPropertyChangedFor(nameof(InicialesFicha), nameof(InicialAvatarFicha), nameof(EstadoFicha), nameof(TipoInsigniaFicha), nameof(NumeroFicha),
        nameof(DocumentoFicha), nameof(CorreoFicha), nameof(CelularFicha),
        nameof(DocumentoFichaVisible), nameof(CorreoFichaVisible), nameof(CelularFichaVisible),
        nameof(TipoPersonaFicha), nameof(FechaNacimientoFicha), nameof(GeneroFicha), nameof(EstadoCivilFicha),
        nameof(NacionalidadFicha), nameof(NivelInstruccionFicha), nameof(ActividadEconomicaFicha),
        nameof(IngresoMensualFicha), nameof(CondicionPepFicha), nameof(EmprendimientoFicha),
        nameof(TieneDireccionesFicha), nameof(SinDireccionesFicha), nameof(TieneContactosFicha), nameof(SinContactosFicha),
        nameof(MostrarAccionAdmitir), nameof(MostrarAccionBaja), nameof(MostrarAccionLiquidacion))]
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

    /// <summary>Indica si el modal de contacto está abierto.</summary>
    public bool MostrarEditorContacto => MostrarFormularioFlotante && ModeloFormularioFlotante is FormularioContactoSocio;

    /// <inheritdoc />
    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(MostrarFormularioFlotante) or nameof(ModeloFormularioFlotante))
        {
            OnPropertyChanged(nameof(MostrarEditorContacto));
        }
    }

    [RelayCommand]
    private void AbrirNuevoContacto()
    {
        if (!PuedeEditar || !HayPersona || Ocupado)
        {
            return;
        }

        NuevoContacto();
        AbrirModalFlotante(new FormularioContactoSocio(this), 580);
    }

    [RelayCommand]
    private void AbrirEdicionContacto()
    {
        if (!PuedeEditar || !HayPersona || Ocupado || ContactoSeleccionado is null)
        {
            return;
        }

        OnContactoSeleccionadoChanged(ContactoSeleccionado);
        AbrirModalFlotante(new FormularioContactoSocio(this), 580);
    }

    [RelayCommand]
    private void CerrarEditorContacto()
    {
        if (Ocupado || GuardarContactoCommand.IsRunning)
        {
            return;
        }

        CerrarFormularioFlotante();
        OnContactoSeleccionadoChanged(ContactoSeleccionado);
        Mensaje = null;
    }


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


    protected override bool BusquedaPersonaEnCurso => base.BusquedaPersonaEnCurso || _consultaFichaCts is not null;

    protected override void InvalidarSeleccionPorEdicion()
    {
        if (_consultaFichaCts is not null)
        {
            _generacion++;
            CancelarConsultaFicha();
        }
    }

    protected override async Task SeleccionarSocioAsync(OpcionBusquedaSocio opcion)
    {
        if (!_puedeGestionarPersona || MostrarEditorContacto)
        {
            return;
        }

        CancelarConsultaFicha();
        if (!PuedeEditar)
        {
            return;
        }

        LimpiarResultado();
        MostrarDatosSensibles = false;
        Mensaje = null;
        Buscador.Texto = opcion.Identificacion;
        var generacion = ++_generacion;
        using var consulta = new CancellationTokenSource();
        _consultaFichaCts = consulta;
        var ct = consulta.Token;
        Ocupado = true;
        try
        {
            await ConsultarAsync(new Busca(opcion.TipoIdentificacion, opcion.Identificacion), generacion, ct);
            if (generacion == _generacion && Persona is { } encontrada && opcion.PersonaId.Length > 0
                && !string.Equals(encontrada.PersonaId, opcion.PersonaId, StringComparison.OrdinalIgnoreCase))
            {
                LimpiarResultado();
                PublicarAviso(TipoNotificacion.Advertencia, "La identidad de la persona cambió. Vuelva a buscarla.");
                return;
            }

            if (generacion == _generacion && Persona is { } persona && persona.SocioId.Length > 0)
            {
                var fila = await ObtenerFilaFichaAsync(persona, ct);
                if (generacion == _generacion && !ct.IsCancellationRequested)
                {
                    FilaFicha = fila;
                }
            }

            if (generacion == _generacion && Persona is { } ficha)
            {
                await CargarTiposRelacionAsync(ficha, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_consultaFichaCts, consulta))
            {
                _consultaFichaCts = null;
                Ocupado = false;
            }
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
            CerrarFormularioFlotanteAlExito();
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


    protected override Task AlConfirmarVerificacionAsync(string operacion, CancellationToken ct) =>
        _busquedaPendiente is { } busqueda ? RecargarConfirmadaAsync(busqueda, ct) : Task.CompletedTask;

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaFicha();
        _generacion++;
        _tiposRelacion = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (Canal.ComandoPendienteId is null)
        {
            _busquedaPendiente = null;
        }
    }

    protected override void AlLiberar()
    {
        base.AlLiberar();
        CancelarConsultaFicha();
        _generacion++;
    }

    private void CancelarConsultaFicha()
    {
        var anterior = Interlocked.Exchange(ref _consultaFichaCts, null);
        if (anterior is null)
        {
            return;
        }
        anterior.Cancel();
        Ocupado = false;
    }

    protected override void LimpiarFormulario()
    {
        Buscador.Texto = string.Empty;
        MostrarDatosSensibles = false;
        LimpiarResultado();
    }

    private void LimpiarResultado()
    {
        if (MostrarEditorContacto)
        {
            CerrarFormularioFlotanteAlExito();
        }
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
        Buscador.Texto = busqueda.Numero;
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
            if (generacion == _generacion && !ct.IsCancellationRequested)
            {
                PublicarAviso(TipoNotificacion.Error, "No se pudo consultar a la persona. Compruebe la conexión e intente nuevamente.");
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }
        }
    }


    private sealed record Busca(string Tipo, string Numero);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DocumentoFichaVisible), nameof(CorreoFichaVisible), nameof(CelularFichaVisible))]
    public partial bool MostrarDatosSensibles { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FechaIngresoFicha))]
    public partial FilaPadronSocio? FilaFicha { get; private set; }

    [RelayCommand]
    private void AlternarDatosSensibles() => MostrarDatosSensibles = !MostrarDatosSensibles;

    public string TipoPersonaFicha => Persona?.TipoPersona switch { "J" => "Persona jurídica", "N" => "Persona natural", _ => "—" };
    public string FechaNacimientoFicha => ValorVisible(Persona is { FechaNacimiento.Length: > 0 } p ? FechaVisible.Formatear(p.FechaNacimiento) : null);
    public string GeneroFicha => FormatearCatalogoTexto(Persona?.Genero);
    public string EstadoCivilFicha => FormatearCatalogoTexto(Persona?.EstadoCivil);
    public string NacionalidadFicha => ValorVisible(Persona?.Nacionalidad);
    public string NivelInstruccionFicha => FormatearCatalogoTexto(Persona?.NivelInstruccion);
    public string ActividadEconomicaFicha => FormatearCatalogoTexto(Persona?.ActividadEconomica);
    public string IngresoMensualFicha => Persona is { } p ? FormatosOperativos.FormatearDolares(p.IngresoMensualCentavos) : "—";
    public string CondicionPepFicha => Persona?.EsPep == true ? "Sí (PEP)" : Persona?.EsPep == false ? "No" : "No declarado";
    public string EmprendimientoFicha => Persona?.EnRegistroEmprendimiento == true ? "Sí" : Persona is not null ? "No" : "—";
    public bool TieneDireccionesFicha => Persona?.Direcciones.Count > 0;
    public bool SinDireccionesFicha => Persona is not null && Persona.Direcciones.Count == 0;
    public bool TieneContactosFicha => Persona?.Contactos.Count > 0;
    public bool SinContactosFicha => Persona is not null && Persona.Contactos.Count == 0;
    public string InicialesFicha => ObtenerIniciales(NombrePersona);
    public string InicialAvatarFicha => string.IsNullOrWhiteSpace(NombrePersona)
        ? "S"
        : char.ToUpperInvariant(NombrePersona.Trim()[0]).ToString();
    public string EstadoFicha => EtiquetaEstado(Persona?.EstadoSocio);
    public string TipoInsigniaFicha => TipoInsigniaEstado(Persona?.EstadoSocio);
    public string NumeroFicha => ValorVisible(Persona?.NumeroSocio);
    public string DocumentoFicha => Persona is { } p ? $"{EtiquetaDocumento(p.TipoIdentificacion)} · {p.Identificacion}" : "—";
    public string DocumentoFichaVisible => MostrarDatosSensibles ? DocumentoFicha : EnmascararDocumento(Persona?.TipoIdentificacion, Persona?.Identificacion);
    public string CorreoFicha => ContactoPrincipalFicha("EMAIL");
    public string CorreoFichaVisible => MostrarDatosSensibles ? CorreoFicha : EnmascararCorreo(CorreoFicha);
    public string CelularFicha => ContactoPrincipalFicha("CELULAR");
    public string CelularFichaVisible => MostrarDatosSensibles ? CelularFicha : EnmascararTelefono(CelularFicha);
    public string FechaIngresoFicha => FilaFicha?.FechaIngreso ?? "—";

    private async Task<FilaPadronSocio?> ObtenerFilaFichaAsync(PersonaResumen persona, CancellationToken ct)
    {
        var version = VersionSesion;
        try
        {
            using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>().ListarPadronSociosAsync(
                new ListarPadronSociosSolicitud { Busqueda = persona.Identificacion, Pagina = 1, TamanoPagina = 8 },
                deadline: Plazo(), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || !EsSesionVigente(version) || !ReferenceEquals(Persona, persona))
            {
                return null;
            }

            if (!respuesta.Exito)
            {
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return null;
            }

            return respuesta.Socios.FirstOrDefault(socio => socio.SocioId == persona.SocioId) is { } fila
                ? new FilaPadronSocio(fila)
                : null;
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && EsSesionVigente(version) && ReferenceEquals(Persona, persona))
            {
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }

            return null;
        }
    }

    private string ContactoPrincipalFicha(string tipo) => ValorVisible(Persona?.Contactos
        .FirstOrDefault(c => c.Principal && c.Tipo == tipo)?.Valor);

    private static string ValorVisible(string? valor) => string.IsNullOrWhiteSpace(valor) ? "—" : valor;
    private static string FormatearCatalogoTexto(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return "—";
        }

        var texto = valor.Trim().Replace('_', ' ').ToLowerInvariant();
        return $"{char.ToUpperInvariant(texto[0])}{texto[1..]}";
    }

    private static string EnmascararDocumento(string? tipo, string? numero)
    {
        if (string.IsNullOrWhiteSpace(numero))
        {
            return "—";
        }

        var limpio = numero.Trim();
        var visible = limpio.Length <= 4 ? limpio : string.Concat(new string('•', Math.Min(6, limpio.Length - 4)), limpio[^4..]);
        return $"{EtiquetaDocumento(tipo ?? string.Empty)}: {visible}";
    }

    private static string EnmascararCorreo(string correo)
    {
        if (string.IsNullOrWhiteSpace(correo) || correo == "—")
        {
            return "—";
        }

        var indiceArroba = correo.IndexOf('@');
        if (indiceArroba <= 1)
        {
            return correo;
        }

        return $"{correo[0]}••••{correo[indiceArroba..]}";
    }

    private static string EnmascararTelefono(string telefono)
    {
        if (string.IsNullOrWhiteSpace(telefono) || telefono == "—")
        {
            return "—";
        }

        var limpio = telefono.Trim();
        return limpio.Length <= 4 ? limpio : string.Concat(new string('•', Math.Min(6, limpio.Length - 4)), limpio[^4..]);
    }

    private static string ObtenerIniciales(string nombre) => PantallaSociosViewModel.ObtenerIniciales(nombre);
    private static string EtiquetaDocumento(string tipo) => PantallaSociosViewModel.EtiquetaDocumento(tipo);
    private static string EtiquetaEstado(string? estado) => PantallaSociosViewModel.EtiquetaEstado(estado);
    private static string TipoInsigniaEstado(string? estado) => PantallaSociosViewModel.TipoInsigniaEstado(estado);
}
