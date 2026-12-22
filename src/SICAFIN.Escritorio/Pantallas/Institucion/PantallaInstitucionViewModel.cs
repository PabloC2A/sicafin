using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Opción rotulada para un valor del contrato institucional.</summary>
public sealed record OpcionInstitucional<T>(string Texto, T Valor)
{
    /// <inheritdoc />
    public override string ToString() => Texto;
}

/// <summary>Configuración de institución, oficina y vínculo común.</summary>
public sealed partial class PantallaInstitucionViewModel : PantallaEscrituraViewModel, IPantalla
{
    private readonly CanalServicio _canal;
    private const string OperacionAlta = "D13.ConfigurarInstitucion";
    private const string OperacionOficina = "D13.ActualizarOficina";
    private const string OperacionVinculo = "D13.CambiarVinculoComun";

    private bool _hayVinculoVigente;
    private string _institucionId = string.Empty;
    private string _oficinaId = string.Empty;
    private int _generacion;
    private bool _consultaExitosa;

    /// <summary>Inicializa la pantalla con el canal compartido.</summary>
    public PantallaInstitucionViewModel(CanalServicio canal) : base(canal)
    {
        _canal = canal;
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(CapturaHabilitada) or nameof(Ocupado) or nameof(Consultado) or nameof(Configurada))
            {
                ActualizarEstado();
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Institución y oficinas";
    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";
    /// <inheritdoc />
    public IReadOnlyList<string> Permisos => [];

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
    public partial bool ExigeAprobacionAsiento { get; set; } = true;
    /// <summary>Indica si el arqueo requiere testigo.</summary>
    [ObservableProperty]
    public partial bool ExigeTestigoArqueo { get; set; } = true;
    /// <summary>Indica si la oficina exhibe la autorización.</summary>
    [ObservableProperty]
    public partial bool ExhibeAutorizacion { get; set; }
    /// <summary>Vigencias de los vínculos registrados.</summary>
    [ObservableProperty]
    public partial string MensajeHistorial { get; set; } = string.Empty;
    /// <summary>Indica si la consulta institucional está disponible.</summary>
    [ObservableProperty]
    public partial bool Consultado { get; set; }
    /// <summary>Indica si ya existe una institución registrada.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarFormularioVinculo))]
    public partial bool Configurada { get; set; }
    /// <summary>Indica si una operación está en curso.</summary>
    [ObservableProperty]
    public partial bool Consultando { get; set; }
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

    [ObservableProperty]
    public partial string TextoOficinaFicha { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string TextoCodigoSepsOficinaFicha { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string TextoVinculoVigenteFicha { get; private set; } = string.Empty;

    /// <summary>Datos rotulados de la ficha y del historial.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DatoInstitucionalVisible> Ficha { get; private set; } = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneHistorial))]
    public partial IReadOnlyList<VinculoInstitucionalVisible> Historial { get; private set; } = [];
    /// <summary>Paginador de ocho vínculos por página.</summary>
    public PaginadorLista<VinculoInstitucionalVisible> PaginadorHistorial { get; } = new();
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarFormularioVinculo))]
    public partial bool MostrarCambioVinculo { get; set; }
    [ObservableProperty]
    public partial OpcionParroquiaCatalogo? ParroquiaOficina { get; set; }
    [ObservableProperty]
    public partial string DireccionOficina { get; set; } = string.Empty;
    [ObservableProperty]
    public partial string ReferenciaOficina { get; set; } = string.Empty;
    [ObservableProperty]
    public partial bool AutorizacionOficina { get; set; }

    [RelayCommand]
    private void AbrirOficina()
    {
        if (!PuedeEditarOficina)
        {
            return;
        }

        ParroquiaOficina = ParroquiasDisponibles.FirstOrDefault(x => x.ParroquiaId == ParroquiaId);
        DireccionOficina = Direccion;
        ReferenciaOficina = Referencia;
        AutorizacionOficina = ExhibeAutorizacion;
        AbrirModalFlotante(new FormularioOficinaInstitucional(this), 720);
    }

    [RelayCommand]
    private void AbrirCambioVinculo()
    {
        if (!PuedeCambiarVinculo)
        {
            return;
        }

        LimpiarVinculo();
        MostrarCambioVinculo = false;
        AbrirModalFlotante(new FormularioVinculoInstitucional(this), 720);
    }

    [RelayCommand]
    private void CancelarCambioVinculo()
    {
        if (Ocupado)
        {
            return;
        }

        LimpiarVinculo();
        MostrarCambioVinculo = false;
        CerrarFormularioFlotanteAlExito();
    }

    partial void OnHistorialChanged(IReadOnlyList<VinculoInstitucionalVisible> value) =>
        PaginadorHistorial.RefrescarFuente(value);

    public bool TieneHistorial => Historial.Count > 0;

    /// <summary>Indica si se muestra la captura inicial o un cambio solicitado.</summary>
    public bool MostrarFormularioVinculo => !Configurada || MostrarCambioVinculo;

    /// <summary>Indica si se puede consultar la configuración.</summary>
    public bool PuedeConsultar => !Ocupado && !Consultando && CapturaHabilitada;

    /// <summary>Indica si se permite editar los formularios.</summary>
    public override bool PuedeEditar => UsuarioActualId.HasValue && Consultado && !Consultando && base.PuedeEditar;

    /// <summary>Indica si la consulta devolvió una oficina editable.</summary>
    public bool PuedeEditarOficina => PuedeEditar && Configurada && _oficinaId.Length > 0;

    /// <summary>Indica si la consulta devolvió un vínculo vigente que se puede reemplazar.</summary>
    public bool PuedeCambiarVinculo => PuedeEditar && Configurada && _institucionId.Length > 0 && _hayVinculoVigente;

    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente() =>
        _canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();

    partial void OnConsultandoChanged(bool value) => ActualizarEstado();

    private void ActualizarEstado()
    {
        OnPropertyChanged(nameof(PuedeConsultar));
        OnPropertyChanged(nameof(PuedeEditar));
        OnPropertyChanged(nameof(PuedeEditarOficina));
        OnPropertyChanged(nameof(PuedeCambiarVinculo));
    }

    /// <inheritdoc />
    protected override void AlCambiarUsuario()
    {
        ParroquiasDisponibles = [];
        ConsultarCommand.Cancel();
    }

    /// <inheritdoc />
    protected override void AlLiberar()
    {
        ConsultarCommand.Cancel();
        base.AlLiberar();
    }

    /// <inheritdoc />
    protected override void LimpiarFormulario()
    {
        ParroquiaSeleccionada = null;
        _generacion++;
        ConsultarCommand.Cancel();
        Consultado = false;
        Configurada = false;
        ErrorConsultaInstitucional = string.Empty;
        MensajeHistorial = ResumenInstitucion = TextoOficinaFicha = TextoCodigoSepsOficinaFicha = TextoVinculoVigenteFicha = string.Empty;
        Ficha = [];
        Historial = [];
        MostrarCambioVinculo = false;
        ParroquiaOficina = null;
        DireccionOficina = ReferenciaOficina = string.Empty;
        AutorizacionOficina = false;
        _institucionId = _oficinaId = string.Empty;
        _hayVinculoVigente = false;
        Ruc = Denominacion = ResolucionSeps = CodigoCatastro = CodigoUafe = Telefono = CorreoElectronico = string.Empty;
        ParroquiaId = CodigoSeps = Direccion = Referencia = string.Empty;
        FechaResolucion = FechaUltimaActualizacionUafe = FechaLimiteRegularizacion = null;
        SeguroDepositos = ExhibeAutorizacion = false;
        ExigeAprobacionAsiento = ExigeTestigoArqueo = true;
        TipoEntidad = null;
        EstadoJuridico = null;
        EstadoRegularizacion = null;
        ReglaSocioGarante = null;
        LimpiarVinculo();
        Consultando = false;
        ActualizarEstado();
    }

    /// <inheritdoc />
    protected override async Task AlConfirmarVerificacionAsync(string operacion, CancellationToken ct)
    {
        var generacion = _generacion;
        await ConsultarInternoAsync(generacion, ct, operacion);
        if (generacion == _generacion)
        {
            PublicarAviso(_consultaExitosa ? TipoNotificacion.Exito : TipoNotificacion.Advertencia, _consultaExitosa
                ? Mensaje is null ? "Operación confirmada." : $"Operación confirmada. {Mensaje}"
                : ($"El servidor confirmó la operación. Consulte para actualizar los datos. {Mensaje}").TrimEnd());
        }
    }

    private void LimpiarVinculo()
    {
        TipoVinculo = null;
        EntidadReferencia = DocumentoLegal = string.Empty;
        VigenteDesde = FechaCierreAnterior = null;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorConsultaInstitucional))]
    public partial string ErrorConsultaInstitucional { get; private set; } = string.Empty;

    public bool HayErrorConsultaInstitucional => !string.IsNullOrWhiteSpace(ErrorConsultaInstitucional);

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (Ocupado || Consultando || !UsuarioActualId.HasValue || _canal.VerificacionPendiente)
        {
            return;
        }

        var generacion = _generacion;
        ErrorConsultaInstitucional = string.Empty;
        Consultando = true;
        try
        {
            await ConsultarInternoAsync(generacion, ct);
        }
        finally
        {
            if (generacion == _generacion)
            {
                Consultando = false;
            }
        }
    }

    private async Task ConsultarInternoAsync(int generacion, CancellationToken ct, string? operacion = null)
    {
        _consultaExitosa = false;
        try
        {
            using var llamada = Cliente().ObtenerConfiguracionInstitucionalAsync(
                new ObtenerConfiguracionInstitucionalSolicitud(), deadline: Plazo(), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || generacion != _generacion)
            {
                return;
            }

            if (!respuesta.Exito)
            {
                NotificarErrorConsulta(respuesta.Error?.Codigo, respuesta.Error?.Mensaje, operacion);
                return;
            }

            AplicarConsulta(respuesta, operacion);
            _consultaExitosa = !respuesta.Configurada || respuesta.Institucion is not null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested || generacion != _generacion)
        {
            // Consulta cancelada por cambio de sesión o reemplazo.
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && generacion == _generacion)
            {
                var codigo = error.Trailers.GetValue("codigo-error") ?? (error.StatusCode switch
                {
                    StatusCode.Unauthenticated => "E-SEG-SESION",
                    StatusCode.PermissionDenied => "E-SEG-PERMISO-DENEGADO",
                    _ => null,
                });
                var mensaje = error.StatusCode switch
                {
                    StatusCode.Unauthenticated => "La sesión expiró o no es válida. Inicie sesión nuevamente.",
                    StatusCode.PermissionDenied => "No tiene permisos para consultar la configuración institucional.",
                    StatusCode.Unavailable or StatusCode.DeadlineExceeded => "No se pudo conectar con el servidor para consultar la configuración institucional.",
                    _ => "No se pudo consultar la configuración institucional. Intente nuevamente.",
                };
                if (error.StatusCode is StatusCode.Unauthenticated or StatusCode.PermissionDenied &&
                    codigo is not ("E-SEG-SESION" or "E-SEG-SESION-VENCIDA" or "E-SEG-PERMISO" or "E-SEG-PERMISO-DENEGADO"))
                {
                    LimpiarFormulario();
                }
                NotificarErrorConsulta(codigo, mensaje, operacion);
            }
        }
    }

    private void NotificarErrorConsulta(string? codigo, string? mensaje, string? operacion)
    {
        if (EsErrorAcceso(codigo))
        {
            LimpiarFormulario();
        }

        if (operacion is not null || codigo is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA")
        {
            MostrarMensaje(codigo, mensaje);
            return;
        }

        ErrorConsultaInstitucional = string.IsNullOrWhiteSpace(mensaje)
            ? "No se pudo consultar la configuración institucional."
            : mensaje;
    }

    private void AplicarConsulta(ObtenerConfiguracionInstitucionalRespuesta respuesta, string? operacion)
    {
        if (!respuesta.Configurada)
        {
            Consultado = true;
            Configurada = false;
            _institucionId = _oficinaId = string.Empty;
            TextoOficinaFicha = TextoCodigoSepsOficinaFicha = TextoVinculoVigenteFicha = string.Empty;
            Ficha = [];
            Historial = [];
            MostrarCambioVinculo = false;
            _hayVinculoVigente = false;
            MensajeHistorial = "Sin vínculos registrados.";
            PublicarAviso(TipoNotificacion.Informacion, "Ingrese los datos para configurar la caja.");
            return;
        }

        if (respuesta.Institucion is not { } institucion)
        {
            PublicarAviso(TipoNotificacion.Error, "El servidor indicó que la caja está configurada sin devolver sus datos. Consulte nuevamente.");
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
        TipoEntidad = TiposEntidad.FirstOrDefault(opcion => opcion.Valor == institucion.TipoEntidad);
        EstadoJuridico = EstadosJuridicos.FirstOrDefault(opcion => opcion.Valor == institucion.EstadoJuridico);
        EstadoRegularizacion = EstadosRegularizacion.FirstOrDefault(opcion => opcion.Valor == institucion.EstadoRegularizacion);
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
        static string Visible(string? valor) => string.IsNullOrWhiteSpace(valor) ? "No registrado" : valor;
        static string SiNo(bool valor) => valor ? "Sí" : "No";
        TextoOficinaFicha = oficina is null ? "No registrada" : Visible(oficina.Direccion);
        TextoCodigoSepsOficinaFicha = Visible(oficina?.CodigoSeps);
        TextoVinculoVigenteFicha = textoVinculo;
        Ficha =
        [
            new("Denominación", Visible(institucion.Denominacion)),
            new("RUC", Visible(institucion.Ruc)),
            new("Tipo de entidad", tipoCaja ?? "Tipo por identificar"),
            new("Resolución SEPS", Visible(institucion.ResolucionSeps)),
            new("Fecha de resolución", Visible(FechaVisible.Formatear(institucion.FechaResolucion))),
            new("Estado jurídico", EstadosJuridicos.FirstOrDefault(x => x.Valor == institucion.EstadoJuridico)?.Texto ?? "Estado por identificar"),
            new("Regularización", EstadosRegularizacion.FirstOrDefault(x => x.Valor == institucion.EstadoRegularizacion)?.Texto ?? "Estado por identificar"),
            new("Fecha límite de regularización", Visible(FechaVisible.Formatear(institucion.FechaLimiteRegularizacion))),
            new("Código de catastro", Visible(institucion.CodigoCatastro)),
            new("Código UAFE", Visible(institucion.CodigoUafe)),
            new("Última actualización UAFE", Visible(FechaVisible.Formatear(institucion.FechaUltimaActualizacionUafe))),
            new("Teléfono", Visible(institucion.Telefono)),
            new("Correo electrónico", Visible(institucion.CorreoElectronico)),
            new("Seguro de depósitos", SiNo(institucion.SeguroDepositos)),
            new("Regla de socio garante", ReglasSocioGarante.FirstOrDefault(x => x.Valor == institucion.ReglaSocioGarante)?.Texto ?? "Regla por identificar"),
            new("Aprobación de asientos", SiNo(institucion.ExigeAprobacionAsiento)),
            new("Testigo en arqueo", SiNo(institucion.ExigeTestigoArqueo)),
            new("Oficina", oficina is null ? "No registrada" : Visible(oficina.Direccion)),
            new("Código SEPS de oficina", Visible(oficina?.CodigoSeps)),
            new("Código territorial de parroquia", Visible(oficina?.ParroquiaId)),
            new("Referencia de oficina", Visible(oficina?.Referencia)),
            new("Autorización exhibida", oficina is null ? "No registrado" : SiNo(oficina.ExhibeAutorizacion)),
            new("Vínculo vigente", textoVinculo),
            new("Entidad de referencia", Visible(vinculo?.EntidadReferencia)),
            new("Documento legal", Visible(vinculo?.DocumentoLegal)),
            new("Inicio de vínculo", vinculo is null ? "No registrado" : Visible(FechaVisible.Formatear(vinculo.VigenteDesde))),
        ];
        Historial = respuesta.HistorialVinculos.Select(v => new VinculoInstitucionalVisible(
            NombreVinculo(v.Tipo), Visible(v.EntidadReferencia), Visible(v.DocumentoLegal),
            Visible(FechaVisible.Formatear(v.VigenteDesde)),
            v.VigenteHasta.Length == 0 ? "Vigente" : FechaVisible.Formatear(v.VigenteHasta))).ToArray();
        if (operacion == OperacionVinculo)
        {
            MostrarCambioVinculo = false;
        }

        MensajeHistorial = respuesta.HistorialVinculos.Count == 0
            ? "Sin vínculos registrados."
            : string.Join(Environment.NewLine, respuesta.HistorialVinculos.Select(v =>
                $"{NombreVinculo(v.Tipo)} · {v.EntidadReferencia} · {FechaVisible.Formatear(v.VigenteDesde)} a "
                + (v.VigenteHasta.Length == 0 ? "la actualidad" : FechaVisible.Formatear(v.VigenteHasta))));
        Consultado = Configurada = true;
        if (oficina is null || vinculo is null)
        {
            PublicarAviso(TipoNotificacion.Advertencia,
                "El servidor devolvió una configuración sin oficina o sin vínculo vigente. Esas actualizaciones requieren los datos registrados.");
        }
        else
        {
            Mensaje = null;
        }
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
            PublicarAviso(TipoNotificacion.Error, "Ingrese los 13 dígitos del RUC de la caja.");
            return Task.CompletedTask;
        }

        if (TipoEntidad is null || EstadoJuridico is null || EstadoRegularizacion is null || ReglaSocioGarante is null
            || FechaResolucion is null || FechaLimiteRegularizacion is null
            || new[] { Denominacion, ResolucionSeps, Telefono, CorreoElectronico }.Any(string.IsNullOrWhiteSpace))
        {
            PublicarAviso(TipoNotificacion.Error, "Complete los datos de la caja, incluidas las fechas de resolución y de regularización.");
            return Task.CompletedTask;
        }

        if (string.IsNullOrWhiteSpace(ParroquiaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione la parroquia de la oficina.");
            return Task.CompletedTask;
        }

        if (new[] { CodigoSeps, Direccion }.Any(string.IsNullOrWhiteSpace))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el código SEPS y la dirección de la oficina.");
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

        if (ParroquiaOficina is null)
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione la parroquia de la oficina.");
            return Task.CompletedTask;
        }

        if (string.IsNullOrWhiteSpace(DireccionOficina))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la dirección de la oficina.");
            return Task.CompletedTask;
        }

        var solicitud = new ActualizarOficinaSolicitud
        {
            OficinaId = _oficinaId,
            ParroquiaId = ParroquiaOficina.ParroquiaId,
            Direccion = DireccionOficina.Trim(),
            Referencia = ReferenciaOficina.Trim(),
            ExhibeAutorizacion = AutorizacionOficina,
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
            PublicarAviso(TipoNotificacion.Error, "Seleccione la fecha de cierre del vínculo anterior.");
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

        PublicarAviso(TipoNotificacion.Error, "Seleccione el tipo y el inicio de vigencia e ingrese el documento legal del vínculo.");
        return false;
    }

    private async Task EjecutarAsync(string operacion, Func<Guid, CancellationToken, Task<Respuesta>> enviar, CancellationToken ct)
    {
        var confirmada = false;
        var generacion = _generacion;
        await EjecutarEscrituraAsync(operacion, enviar,
            respuesta => respuesta.Exito ? null : respuesta.Error ?? new Error { Mensaje = "No se pudo completar la operación." },
            _ => confirmada = true, ct);
        if (confirmada && generacion == _generacion)
        {
            if (operacion is OperacionOficina or OperacionVinculo)
            {
                CerrarFormularioFlotanteAlExito();
            }

            ErrorConsultaInstitucional = string.Empty;
            Consultando = true;
            try
            {
                await ConsultarInternoAsync(generacion, ct, operacion);
                if (generacion == _generacion)
                {
                    PublicarAviso(_consultaExitosa ? TipoNotificacion.Exito : TipoNotificacion.Advertencia, _consultaExitosa
                        ? Mensaje is null ? "Operación confirmada." : $"Operación confirmada. {Mensaje}"
                        : ($"El servidor confirmó la operación. Consulte para actualizar los datos. {Mensaje}").TrimEnd());
                }
            }
            finally
            {
                if (generacion == _generacion)
                {
                    Consultando = false;
                }
            }
        }
    }

    private void MostrarError(Error? error) => MostrarMensaje(error?.Codigo, error?.Mensaje);

    private void MostrarMensaje(string? codigo, string? mensaje)
    {
        if (codigo is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA")
        {
            NotificarErrorSesion(codigo);
            return;
        }

        PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(mensaje) ? "No se pudo completar la operación. Compruebe la conexión." : mensaje, codigo);
    }


    private sealed record Respuesta(bool Exito, Error? Error);

    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionParroquiaCatalogo> ParroquiasDisponibles { get; private set; } = [];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionParroquiaCatalogo? ParroquiaSeleccionada { get; set; }

    partial void OnParroquiaSeleccionadaChanged(OpcionParroquiaCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ParroquiaId) || string.IsNullOrWhiteSpace(ParroquiaId)))
        {
            ParroquiaId = value.ParroquiaId;
        }
    }


    partial void OnParroquiaIdChanged(string value) =>
        ParroquiaSeleccionada = ParroquiasDisponibles.FirstOrDefault(opcion => opcion.ParroquiaId == value);


    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        await (ConsultarCommand.CanExecute(null) ? ConsultarCommand.ExecuteAsync(null) : Task.CompletedTask);
        if (!EsSesionVigente(version))
        {
            return;
        }

        var (parroquias, aviso) = await ConsultasRapidasCanal.ListarParroquiasAsync(Canal, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        ParroquiasDisponibles = parroquias;
        ParroquiaSeleccionada = ParroquiasDisponibles.FirstOrDefault(opcion => opcion.ParroquiaId == ParroquiaId);
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

}


/// <summary>Campo de solo lectura de la ficha institucional.</summary>
public sealed record DatoInstitucionalVisible(string Etiqueta, string Valor);

/// <summary>Fila del historial de vínculos sin identificadores internos.</summary>
public sealed record VinculoInstitucionalVisible(string Tipo, string Entidad, string Documento, string Desde, string Hasta);

/// <summary>Contexto del formulario lateral de oficina.</summary>
public sealed record FormularioOficinaInstitucional(PantallaInstitucionViewModel Pantalla);

/// <summary>Contexto del modal centrado para cambiar el vínculo común.</summary>
public sealed record FormularioVinculoInstitucional(PantallaInstitucionViewModel Pantalla);
