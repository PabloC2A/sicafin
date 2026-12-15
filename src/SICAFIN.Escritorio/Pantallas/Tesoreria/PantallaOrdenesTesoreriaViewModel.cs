using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Órdenes de pago y de ingreso en ventanilla con doble firma y licitud.</summary>
public sealed partial class PantallaOrdenesTesoreriaViewModel(CanalServicio canal)
    : PantallaConConfirmacionViewModel(canal), IPantalla
{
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


    public IReadOnlyList<string> FormasLicitud { get; } = ["EFECTIVO", "TRANSFERENCIA"];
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
    [ObservableProperty] public partial string FormaLicitud { get; set; } = "EFECTIVO";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenArchivoLicitud))]
    public partial string ArchivoLicitudId { get; set; } = string.Empty;

    [ObservableProperty] public partial string ResumenOrdenIngreso { get; private set; } = string.Empty;

    public string ResumenTurnoPago => FormatearResumenOpcional(
        TurnoPagoId,
        "Sin turno de caja vinculado. Usa Precargar desde sesión.",
        "Turno de caja activo");

    public string ResumenPersonaBeneficiario => FormatearResumenConNombre(
        PersonaBeneficiarioId,
        NombreBeneficiarioEncontrado,
        "Opcional: busca al beneficiario por cédula o RUC.");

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
        "Opcional: busca por cédula o RUC a quien entrega.");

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
            : $"{etiqueta} ({valor.Trim()}).";

    private static string FormatearResumenConNombre(string id, string nombre, string mensajeVacio)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return mensajeVacio;
        }

        return string.IsNullOrWhiteSpace(nombre)
            ? $"Vinculado ({id.Trim()})."
            : $"{nombre} ({id.Trim()}).";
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
        if (UsuarioActualId is null)
        {
            return;
        }

        var (usuarios, aviso) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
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
            ct);

    [RelayCommand]
    private Task BuscarSocioIngresoAsync(CancellationToken ct) =>
        BuscarPersonaPorDocumentoAsync(
            IdentificacionSocioIngresoBusqueda,
            socio =>
            {
                if (!socio.EsSocio || string.IsNullOrWhiteSpace(socio.SocioId))
                {
                    return (false, "La persona encontrada no tiene una ficha de socio activa.");
                }

                SocioIngresoId = socio.SocioId;
                NombreSocioIngresoEncontrado = socio.NombreCompleto;
                return (true, null);
            },
            ct);

    private async Task BuscarPersonaPorDocumentoAsync(
        string identificacion,
        Func<SocioRapidoEncontrado, (bool Exito, string? Aviso)> asignarResultado,
        CancellationToken ct)
    {
        var documento = identificacion.Trim();
        if (documento.Length < 5)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un número de cédula o RUC válido para buscar.");
            return;
        }

        var tipoDocumento = documento.Length == 13 ? "R" : "C";
        var (socio, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal,
            tipoDocumento,
            documento,
            Plazo(),
            ct);
        if (socio is null)
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso ?? "No se encontró ninguna persona registrada con esa identificación.");
            return;
        }

        var (asignado, avisoAsignacion) = asignarResultado(socio);
        if (!asignado)
        {
            PublicarAviso(TipoNotificacion.Advertencia, avisoAsignacion ?? "No se pudo vincular la persona encontrada.");
            return;
        }

        PublicarAviso(TipoNotificacion.Exito, $"Persona seleccionada: {socio.NombreCompleto}.");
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

        if (Canal.Operativo.UltimoSocioId is { Length: > 0 } socioId)
        {
            SocioIngresoId = socioId;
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
            PublicarAviso(TipoNotificacion.Error, "Verifique turno, beneficiario obligatorio, monto positivo, documento soporte, concepto y campos opcionales.");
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

        PrepararConfirmacion(
            "Confirmar orden de pago",
            "Verifique el beneficiario, concepto y monto antes de registrar el egreso en caja.",
            $"Beneficiario: {(solicitud.BeneficiarioNombre.Length > 0 ? solicitud.BeneficiarioNombre : solicitud.PersonaBeneficiarioId)}\nConcepto: {solicitud.Concepto}\nMonto: {FormatosOperativos.FormatearDolares(monto)}",
            "Registrar orden de pago",
            token => EnviarOrdenPagoAsync(solicitud, token),
            () => PuedeOrdenPago);
    }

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
                    ResumenOrdenPago = $"Pendiente doble firma · Solicitud {r.SolicitudAprobacionId}";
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
            PublicarAviso(TipoNotificacion.Error, "Verifique turno, persona que entrega obligatoria, monto positivo, concepto y campos opcionales.");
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

        PrepararConfirmacion(
            "Confirmar orden de ingreso",
            "Verifique quien entrega, concepto y monto antes de registrar el ingreso en caja.",
            $"Entrega: {(solicitud.QuienEntregaNombre.Length > 0 ? solicitud.QuienEntregaNombre : solicitud.PersonaEntregaId)}\nConcepto: {solicitud.Concepto}\nMonto: {FormatosOperativos.FormatearDolares(monto)}",
            "Registrar orden de ingreso",
            token => EnviarOrdenIngresoAsync(solicitud, token),
            () => PuedeOrdenIngreso);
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
                    ResumenOrdenIngreso = $"Pendiente doble firma · Solicitud {r.SolicitudAprobacionId}";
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
        FormaLicitud = "EFECTIVO";
        SupervisorPagoSeleccionado = SupervisoresDisponibles.FirstOrDefault();
        SupervisorIngresoSeleccionado = SupervisoresDisponibles.FirstOrDefault();
    }
}
