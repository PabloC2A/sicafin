using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Opción rotulada para un valor del contrato institucional.</summary>
public sealed record OpcionInstitucional<T>(string Texto, T Valor)
{
    /// <inheritdoc />
    public override string ToString() => Texto;
}

/// <summary>Configuración de institución, oficina y vínculo común.</summary>
public sealed partial class PantallaInstitucionViewModel : ObservableObject, IPantalla, IDisposable
{
    private readonly CanalServicio _canal;
    private Guid? _usuario;
    private const string OperacionAlta = "D13.ConfigurarInstitucion";
    private const string OperacionOficina = "D13.ActualizarOficina";
    private const string OperacionVinculo = "D13.CambiarVinculoComun";

    private Captura? _captura;
    private bool _hayVinculoVigente;
    private string _institucionId = string.Empty;
    private string _oficinaId = string.Empty;
    private int _generacion;
    private int _liberado;

    /// <summary>Inicializa la pantalla con el canal compartido.</summary>
    public PantallaInstitucionViewModel(CanalServicio canal)
    {
        _canal = canal ?? throw new ArgumentNullException(nameof(canal));
        _canal.EstadoCambiado += AlCambiarEstado;
    }

    /// <inheritdoc />
    public string Titulo => "Institución y oficinas";
    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";
    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d13.configurar_institucion_y_oficinas"];
    /// <summary>Se emite cuando la sesión deja de ser válida.</summary>
    public event Action<string?>? ErrorSesion;
    /// <summary>RUC de la caja.</summary>
    [ObservableProperty]
    public partial string Ruc { get; set; } = string.Empty;
    /// <summary>Denominación de la caja.</summary>
    [ObservableProperty]
    public partial string Denominacion { get; set; } = string.Empty;
    /// <summary>Número de resolución de la SEPS.</summary>
    [ObservableProperty]
    public partial string ResolucionSeps { get; set; } = string.Empty;
    /// <summary>Código opcional del catastro.</summary>
    [ObservableProperty]
    public partial string CodigoCatastro { get; set; } = string.Empty;
    /// <summary>Código opcional de la UAFE.</summary>
    [ObservableProperty]
    public partial string CodigoUafe { get; set; } = string.Empty;
    /// <summary>Teléfono institucional.</summary>
    [ObservableProperty]
    public partial string Telefono { get; set; } = string.Empty;
    /// <summary>Correo electrónico institucional.</summary>
    [ObservableProperty]
    public partial string CorreoElectronico { get; set; } = string.Empty;
    /// <summary>Código territorial de la parroquia.</summary>
    [ObservableProperty]
    public partial string ParroquiaId { get; set; } = string.Empty;
    /// <summary>Código de la oficina asignado por la SEPS.</summary>
    [ObservableProperty]
    public partial string CodigoSeps { get; set; } = string.Empty;
    /// <summary>Dirección de la oficina.</summary>
    [ObservableProperty]
    public partial string Direccion { get; set; } = string.Empty;
    /// <summary>Referencia opcional de la oficina.</summary>
    [ObservableProperty]
    public partial string Referencia { get; set; } = string.Empty;
    /// <summary>Entidad de referencia del vínculo.</summary>
    [ObservableProperty]
    public partial string EntidadReferencia { get; set; } = string.Empty;
    /// <summary>Documento que respalda el vínculo.</summary>
    [ObservableProperty]
    public partial string DocumentoLegal { get; set; } = string.Empty;
    /// <summary>Fecha de la resolución de la SEPS.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? FechaResolucion { get; set; }
    /// <summary>Fecha opcional de la actualización ante la UAFE.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? FechaUltimaActualizacionUafe { get; set; }
    /// <summary>Fecha límite de regularización.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? FechaLimiteRegularizacion { get; set; }
    /// <summary>Fecha de inicio del vínculo nuevo.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? VigenteDesde { get; set; }
    /// <summary>Fecha de cierre del vínculo anterior.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? FechaCierreAnterior { get; set; }
    /// <summary>Indica si la caja cuenta con seguro de depósitos.</summary>
    [ObservableProperty]
    public partial bool SeguroDepositos { get; set; }
    /// <summary>Indica si los asientos requieren aprobación.</summary>
    [ObservableProperty]
    public partial bool ExigeAprobacionAsiento { get; set; }
    /// <summary>Indica si el arqueo requiere testigo.</summary>
    [ObservableProperty]
    public partial bool ExigeTestigoArqueo { get; set; }
    /// <summary>Indica si la oficina exhibe la autorización.</summary>
    [ObservableProperty]
    public partial bool ExhibeAutorizacion { get; set; }
    /// <summary>Estado de la última consulta u operación.</summary>
    [ObservableProperty]
    public partial string? Mensaje { get; set; }
    /// <summary>Vigencias de los vínculos registrados.</summary>
    [ObservableProperty]
    public partial string MensajeHistorial { get; set; } = string.Empty;
    /// <summary>Indica si la consulta institucional está disponible.</summary>
    [ObservableProperty]
    public partial bool Consultado { get; set; }
    /// <summary>Indica si ya existe una institución registrada.</summary>
    [ObservableProperty]
    public partial bool Configurada { get; set; }
    /// <summary>Indica si una operación está en curso.</summary>
    [ObservableProperty]
    public partial bool Ocupado { get; set; }
    /// <summary>Opciones disponibles para TipoEntidad.</summary>
    public IReadOnlyList<OpcionInstitucional<TipoEntidadInstitucionContrato>> TiposEntidad { get; } =
    [
        new("Caja comunal", TipoEntidadInstitucionContrato.TipoEntidadInstitucionComunal),
        new("Caja de ahorro", TipoEntidadInstitucionContrato.TipoEntidadInstitucionAhorro),
    ];
    /// <summary>Opción seleccionada para TipoEntidad.</summary>
    [ObservableProperty]
    public partial OpcionInstitucional<TipoEntidadInstitucionContrato>? TipoEntidad { get; set; }
    /// <summary>Opciones disponibles para EstadoJuridico.</summary>
    public IReadOnlyList<OpcionInstitucional<EstadoJuridicoInstitucionContrato>> EstadosJuridicos { get; } =
    [
        new("Activa", EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionActiva),
        new("En liquidación", EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionEnLiquidacion),
        new("Liquidada", EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionLiquidada),
    ];
    /// <summary>Opción seleccionada para EstadoJuridico.</summary>
    [ObservableProperty]
    public partial OpcionInstitucional<EstadoJuridicoInstitucionContrato>? EstadoJuridico { get; set; }
    /// <summary>Opciones disponibles para EstadoRegularizacion.</summary>
    public IReadOnlyList<OpcionInstitucional<EstadoRegularizacionInstitucionContrato>> EstadosRegularizacion { get; } =
    [
        new("Constitución extraordinaria", EstadoRegularizacionInstitucionContrato.EstadoRegularizacionConstitucionExtraordinaria),
        new("Adecuación", EstadoRegularizacionInstitucionContrato.EstadoRegularizacionAdecuacion),
        new("Regularizada", EstadoRegularizacionInstitucionContrato.EstadoRegularizacionRegularizada),
    ];
    /// <summary>Opción seleccionada para EstadoRegularizacion.</summary>
    [ObservableProperty]
    public partial OpcionInstitucional<EstadoRegularizacionInstitucionContrato>? EstadoRegularizacion { get; set; }
    /// <summary>Opciones disponibles para ReglaSocioGarante.</summary>
    public IReadOnlyList<OpcionInstitucional<ReglaSocioGaranteContrato>> ReglasSocioGarante { get; } =
    [
        new("Rechazar baja", ReglaSocioGaranteContrato.ReglaSocioGaranteRechazarBaja),
        new("Retener ahorro", ReglaSocioGaranteContrato.ReglaSocioGaranteRetenerAhorro),
    ];
    /// <summary>Opción seleccionada para ReglaSocioGarante.</summary>
    [ObservableProperty]
    public partial OpcionInstitucional<ReglaSocioGaranteContrato>? ReglaSocioGarante { get; set; }
    /// <summary>Opciones disponibles para TipoVinculo.</summary>
    public IReadOnlyList<OpcionInstitucional<TipoVinculoComunContrato>> TiposVinculo { get; } =
    [
        new("Geográfico", TipoVinculoComunContrato.TipoVinculoComunGeografico),
        new("Gremio", TipoVinculoComunContrato.TipoVinculoComunGremio),
        new("Institución", TipoVinculoComunContrato.TipoVinculoComunInstitucion),
        new("Empleador", TipoVinculoComunContrato.TipoVinculoComunEmpleador),
        new("Familiar", TipoVinculoComunContrato.TipoVinculoComunFamiliar),
        new("Barrial", TipoVinculoComunContrato.TipoVinculoComunBarrial),
        new("Cooperativa que no es de ahorro y crédito", TipoVinculoComunContrato.TipoVinculoComunCooperativaNoAyc),
    ];
    /// <summary>Opción seleccionada para TipoVinculo.</summary>
    [ObservableProperty]
    public partial OpcionInstitucional<TipoVinculoComunContrato>? TipoVinculo { get; set; }


    /// <summary>Resumen de la institución y del vínculo consultado.</summary>
    [ObservableProperty]
    public partial string ResumenInstitucion { get; private set; } = string.Empty;

    /// <summary>Indica si se permite editar los formularios.</summary>
    public bool PuedeEditar => _usuario.HasValue && Consultado && !Ocupado && _canal.PuedeIniciarNuevaCaptura;

    /// <summary>Indica si la consulta devolvió una oficina editable.</summary>
    public bool PuedeEditarOficina => PuedeEditar && Configurada && _oficinaId.Length > 0;

    /// <summary>Indica si la consulta devolvió un vínculo vigente que se puede reemplazar.</summary>
    public bool PuedeCambiarVinculo => PuedeEditar && Configurada && _institucionId.Length > 0 && _hayVinculoVigente;

    private Captura? CapturaPendiente =>
        _captura is { } captura && _canal.ComandoPendienteId == captura.Id ? captura : null;

    /// <summary>Indica si la cuenta autenticada puede verificar la operación.</summary>
    public bool PuedeVerificar => !Ocupado && CapturaPendiente is { } captura && _usuario == captura.UsuarioId;

    /// <summary>Indica si debe ingresar la cuenta que inició la operación.</summary>
    public bool RequiereOtraCuenta => CapturaPendiente is { } captura && _usuario is { } usuario && captura.UsuarioId != usuario;

    private DateTime Plazo() => _canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15));

    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente() =>
        _canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    partial void OnOcupadoChanged(bool value) => ActualizarEstado();

    private void ActualizarEstado()
    {
        OnPropertyChanged(nameof(PuedeEditar));
        OnPropertyChanged(nameof(PuedeEditarOficina));
        OnPropertyChanged(nameof(PuedeCambiarVinculo));
        OnPropertyChanged(nameof(PuedeVerificar));
        OnPropertyChanged(nameof(RequiereOtraCuenta));
    }

    private void AlCambiarEstado()
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            ActualizarSiVigente();
        }
        else
        {
            Dispatcher.UIThread.Post(ActualizarSiVigente);
        }
    }

    private void ActualizarSiVigente()
    {
        if (Volatile.Read(ref _liberado) == 0)
        {
            ActualizarEstado();
        }
    }

    internal void CambiarUsuario(Guid? id)
    {
        _generacion++;
        CancelarLlamadas();
        _usuario = id;
        Consultado = false;
        Configurada = false;
        Mensaje = null;
        MensajeHistorial = ResumenInstitucion = string.Empty;
        _institucionId = _oficinaId = string.Empty;
        _hayVinculoVigente = false;
        Ruc = Denominacion = ResolucionSeps = CodigoCatastro = CodigoUafe = Telefono = CorreoElectronico = string.Empty;
        ParroquiaId = CodigoSeps = Direccion = Referencia = string.Empty;
        FechaResolucion = FechaUltimaActualizacionUafe = FechaLimiteRegularizacion = null;
        SeguroDepositos = ExigeAprobacionAsiento = ExigeTestigoArqueo = ExhibeAutorizacion = false;
        TipoEntidad = null;
        EstadoJuridico = null;
        EstadoRegularizacion = null;
        ReglaSocioGarante = null;
        LimpiarVinculo();
        Ocupado = false;
        ActualizarEstado();
    }

    private void CancelarLlamadas()
    {
        ConsultarCommand.Cancel();
        ConfigurarCommand.Cancel();
        ActualizarOficinaCommand.Cancel();
        CambiarVinculoCommand.Cancel();
        VerificarCommand.Cancel();
    }

    private void LimpiarVinculo()
    {
        TipoVinculo = null;
        EntidadReferencia = DocumentoLegal = string.Empty;
        VigenteDesde = FechaCierreAnterior = null;
    }

    private static string FechaIso(DateTimeOffset? fecha) =>
        fecha?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (Ocupado || !_usuario.HasValue || _canal.VerificacionPendiente)
        {
            return;
        }

        var generacion = _generacion;
        Ocupado = true;
        try
        {
            await ConsultarInternoAsync(generacion, ct);
        }
        finally
        {
            if (generacion == _generacion)
            {
                Ocupado = false;
            }
        }
    }

    private async Task ConsultarInternoAsync(int generacion, CancellationToken ct, string? operacion = null)
    {
        try
        {
            using var llamada = Cliente().ObtenerConfiguracionInstitucionalAsync(
                new ObtenerConfiguracionInstitucionalSolicitud(), deadline: Plazo(), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (generacion != _generacion)
            {
                return;
            }

            if (!respuesta.Exito)
            {
                MostrarError(respuesta.Error);
                return;
            }

            AplicarConsulta(respuesta, operacion);
        }
        catch (RpcException error)
        {
            if (generacion == _generacion)
            {
                MostrarMensaje(error.Trailers.GetValue("codigo-error"), error.Status.Detail);
            }
        }
    }

    private void AplicarConsulta(ObtenerConfiguracionInstitucionalRespuesta respuesta, string? operacion)
    {
        if (!respuesta.Configurada)
        {
            Consultado = true;
            Configurada = false;
            _institucionId = _oficinaId = string.Empty;
            _hayVinculoVigente = false;
            MensajeHistorial = "Sin vínculos registrados.";
            Mensaje = "Ingrese los datos para configurar la caja.";
            return;
        }

        if (respuesta.Institucion is not { } institucion)
        {
            Mensaje = "El servidor indicó que la caja está configurada sin devolver sus datos. Consulte nuevamente.";
            return;
        }

        var oficina = respuesta.Oficina;
        var vinculo = respuesta.VinculoVigente;
        _institucionId = institucion.InstitucionId;
        _oficinaId = oficina?.OficinaId ?? string.Empty;
        _hayVinculoVigente = vinculo is not null;

        Ruc = institucion.Ruc;
        Denominacion = institucion.Denominacion;
        ResolucionSeps = institucion.ResolucionSeps;
        if (operacion != OperacionVinculo && oficina is not null)
        {
            ParroquiaId = oficina.ParroquiaId;
            CodigoSeps = oficina.CodigoSeps;
            Direccion = oficina.Direccion;
            Referencia = oficina.Referencia;
            ExhibeAutorizacion = oficina.ExhibeAutorizacion;
        }

        if (operacion != OperacionOficina)
        {
            LimpiarVinculo();
        }

        var tipoCaja = TiposEntidad.FirstOrDefault(opcion => opcion.Valor == institucion.TipoEntidad)?.Texto;
        var textoVinculo = vinculo is null ? "Sin vínculo vigente devuelto por el servidor" : NombreVinculo(vinculo.Tipo);
        ResumenInstitucion = $"{Denominacion} · RUC {Ruc}\n{tipoCaja} · Resolución SEPS {ResolucionSeps}\nVínculo vigente: {textoVinculo}";
        MensajeHistorial = respuesta.HistorialVinculos.Count == 0
            ? "Sin vínculos registrados."
            : string.Join(Environment.NewLine, respuesta.HistorialVinculos.Select(v =>
                $"{NombreVinculo(v.Tipo)} · {v.EntidadReferencia} · {v.VigenteDesde} a "
                + (v.VigenteHasta.Length == 0 ? "la actualidad" : v.VigenteHasta)));
        Consultado = Configurada = true;
        Mensaje = oficina is null || vinculo is null
            ? "El servidor devolvió una configuración sin oficina o sin vínculo vigente. Esas actualizaciones requieren los datos registrados."
            : null;
    }

    private string NombreVinculo(TipoVinculoComunContrato tipo) =>
        TiposVinculo.FirstOrDefault(opcion => opcion.Valor == tipo)?.Texto ?? "Tipo por identificar";

    private VinculoComunDatosContrato CrearVinculo() => new()
    {
        Tipo = TipoVinculo!.Valor,
        EntidadReferencia = EntidadReferencia.Trim(),
        DocumentoLegal = DocumentoLegal.Trim(),
        VigenteDesde = FechaIso(VigenteDesde),
    };

    [RelayCommand]
    private Task ConfigurarAsync(CancellationToken ct)
    {
        if (!PuedeEditar || Configurada)
        {
            return Task.CompletedTask;
        }

        if (Ruc.Trim().Length != 13 || !Ruc.Trim().All(char.IsAsciiDigit))
        {
            Mensaje = "Ingrese los 13 dígitos del RUC de la caja.";
            return Task.CompletedTask;
        }

        if (TipoEntidad is null || EstadoJuridico is null || EstadoRegularizacion is null || ReglaSocioGarante is null
            || FechaResolucion is null || FechaLimiteRegularizacion is null
            || new[] { Denominacion, ResolucionSeps, Telefono, CorreoElectronico }.Any(string.IsNullOrWhiteSpace))
        {
            Mensaje = "Complete los datos de la caja, incluidas las fechas de resolución y de regularización.";
            return Task.CompletedTask;
        }

        if (new[] { ParroquiaId, CodigoSeps, Direccion }.Any(string.IsNullOrWhiteSpace))
        {
            Mensaje = "Ingrese el código de parroquia, el código SEPS y la dirección de la oficina.";
            return Task.CompletedTask;
        }

        if (!ValidarVinculo())
        {
            return Task.CompletedTask;
        }

        var solicitud = new ConfigurarInstitucionSolicitud
        {
            Institucion = new InstitucionDatosContrato
            {
                Ruc = Ruc.Trim(),
                Denominacion = Denominacion.Trim(),
                TipoEntidad = TipoEntidad.Valor,
                ResolucionSeps = ResolucionSeps.Trim(),
                FechaResolucion = FechaIso(FechaResolucion),
                CodigoCatastro = CodigoCatastro.Trim(),
                CodigoUafe = CodigoUafe.Trim(),
                FechaUltimaActualizacionUafe = FechaIso(FechaUltimaActualizacionUafe),
                EstadoJuridico = EstadoJuridico.Valor,
                EstadoRegularizacion = EstadoRegularizacion.Valor,
                FechaLimiteRegularizacion = FechaIso(FechaLimiteRegularizacion),
                SeguroDepositos = SeguroDepositos,
                Telefono = Telefono.Trim(),
                CorreoElectronico = CorreoElectronico.Trim(),
                ReglaSocioGarante = ReglaSocioGarante.Valor,
                ExigeAprobacionAsiento = ExigeAprobacionAsiento,
                ExigeTestigoArqueo = ExigeTestigoArqueo,
            },
            Oficina = new OficinaDatosContrato
            {
                ParroquiaId = ParroquiaId.Trim(),
                CodigoSeps = CodigoSeps.Trim(),
                Direccion = Direccion.Trim(),
                Referencia = Referencia.Trim(),
                ExhibeAutorizacion = ExhibeAutorizacion,
            },
            VinculoComun = CrearVinculo(),
        };
        return EjecutarAsync(OperacionAlta, async (id, token) =>
        {
            solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
            using var llamada = Cliente().ConfigurarInstitucionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            return new Respuesta(respuesta.Exito, respuesta.Error);
        }, ct);
    }

    [RelayCommand]
    private Task ActualizarOficinaAsync(CancellationToken ct)
    {
        if (!PuedeEditarOficina)
        {
            return Task.CompletedTask;
        }

        if (string.IsNullOrWhiteSpace(Direccion))
        {
            Mensaje = "Ingrese la dirección de la oficina.";
            return Task.CompletedTask;
        }

        var solicitud = new ActualizarOficinaSolicitud
        {
            OficinaId = _oficinaId,
            ParroquiaId = ParroquiaId.Trim(),
            Direccion = Direccion.Trim(),
            Referencia = Referencia.Trim(),
            ExhibeAutorizacion = ExhibeAutorizacion,
        };
        return EjecutarAsync(OperacionOficina, async (id, token) =>
        {
            solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
            using var llamada = Cliente().ActualizarOficinaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            return new Respuesta(respuesta.Exito, respuesta.Error);
        }, ct);
    }

    [RelayCommand]
    private Task CambiarVinculoAsync(CancellationToken ct)
    {
        if (!PuedeCambiarVinculo || !ValidarVinculo())
        {
            return Task.CompletedTask;
        }

        if (FechaCierreAnterior is null)
        {
            Mensaje = "Seleccione la fecha de cierre del vínculo anterior.";
            return Task.CompletedTask;
        }

        var solicitud = new CambiarVinculoComunSolicitud
        {
            InstitucionId = _institucionId,
            FechaCierreAnterior = FechaIso(FechaCierreAnterior),
            NuevoVinculo = CrearVinculo(),
        };
        return EjecutarAsync(OperacionVinculo, async (id, token) =>
        {
            solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
            using var llamada = Cliente().CambiarVinculoComunAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            return new Respuesta(respuesta.Exito, respuesta.Error);
        }, ct);
    }

    private bool ValidarVinculo()
    {
        if (TipoVinculo is not null && VigenteDesde.HasValue && !string.IsNullOrWhiteSpace(DocumentoLegal))
        {
            return true;
        }

        Mensaje = "Seleccione el tipo y el inicio de vigencia e ingrese el documento legal del vínculo.";
        return false;
    }

    private async Task EjecutarAsync(string operacion, Func<Guid, CancellationToken, Task<Respuesta>> enviar, CancellationToken ct)
    {
        if (_usuario is not { } propietario || !_canal.IntentarTomarCapturaPantalla())
        {
            Mensaje = "Hay otra operación en curso. Intente nuevamente cuando termine.";
            return;
        }

        var captura = new Captura(Guid.CreateVersion7(), operacion, propietario, enviar);
        _captura = captura;
        var generacion = _generacion;
        Ocupado = true;
        Mensaje = null;
        try
        {
            var resultado = await _canal.EjecutarComandoEscritura(
                captura.Id, enviar, (id, token) => ConsultarResultadoAsync(captura, id, reenviar: false, token), ct);
            if (generacion == _generacion)
            {
                await ProcesarResultadoAsync(resultado, captura, generacion, ct);
            }
        }
        finally
        {
            FinalizarCaptura(generacion);
        }
    }

    [RelayCommand]
    private async Task VerificarAsync(CancellationToken ct)
    {
        if (!PuedeVerificar || CapturaPendiente is not { } captura || !_canal.IntentarTomarCapturaPantalla())
        {
            return;
        }

        var generacion = _generacion;
        Ocupado = true;
        try
        {
            var resultado = await _canal.VerificarComandoPendiente(
                (id, token) => ConsultarResultadoAsync(captura, id, reenviar: true, token), ct);
            if (generacion == _generacion)
            {
                await ProcesarResultadoAsync(resultado, captura, generacion, ct);
            }
        }
        finally
        {
            FinalizarCaptura(generacion);
        }
    }

    private void FinalizarCaptura(int generacion)
    {
        _canal.LiberarCapturaPantalla();
        if (CapturaPendiente is null)
        {
            _captura = null;
        }

        if (generacion == _generacion)
        {
            Ocupado = false;
        }
    }

    private async Task<Respuesta?> ConsultarResultadoAsync(Captura captura, Guid id, bool reenviar, CancellationToken ct)
    {
        var cliente = _canal.Cliente<ServicioComun.ServicioComunClient>();
        using var llamada = cliente.ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = id.ToString("D") } },
            deadline: Plazo(), cancellationToken: ct);
        var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
        if (respuesta.Error is not null || id != captura.Id)
        {
            return null;
        }

        if (respuesta.Encontrado)
        {
            return respuesta.Operacion == captura.Operacion ? new Respuesta(true, null) : null;
        }

        // El usuario eligió recuperar la operación. El mismo identificador permite al servidor
        // reconocer un envío previo y conservar un único resultado, incluso si la respuesta se perdió.
        return reenviar ? await captura.Enviar(id, ct).ConfigureAwait(false) : null;
    }

    private async Task ProcesarResultadoAsync(
        ResultadoComandoEscritura<Respuesta> resultado, Captura captura, int generacion, CancellationToken ct)
    {
        if (resultado.Estado != EstadoComandoEscritura.Confirmado || resultado.Valor is not { } respuesta)
        {
            MostrarMensaje(resultado.CodigoError, resultado.Mensaje);
            return;
        }

        if (!respuesta.Exito)
        {
            MostrarError(respuesta.Error);
            return;
        }

        Consultado = false;
        await ConsultarInternoAsync(generacion, ct, captura.Operacion);
        if (generacion == _generacion)
        {
            Mensaje = Consultado
                ? Mensaje is null ? "Operación confirmada." : $"Operación confirmada. {Mensaje}"
                : $"El servidor confirmó la operación. Consulte para actualizar los datos. {Mensaje}";
        }
    }

    private void MostrarError(Error? error) => MostrarMensaje(error?.Codigo, error?.Mensaje);

    private void MostrarMensaje(string? codigo, string? mensaje)
    {
        if (codigo is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA")
        {
            ErrorSesion?.Invoke(codigo);
            return;
        }

        Mensaje = string.IsNullOrWhiteSpace(mensaje) ? "No se pudo completar la operación. Compruebe la conexión." : mensaje;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberado, 1) == 0)
        {
            _generacion++;
            CancelarLlamadas();
            _canal.EstadoCambiado -= AlCambiarEstado;
            GC.SuppressFinalize(this);
        }
    }

    private sealed record Respuesta(bool Exito, Error? Error);

    private sealed record Captura(
        Guid Id, string Operacion, Guid UsuarioId, Func<Guid, CancellationToken, Task<Respuesta>> Enviar);
}
