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
        "d9.registrar_orden_de_pago",
        "d9.registrar_orden_de_ingreso",
    ];

    internal override string RolRequerido => "CAJERO";

    public IReadOnlyList<string> FormasLicitud { get; } = ["EFECTIVO", "TRANSFERENCIA"];

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeOrdenPago { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeOrdenIngreso { get; private set; } = true;

    // --- Tab 0: Orden de pago ---
    [ObservableProperty] public partial string TurnoPagoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string PersonaBeneficiarioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ProveedorPagoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string BeneficiarioNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConceptoPago { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoPagoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoportePago { get; set; } = string.Empty;
    [ObservableProperty] public partial string CodigoCuentaPago { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudAprobacionPagoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AprobadoPorPago { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenOrdenPago { get; private set; } = string.Empty;

    // --- Tab 1: Orden de ingreso ---
    [ObservableProperty] public partial string TurnoIngresoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string PersonaEntregaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SocioIngresoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string QuienEntregaNombre { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConceptoIngreso { get; set; } = string.Empty;
    [ObservableProperty] public partial string MontoIngresoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoporteIngreso { get; set; } = string.Empty;
    [ObservableProperty] public partial string CodigoCuentaIngreso { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudAprobacionIngresoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AprobadoPorIngreso { get; set; } = string.Empty;
    [ObservableProperty] public partial string BeneficiarioFinalLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrigenFondosLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string DestinoFondosLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string FormaLicitud { get; set; } = "EFECTIVO";
    [ObservableProperty] public partial string ArchivoLicitudId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenOrdenIngreso { get; private set; } = string.Empty;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.PuedeOperar(sesion.EsCajero, "d9.registrar_orden_de_pago"),
            sesion.PuedeOperar(sesion.EsCajero, "d9.registrar_orden_de_ingreso"));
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
            || !FormatosOperativos.TryParseUuidOpcional(PersonaBeneficiarioId, out var personaId)
            || !FormatosOperativos.TryParseUuidOpcional(ProveedorPagoId, out var proveedorId)
            || !FormatosOperativos.TryParseUuidOpcional(solTexto, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorPago, out var aprobadoPor)
            || !FormatosOperativos.TryParseCentavos(MontoPagoTexto, out var monto)
            || string.IsNullOrWhiteSpace(ConceptoPago))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique identificador de turno, monto positivo, concepto y identificadores opcionales.");
            return;
        }

        var solicitud = new RegistrarOrdenPagoSolicitud
        {
            TurnoId = turnoId.ToString("D"),
            PersonaBeneficiarioId = personaId,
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
            || !FormatosOperativos.TryParseUuidOpcional(PersonaEntregaId, out var personaId)
            || !FormatosOperativos.TryParseUuidOpcional(SocioIngresoId, out var socioId)
            || !FormatosOperativos.TryParseUuidOpcional(solTexto, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPorIngreso, out var aprobadoPor)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoLicitudId, out var archivoLicitudId)
            || !FormatosOperativos.TryParseCentavos(MontoIngresoTexto, out var monto)
            || string.IsNullOrWhiteSpace(ConceptoIngreso))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique identificador de turno, monto positivo, concepto y identificadores opcionales.");
            return;
        }

        var solicitud = new RegistrarOrdenIngresoSolicitud
        {
            TurnoId = turnoId.ToString("D"),
            PersonaEntregaId = personaId,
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
        TurnoPagoId = PersonaBeneficiarioId = ProveedorPagoId = BeneficiarioNombre = ConceptoPago =
            MontoPagoTexto = DocumentoSoportePago = CodigoCuentaPago = SolicitudAprobacionPagoId =
            AprobadoPorPago = ResumenOrdenPago = TurnoIngresoId = PersonaEntregaId = SocioIngresoId =
            QuienEntregaNombre = ConceptoIngreso = MontoIngresoTexto = DocumentoSoporteIngreso =
            CodigoCuentaIngreso = SolicitudAprobacionIngresoId = AprobadoPorIngreso =
            BeneficiarioFinalLicitud = OrigenFondosLicitud = DestinoFondosLicitud = ArchivoLicitudId =
            ResumenOrdenIngreso = string.Empty;
        FormaLicitud = "EFECTIVO";
    }
}
