using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Opción de catálogo cuyo valor de negocio es el código.</summary>
public sealed record OpcionCodigoCatalogo(string Codigo, string Etiqueta) : IOpcionEtiqueta;

/// <summary>Órdenes de pago y de ingreso en ventanilla con doble firma y licitud.</summary>
public sealed partial class PantallaOrdenesTesoreriaViewModel
    : PantallaConConfirmacionViewModel, IPantalla
{
    private readonly CancellationTokenSource?[] _consultas = new CancellationTokenSource?[2];
    private bool _liberada;
    private CancellationTokenSource? _cargaCatalogo;
    private string? _textoBeneficiarioConfirmado;
    private string? _textoPersonaEntregaConfirmado;

    public PantallaOrdenesTesoreriaViewModel(CanalServicio canal) : base(canal)
    {
        ListadoOrdenes = new(canal, ListadoTesoreria.Ordenes, NotificarErrorSesion);
        BuscadorSocioIngreso = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioIngresoAsync, ConfirmarTextoSocioIngresoAsync);
        BuscadorSocioIngreso.PropertyChanged += AlEditarSocioIngreso;
        BuscadorBeneficiario = new BuscadorSocioPredictivoViewModel(canal, SeleccionarBeneficiarioAsync, BuscarTextoBeneficiarioAsync);
        BuscadorBeneficiario.PropertyChanged += AlEditarBeneficiario;
        BuscadorPersonaEntrega = new BuscadorSocioPredictivoViewModel(canal, SeleccionarPersonaEntregaAsync, BuscarTextoPersonaEntregaAsync);
        BuscadorPersonaEntrega.PropertyChanged += AlEditarPersonaEntrega;
    }

    public ListadoTesoreriaViewModel ListadoOrdenes { get; }

    [RelayCommand]
    private Task RecargarListadosAsync(CancellationToken cancellationToken) =>
        ListadoOrdenes.CargarAsync(cancellationToken: cancellationToken);

    public BuscadorSocioPredictivoViewModel BuscadorSocioIngreso { get; }
    public BuscadorSocioPredictivoViewModel BuscadorBeneficiario { get; }
    public BuscadorSocioPredictivoViewModel BuscadorPersonaEntrega { get; }

    /// <inheritdoc />
    public string Titulo => "Órdenes de ingreso y pago";

    /// <inheritdoc />
    public string Modulo => "Tesorería";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } =
    [
        CatalogoPermisos.RegistrarOrdenDePago,
        CatalogoPermisos.RegistrarOrdenDeIngreso,
    ];


    public IReadOnlyList<string> FormasLicitud { get; } = ["Efectivo", "Transferencia"];
    public ObservableCollection<OpcionCodigoCatalogo> CuentasDisponibles { get; } = [];
    [ObservableProperty] public partial OpcionCodigoCatalogo? CuentaPagoSeleccionada { get; set; }
    [ObservableProperty] public partial OpcionCodigoCatalogo? CuentaIngresoSeleccionada { get; set; }

    partial void OnCuentaPagoSeleccionadaChanged(OpcionCodigoCatalogo? value) => CodigoCuentaPago = value?.Codigo ?? string.Empty;
    partial void OnCuentaIngresoSeleccionadaChanged(OpcionCodigoCatalogo? value) => CodigoCuentaIngreso = value?.Codigo ?? string.Empty;

    public ObservableCollection<OpcionUsuarioCatalogo> SupervisoresDisponibles { get; } = [];

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeOrdenPago { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeOrdenIngreso { get; private set; } = true;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorPagoSeleccionado { get; set; }
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorIngresoSeleccionado { get; set; }

    // --- Tab 0: Orden de pago ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoPago))]
    public partial string TurnoPagoId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaBeneficiario))]
    public partial string PersonaBeneficiarioId { get; set; } = string.Empty;

    [ObservableProperty] public partial string IdentificacionBeneficiarioBusqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombreBeneficiarioEncontrado { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenProveedorPago))]
    public partial string ProveedorPagoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string BeneficiarioNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConceptoPago { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoPagoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoportePago { get; set; } = string.Empty;
    [ObservableProperty] public partial string CodigoCuentaPago { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSolicitudAprobacionPago))]
    public partial string SolicitudAprobacionPagoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string AprobadoPorPago { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenOrdenPago { get; private set; } = string.Empty;
    [ObservableProperty] public partial string AvisoOrdenPago { get; private set; } = string.Empty;

    // --- Tab 1: Orden de ingreso ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoIngreso))]
    public partial string TurnoIngresoId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaEntrega))]
    public partial string PersonaEntregaId { get; set; } = string.Empty;

    [ObservableProperty] public partial string IdentificacionPersonaEntregaBusqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombrePersonaEntregaEncontrado { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocioIngreso))]
    public partial string SocioIngresoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string IdentificacionSocioIngresoBusqueda { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombreSocioIngresoEncontrado { get; private set; } = string.Empty;
    [ObservableProperty] public partial string QuienEntregaNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConceptoIngreso { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoIngresoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoporteIngreso { get; set; } = string.Empty;
    [ObservableProperty] public partial string CodigoCuentaIngreso { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSolicitudAprobacionIngreso))]
    public partial string SolicitudAprobacionIngresoId { get; set; } = string.Empty;

    [ObservableProperty] public partial string AprobadoPorIngreso { get; set; } = string.Empty;
    [ObservableProperty] public partial string BeneficiarioFinalLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrigenFondosLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string DestinoFondosLicitud { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormaLicitudEtiqueta))]
    public partial string FormaLicitud { get; set; } = "EFECTIVO";

    public string FormaLicitudEtiqueta
    {
        get => FormaLicitud == "TRANSFERENCIA" ? "Transferencia" : "Efectivo";
        set => FormaLicitud = value == "Transferencia" ? "TRANSFERENCIA" : "EFECTIVO";
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoLicitud))]
    public partial string ArchivoLicitudId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ResumenOrdenIngreso { get; private set; } = string.Empty;
    [ObservableProperty] public partial string AvisoOrdenIngreso { get; private set; } = string.Empty;

    public string ResumenTurnoPago => FormatearResumenOpcional(
        TurnoPagoId,
        "Sin turno de caja vinculado. Usa Precargar desde sesión.",
        "Turno de caja activo");

    public string ResumenPersonaBeneficiario => FormatearResumenConNombre(
        PersonaBeneficiarioId,
        NombreBeneficiarioEncontrado,
        string.Empty);

    public string ResumenProveedorPago => FormatearResumenOpcional(
        ProveedorPagoId,
        "Sin proveedor vinculado (opcional).",
        "Proveedor vinculado");

    public string ResumenSolicitudAprobacionPago => FormatearResumenOpcional(
        SolicitudAprobacionPagoId,
        "Sin solicitud de doble firma previa (se generará si supera umbral).",
        "Solicitud de doble firma");

    public string ResumenTurnoIngreso => FormatearResumenOpcional(
        TurnoIngresoId,
        "Sin turno de caja vinculado. Usa Precargar desde sesión.",
        "Turno de caja activo");

    public string ResumenPersonaEntrega => FormatearResumenConNombre(
        PersonaEntregaId,
        NombrePersonaEntregaEncontrado,
        string.Empty);

    public string ResumenSocioIngreso => FormatearResumenConNombre(
        SocioIngresoId,
        NombreSocioIngresoEncontrado,
        "Opcional: busca al socio por cédula o RUC.");

    public string ResumenSolicitudAprobacionIngreso => FormatearResumenOpcional(
        SolicitudAprobacionIngresoId,
        "Sin solicitud de doble firma previa (se generará si supera umbral).",
        "Solicitud de doble firma");

    public string ResumenArchivoLicitud => FormatearResumenOpcional(
        ArchivoLicitudId,
        "Sin archivo de licitud adjunto (opcional).",
        "Archivo de licitud");

    private static string FormatearResumenOpcional(string valor, string mensajeVacio, string etiqueta) =>
        string.IsNullOrWhiteSpace(valor)
            ? mensajeVacio
            : $"{etiqueta}.";

    private static string FormatearResumenConNombre(string id, string nombre, string mensajeVacio)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return mensajeVacio;
        }

        return string.IsNullOrWhiteSpace(nombre)
            ? "Persona vinculada."
            : nombre;
    }

    partial void OnNombreBeneficiarioEncontradoChanged(string value) => OnPropertyChanged(nameof(ResumenPersonaBeneficiario));
    partial void OnNombrePersonaEntregaEncontradoChanged(string value) => OnPropertyChanged(nameof(ResumenPersonaEntrega));
    partial void OnNombreSocioIngresoEncontradoChanged(string value) => OnPropertyChanged(nameof(ResumenSocioIngreso));

    partial void OnSupervisorPagoSeleccionadoChanged(OpcionUsuarioCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.UsuarioId) || string.IsNullOrWhiteSpace(AprobadoPorPago)))
        {
            AprobadoPorPago = value.UsuarioId;
        }
    }

    partial void OnSupervisorIngresoSeleccionadoChanged(OpcionUsuarioCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.UsuarioId) || string.IsNullOrWhiteSpace(AprobadoPorIngreso)))
        {
            AprobadoPorIngreso = value.UsuarioId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        await RecargarListadosAsync(ct);
        if (UsuarioActualId is null)
        {
            return;
        }

        var version = VersionSesion;
        using var carga = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _cargaCatalogo = carga;
        try
        {
            try
            {
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .ConsultarPlanCuentasAsync(
                        new ConsultarPlanCuentasSolicitud { SoloVigentes = true, SoloMovimiento = true },
                        deadline: Plazo(), cancellationToken: carga.Token);
                var respuesta = await llamada.ResponseAsync;
                if (!EsSesionVigente(version) || carga.IsCancellationRequested)
                {
                    return;
                }

                CuentasDisponibles.Clear();
                if (respuesta.Exito)
                {
                    foreach (var cuenta in respuesta.Cuentas.OrderBy(static c => c.Codigo, StringComparer.Ordinal))
                    {
                        CuentasDisponibles.Add(new OpcionCodigoCatalogo(cuenta.Codigo, $"{cuenta.Codigo} · {cuenta.Nombre}"));
                    }
                }
            }
            catch (RpcException) when (!carga.IsCancellationRequested)
            {
                // El plan de cuentas es opcional para el rol; no interrumpe la carga de usuarios.
            }

            if (!EsSesionVigente(version) || carga.IsCancellationRequested)
            {
                return;
            }

            var (usuarios, aviso) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), carga.Token);
            if (!EsSesionVigente(version) || carga.IsCancellationRequested)
            {
                return;
            }

            SupervisoresDisponibles.Clear();
            SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin aprobador asignado"));
            foreach (var usuario in usuarios)
            {
                SupervisoresDisponibles.Add(usuario);
            }

            SupervisorPagoSeleccionado = SeleccionarSupervisor(AprobadoPorPago);
            SupervisorIngresoSeleccionado = SeleccionarSupervisor(AprobadoPorIngreso);

            if (!string.IsNullOrWhiteSpace(aviso))
            {
                PublicarAviso(TipoNotificacion.Advertencia, aviso);
            }
        }
        catch (RpcException) when (!carga.IsCancellationRequested)
        {
            // El catálogo es opcional para el rol; no interrumpe el resto de la pantalla.
        }
        catch (RpcException) when (carga.IsCancellationRequested)
        {
            return;
        }
        catch (OperationCanceledException) when (carga.IsCancellationRequested)
        {
            return;
        }
        finally
        {
            if (ReferenceEquals(_cargaCatalogo, carga))
            {
                _cargaCatalogo = null;
            }
        }
    }

    private OpcionUsuarioCatalogo? SeleccionarSupervisor(string usuarioId) =>
        string.IsNullOrWhiteSpace(usuarioId)
            ? SupervisoresDisponibles.FirstOrDefault()
            : SupervisoresDisponibles.FirstOrDefault(
                x => string.Equals(x.UsuarioId, usuarioId, StringComparison.OrdinalIgnoreCase));

    [RelayCommand]
    private Task BuscarBeneficiarioAsync(CancellationToken ct) =>
        BuscarPersonaPorDocumentoAsync(
            IdentificacionBeneficiarioBusqueda,
            socio =>
            {
                PersonaBeneficiarioId = socio.PersonaId;
                NombreBeneficiarioEncontrado = socio.NombreCompleto;
                if (string.IsNullOrWhiteSpace(BeneficiarioNombre))
                {
                    BeneficiarioNombre = socio.NombreCompleto;
                }

                return (true, null);
            },
            ct);

    [RelayCommand]
    private Task BuscarPersonaEntregaAsync(CancellationToken ct) =>
        BuscarPersonaPorDocumentoAsync(
            IdentificacionPersonaEntregaBusqueda,
            socio =>
            {
                PersonaEntregaId = socio.PersonaId;
                NombrePersonaEntregaEncontrado = socio.NombreCompleto;
                if (string.IsNullOrWhiteSpace(QuienEntregaNombre))
                {
                    QuienEntregaNombre = socio.NombreCompleto;
                }

                return (true, null);
            },
            ct, 1);

    private Task SeleccionarBeneficiarioAsync(OpcionBusquedaSocio opcion)
    {
        if (_liberada || !PuedeEditar || !PuedeOrdenPago || string.IsNullOrWhiteSpace(opcion.PersonaId))
        {
            return Task.CompletedTask;
        }

        _consultas[0]?.Cancel();
        _textoBeneficiarioConfirmado = opcion.Identificacion;
        BuscadorBeneficiario.Texto = opcion.Identificacion;
        IdentificacionBeneficiarioBusqueda = opcion.Identificacion;
        PersonaBeneficiarioId = opcion.PersonaId;
        NombreBeneficiarioEncontrado = opcion.NombreCompleto;
        if (string.IsNullOrWhiteSpace(BeneficiarioNombre))
        {
            BeneficiarioNombre = opcion.NombreCompleto;
        }

        return Task.CompletedTask;
    }

    private Task BuscarTextoBeneficiarioAsync(string texto)
    {
        IdentificacionBeneficiarioBusqueda = texto;
        return string.IsNullOrWhiteSpace(texto) || _liberada || !PuedeEditar || !PuedeOrdenPago
            ? Task.CompletedTask
            : BuscarBeneficiarioCommand.ExecuteAsync(null);
    }

    private void AlEditarBeneficiario(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            return;
        }

        if (!string.Equals(BuscadorBeneficiario.Texto, _textoBeneficiarioConfirmado, StringComparison.Ordinal))
        {
            _textoBeneficiarioConfirmado = null;
            IdentificacionBeneficiarioBusqueda = BuscadorBeneficiario.Texto;
        }
    }

    private Task SeleccionarPersonaEntregaAsync(OpcionBusquedaSocio opcion)
    {
        if (_liberada || !PuedeEditar || !PuedeOrdenIngreso || string.IsNullOrWhiteSpace(opcion.PersonaId))
        {
            return Task.CompletedTask;
        }

        _consultas[1]?.Cancel();
        _textoPersonaEntregaConfirmado = opcion.Identificacion;
        BuscadorPersonaEntrega.Texto = opcion.Identificacion;
        IdentificacionPersonaEntregaBusqueda = opcion.Identificacion;
        PersonaEntregaId = opcion.PersonaId;
        NombrePersonaEntregaEncontrado = opcion.NombreCompleto;
        if (string.IsNullOrWhiteSpace(QuienEntregaNombre))
        {
            QuienEntregaNombre = opcion.NombreCompleto;
        }

        return Task.CompletedTask;
    }

    private Task BuscarTextoPersonaEntregaAsync(string texto)
    {
        IdentificacionPersonaEntregaBusqueda = texto;
        return string.IsNullOrWhiteSpace(texto) || _liberada || !PuedeEditar || !PuedeOrdenIngreso
            ? Task.CompletedTask
            : BuscarPersonaEntregaCommand.ExecuteAsync(null);
    }

    private void AlEditarPersonaEntrega(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            return;
        }

        if (!string.Equals(BuscadorPersonaEntrega.Texto, _textoPersonaEntregaConfirmado, StringComparison.Ordinal))
        {
            _textoPersonaEntregaConfirmado = null;
            IdentificacionPersonaEntregaBusqueda = BuscadorPersonaEntrega.Texto;
        }
    }

    private Task SeleccionarSocioIngresoAsync(OpcionBusquedaSocio socio)
    {
        if (_liberada || !PuedeEditar || !PuedeOrdenIngreso || string.IsNullOrWhiteSpace(socio.SocioId))
        {
            return Task.CompletedTask;
        }

        BuscadorSocioIngreso.Texto = socio.Identificacion;
        AvisoSocioIngreso = string.Empty;
        SocioIngresoId = socio.SocioId;
        NombreSocioIngresoEncontrado = socio.NombreCompleto;
        return Task.CompletedTask;
    }

    private Task ConfirmarTextoSocioIngresoAsync(string texto)
    {
        AvisoSocioIngreso = string.IsNullOrWhiteSpace(texto) || !string.IsNullOrEmpty(SocioIngresoId)
            ? string.Empty : "Seleccione un socio de las sugerencias.";
        return Task.CompletedTask;
    }

    [ObservableProperty] public partial string AvisoSocioIngreso { get; private set; } = string.Empty;

    private void AlEditarSocioIngreso(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            return;
        }

        SocioIngresoId = NombreSocioIngresoEncontrado = AvisoSocioIngreso = string.Empty;
    }

    partial void OnIdentificacionBeneficiarioBusquedaChanged(string value)
    {
        _consultas[0]?.Cancel();
        if (BeneficiarioNombre == NombreBeneficiarioEncontrado) BeneficiarioNombre = string.Empty;
        PersonaBeneficiarioId = NombreBeneficiarioEncontrado = string.Empty;
    }

    partial void OnIdentificacionPersonaEntregaBusquedaChanged(string value)
    {
        _consultas[1]?.Cancel();
        if (QuienEntregaNombre == NombrePersonaEntregaEncontrado) QuienEntregaNombre = string.Empty;
        PersonaEntregaId = NombrePersonaEntregaEncontrado = string.Empty;
    }

    private async Task BuscarPersonaPorDocumentoAsync(
        string identificacion,
        Func<SocioRapidoEncontrado, (bool Exito, string? Aviso)> asignarResultado,
        CancellationToken ct,
        int indice = 0)
    {
        _consultas[indice]?.Cancel();
        using var consulta = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _consultas[indice] = consulta;
        if (indice == 0)
        {
            BuscandoBeneficiario = true;
        }
        else
        {
            BuscandoPersonaEntrega = true;
        }

        var documento = identificacion.Trim();
        try
        {
            if (documento.Length < 5)
            {
                AvisoBusqueda("Ingrese un número de cédula o RUC válido para buscar.");
                return;
            }

            var tipoDocumento = documento.Length == 13 ? "R" : "C";
            var (persona, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
                Canal, tipoDocumento, documento, Plazo(), consulta.Token);
            var actual = indice == 0 ? IdentificacionBeneficiarioBusqueda : IdentificacionPersonaEntregaBusqueda;
            if (_liberada || consulta.IsCancellationRequested || !ReferenceEquals(_consultas[indice], consulta)
                || !string.Equals(actual.Trim(), documento, StringComparison.Ordinal))
            {
                return;
            }

            if (persona is null)
            {
                AvisoBusqueda(aviso ?? "No se encontró ninguna persona registrada con esa identificación.");
                return;
            }

            var (asignado, avisoAsignacion) = asignarResultado(persona);
            AvisoBusqueda(asignado ? string.Empty : avisoAsignacion ?? "No se pudo vincular la persona encontrada.");
        }
        catch (OperationCanceledException) when (consulta.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_consultas[indice], consulta))
            {
                _consultas[indice] = null;
                if (indice == 0)
                {
                    BuscandoBeneficiario = false;
                }
                else
                {
                    BuscandoPersonaEntrega = false;
                }
            }
        }
    }

    [ObservableProperty] public partial bool BuscandoBeneficiario { get; private set; }
    [ObservableProperty] public partial bool BuscandoPersonaEntrega { get; private set; }

    private void AvisoBusqueda(string aviso)
    {
        if (aviso.Length > 0)
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }

    internal void AlDesmontarVista()
    {
        ListadoOrdenes.Cancelar();
        foreach (var consulta in _consultas)
        {
            consulta?.Cancel();
        }

        CancelarConfirmacion();
    }

    protected override void AlCambiarUsuario()
    {
        ListadoOrdenes.Limpiar();
        _cargaCatalogo?.Cancel();
        CuentaPagoSeleccionada = CuentaIngresoSeleccionada = null;
        CuentasDisponibles.Clear();
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        ListadoOrdenes.Dispose();
        _cargaCatalogo?.Cancel();
        _liberada = true;
        BuscadorSocioIngreso.PropertyChanged -= AlEditarSocioIngreso;
        BuscadorBeneficiario.PropertyChanged -= AlEditarBeneficiario;
        BuscadorPersonaEntrega.PropertyChanged -= AlEditarPersonaEntrega;
        foreach (var consulta in _consultas)
        {
            consulta?.Cancel();
        }

        base.AlLiberar();
    }

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.RegistrarOrdenDePago),
            sesion.TieneCapacidad(CatalogoPermisos.RegistrarOrdenDeIngreso));
    }

    internal void EstablecerAutorizacion(bool puedeOrdenPago, bool puedeOrdenIngreso)
    {
        PuedeOrdenPago = puedeOrdenPago;
        PuedeOrdenIngreso = puedeOrdenIngreso;
        ListadoOrdenes.AutorizarOrdenes(puedeOrdenIngreso, puedeOrdenPago);
        IndicePestana = puedeOrdenPago ? 0 : 1;
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.TurnoActivoId is { Length: > 0 } turnoId)
        {
            TurnoPagoId = turnoId;
            TurnoIngresoId = turnoId;
        }


        if (Canal.Operativo.UltimaSolicitudAprobacionId is { Length: > 0 } solId)
        {
            SolicitudAprobacionPagoId = solId;
            SolicitudAprobacionIngresoId = solId;
        }
    }

    [RelayCommand]
    private void RegistrarOrdenPago()
    {
        AvisoOrdenPago = string.Empty;
        if (!PuedeEditar || !PuedeOrdenPago)
        {
            return;
        }

        var turnoTexto = string.IsNullOrWhiteSpace(TurnoPagoId) ? Canal.Operativo.TurnoActivoId : TurnoPagoId;
        var solTexto = string.IsNullOrWhiteSpace(SolicitudAprobacionPagoId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId
            : SolicitudAprobacionPagoId;
        if (!FormatosOperativos.TryParseUuid(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuid(PersonaBeneficiarioId, out var personaId)
            || !FormatosOperativos.TryParseUuidOpcional(ProveedorPagoId, out var proveedorId)
            || !FormatosOperativos.TryParseUuidOpcional(solTexto, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorPago, out var aprobadoPor)
            || !FormatosOperativos.TryParseCentavos(MontoPagoTexto, out var monto)
            || string.IsNullOrWhiteSpace(BeneficiarioNombre)
            || string.IsNullOrWhiteSpace(DocumentoSoportePago)
            || string.IsNullOrWhiteSpace(ConceptoPago))
        {
            AvisoOrdenPago = "Verifique turno, beneficiario obligatorio, monto positivo, documento soporte, concepto y campos opcionales.";
            return;
        }

        var solicitud = new RegistrarOrdenPagoSolicitud
        {
            TurnoId = turnoId.ToString("D"),
            PersonaBeneficiarioId = personaId.ToString("D"),
            ProveedorId = proveedorId,
            BeneficiarioNombre = BeneficiarioNombre.Trim(),
            Concepto = ConceptoPago.Trim(),
            Monto = new Dinero { Centavos = monto },
            DocumentoSoporte = DocumentoSoportePago.Trim(),
            CodigoCuentaContable = CodigoCuentaPago.Trim(),
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
        };

        var contexto = ContextoPago();
        PrepararConfirmacion(
            "Confirmar orden de pago",
            "Verifique el beneficiario, concepto y monto antes de registrar el egreso en caja.",
            $"Beneficiario: {(solicitud.BeneficiarioNombre.Length > 0 ? solicitud.BeneficiarioNombre : solicitud.PersonaBeneficiarioId)}\nConcepto: {solicitud.Concepto}\nMonto: {FormatosOperativos.FormatearDolares(monto)}",
            "Registrar orden de pago",
            token => EnviarOrdenPagoAsync(solicitud, token),
            () => PuedeOrdenPago && contexto.SequenceEqual(ContextoPago()));
    }

    private static string NormalizarId(string? valor) =>
        Guid.TryParse(valor, out var id) ? id.ToString("D") : valor?.Trim() ?? string.Empty;

    private static string NormalizarMonto(string valor) =>
        FormatosOperativos.TryParseCentavos(valor, out var centavos)
            ? centavos.ToString(System.Globalization.CultureInfo.InvariantCulture) : valor.Trim();

    private string[] ContextoPago() =>
    [
        NormalizarId(string.IsNullOrWhiteSpace(TurnoPagoId) ? Canal.Operativo.TurnoActivoId : TurnoPagoId),
        NormalizarId(PersonaBeneficiarioId), NormalizarId(ProveedorPagoId), BeneficiarioNombre.Trim(),
        ConceptoPago.Trim(), NormalizarMonto(MontoPagoTexto), DocumentoSoportePago.Trim(),
        CodigoCuentaPago.Trim(), NormalizarId(string.IsNullOrWhiteSpace(SolicitudAprobacionPagoId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId : SolicitudAprobacionPagoId), NormalizarId(AprobadoPorPago),
    ];

    private string[] ContextoIngreso() =>
    [
        NormalizarId(string.IsNullOrWhiteSpace(TurnoIngresoId) ? Canal.Operativo.TurnoActivoId : TurnoIngresoId),
        NormalizarId(PersonaEntregaId), NormalizarId(SocioIngresoId), QuienEntregaNombre.Trim(),
        ConceptoIngreso.Trim(), NormalizarMonto(MontoIngresoTexto), DocumentoSoporteIngreso.Trim(),
        CodigoCuentaIngreso.Trim(), NormalizarId(string.IsNullOrWhiteSpace(SolicitudAprobacionIngresoId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId : SolicitudAprobacionIngresoId), NormalizarId(AprobadoPorIngreso),
        BeneficiarioFinalLicitud.Trim(), OrigenFondosLicitud.Trim(), DestinoFondosLicitud.Trim(),
        string.IsNullOrWhiteSpace(FormaLicitud) ? "EFECTIVO" : FormaLicitud, NormalizarId(ArchivoLicitudId),
    ];

    private Task EnviarOrdenPagoAsync(RegistrarOrdenPagoSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            OperacionesIdempotentes.RegistrarOrdenPago,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient>()
                    .RegistrarOrdenPagoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar la orden de pago." },
            r =>
            {
                if (r.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = r.SolicitudAprobacionId;
                    SolicitudAprobacionPagoId = r.SolicitudAprobacionId;
                    ResumenOrdenPago = $"Pendiente doble firma · solicitud de aprobación registrada";
                    PublicarAviso(TipoNotificacion.Advertencia, "La orden de pago requiere doble firma antes de aplicarse.");
                    return;
                }

                ResumenOrdenPago =
                    $"Comprobante {r.Comprobante} · Asiento {r.NumeroAsiento} · Monto {FormatosOperativos.FormatearDolares(r.Monto?.Centavos ?? 0)} · " +
                    $"Saldo turno {FormatosOperativos.FormatearDolares(r.SaldoSistemaTurnoResultante?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Orden de pago registrada ({r.Comprobante}).");
            },
            ct);

    [RelayCommand]
    private void RegistrarOrdenIngreso()
    {
        AvisoOrdenIngreso = string.Empty;
        if (!PuedeEditar || !PuedeOrdenIngreso)
        {
            return;
        }

        var turnoTexto = string.IsNullOrWhiteSpace(TurnoIngresoId) ? Canal.Operativo.TurnoActivoId : TurnoIngresoId;
        var solTexto = string.IsNullOrWhiteSpace(SolicitudAprobacionIngresoId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId
            : SolicitudAprobacionIngresoId;
        if (!FormatosOperativos.TryParseUuid(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuid(PersonaEntregaId, out var personaId)
            || !FormatosOperativos.TryParseUuidOpcional(SocioIngresoId, out var socioId)
            || !FormatosOperativos.TryParseUuidOpcional(solTexto, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorIngreso, out var aprobadoPor)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoLicitudId, out var archivoLicitudId)
            || !FormatosOperativos.TryParseCentavos(MontoIngresoTexto, out var monto)
            || string.IsNullOrWhiteSpace(QuienEntregaNombre)
            || string.IsNullOrWhiteSpace(ConceptoIngreso))
        {
            AvisoOrdenIngreso = "Verifique turno, persona que entrega obligatoria, monto positivo, concepto y campos opcionales.";
            return;
        }

        var solicitud = new RegistrarOrdenIngresoSolicitud
        {
            TurnoId = turnoId.ToString("D"),
            PersonaEntregaId = personaId.ToString("D"),
            SocioId = socioId,
            QuienEntregaNombre = QuienEntregaNombre.Trim(),
            Concepto = ConceptoIngreso.Trim(),
            Monto = new Dinero { Centavos = monto },
            DocumentoSoporte = DocumentoSoporteIngreso.Trim(),
            CodigoCuentaContable = CodigoCuentaIngreso.Trim(),
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
        };

        if (!string.IsNullOrWhiteSpace(BeneficiarioFinalLicitud)
            || !string.IsNullOrWhiteSpace(OrigenFondosLicitud)
            || !string.IsNullOrWhiteSpace(DestinoFondosLicitud)
            || archivoLicitudId.Length > 0)
        {
            solicitud.FormularioLicitud = new FormularioLicitudTesoreriaContrato
            {
                BeneficiarioFinal = BeneficiarioFinalLicitud.Trim(),
                OrigenFondos = OrigenFondosLicitud.Trim(),
                DestinoFondos = DestinoFondosLicitud.Trim(),
                Forma = string.IsNullOrWhiteSpace(FormaLicitud) ? "EFECTIVO" : FormaLicitud,
                ArchivoId = archivoLicitudId,
            };
        }

        var contexto = ContextoIngreso();
        PrepararConfirmacion(
            "Confirmar orden de ingreso",
            "Verifique quien entrega, concepto y monto antes de registrar el ingreso en caja.",
            $"Entrega: {(solicitud.QuienEntregaNombre.Length > 0 ? solicitud.QuienEntregaNombre : solicitud.PersonaEntregaId)}\nConcepto: {solicitud.Concepto}\nMonto: {FormatosOperativos.FormatearDolares(monto)}",
            "Registrar orden de ingreso",
            token => EnviarOrdenIngresoAsync(solicitud, token),
            () => PuedeOrdenIngreso && contexto.SequenceEqual(ContextoIngreso()));
    }

    private Task EnviarOrdenIngresoAsync(RegistrarOrdenIngresoSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            OperacionesIdempotentes.RegistrarOrdenIngreso,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesClient>()
                    .RegistrarOrdenIngresoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar la orden de ingreso." },
            r =>
            {
                if (r.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = r.SolicitudAprobacionId;
                    SolicitudAprobacionIngresoId = r.SolicitudAprobacionId;
                    ResumenOrdenIngreso = $"Pendiente doble firma · solicitud de aprobación registrada";
                    PublicarAviso(TipoNotificacion.Advertencia, "La orden de ingreso requiere doble firma antes de aplicarse.");
                    return;
                }

                ResumenOrdenIngreso =
                    $"Comprobante {r.Comprobante} · Asiento {r.NumeroAsiento} · Monto {FormatosOperativos.FormatearDolares(r.Monto?.Centavos ?? 0)} · " +
                    $"Saldo turno {FormatosOperativos.FormatearDolares(r.SaldoSistemaTurnoResultante?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Orden de ingreso registrada ({r.Comprobante}).");
            },
            ct);

    protected override void LimpiarFormulario()
    {
        CancelarConfirmacion();
        TurnoPagoId = PersonaBeneficiarioId = IdentificacionBeneficiarioBusqueda =
            NombreBeneficiarioEncontrado = ProveedorPagoId = BeneficiarioNombre = ConceptoPago =
            MontoPagoTexto = DocumentoSoportePago = CodigoCuentaPago = SolicitudAprobacionPagoId =
            AprobadoPorPago = ResumenOrdenPago = TurnoIngresoId = PersonaEntregaId =
            IdentificacionPersonaEntregaBusqueda = NombrePersonaEntregaEncontrado = SocioIngresoId =
            IdentificacionSocioIngresoBusqueda = NombreSocioIngresoEncontrado =
            QuienEntregaNombre = ConceptoIngreso = MontoIngresoTexto = DocumentoSoporteIngreso =
            CodigoCuentaIngreso = SolicitudAprobacionIngresoId = AprobadoPorIngreso =
            BeneficiarioFinalLicitud = OrigenFondosLicitud = DestinoFondosLicitud = ArchivoLicitudId =
            ResumenOrdenIngreso = string.Empty;
        _textoBeneficiarioConfirmado = null;
        _textoPersonaEntregaConfirmado = null;
        BuscadorBeneficiario.Texto = string.Empty;
        BuscadorPersonaEntrega.Texto = string.Empty;
        BuscadorSocioIngreso.Texto = string.Empty;
        AvisoSocioIngreso = string.Empty;
        AvisoOrdenPago = AvisoOrdenIngreso = string.Empty;
        FormaLicitud = "EFECTIVO";
        CuentaPagoSeleccionada = null;
        CuentaIngresoSeleccionada = null;
        SupervisorPagoSeleccionado = SupervisoresDisponibles.FirstOrDefault();
        SupervisorIngresoSeleccionado = SupervisoresDisponibles.FirstOrDefault();
    }
}
