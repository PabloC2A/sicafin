using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaLiquidacionHaberesViewModel(CanalServicio canal) : PantallaPersonaBaseViewModel(canal)
{
    public override string Titulo => "Liquidación de haberes";
    public override IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.LiquidarHaberesCalcular, CatalogoPermisos.LiquidarHaberesPagar];
    internal override DestinoSocios Destino => DestinoSocios.Liquidacion;

    public IReadOnlyList<Opcion> MediosPagoLiquidacion { get; } =
    [
        new("EFECTIVO", "Efectivo en caja"),
        new("TRANSFERENCIA", "Transferencia"),
    ];

    public ObservableCollection<OpcionUsuarioCatalogo> UsuariosDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin selección")];
    [ObservableProperty] public partial bool PuedeLiquidarHaberes { get; private set; } = true;
    [ObservableProperty] public partial bool PuedePagarLiquidacion { get; private set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenLiquidacionAPagar))]
    [NotifyPropertyChangedFor(nameof(ResumenSocioLiquidacion))]
    public partial string LiquidacionSocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string PlazoDiasEstatutoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string FirmaCompensacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenLiquidacion { get; private set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenLiquidacionAPagar))]
    public partial string PagoLiquidacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial Opcion? PagoMedio { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPagoTurno))]
    public partial string PagoTurnoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoDocumentoSoporte { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPagoAprobacion))]
    public partial string PagoSolicitudAprobacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? PagoAprobadoPorSeleccionado { get; set; }
    [ObservableProperty] public partial string PagoAprobadoPor { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoBeneficiarioFinal { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoOrigenFondos { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoDestinoFondos { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoFormaLicitud { get; set; } = string.Empty;
    [ObservableProperty] public partial string PagoArchivoLicitudId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenPagoLiquidacion { get; private set; } = string.Empty;

    private string? _nombreSocio;
    private string? LiquidacionOperativaParaFicha => LiquidacionSocioId == Canal.Operativo.SocioDeUltimaLiquidacionId
        ? Canal.Operativo.UltimaLiquidacionId : null;
    public string ResumenSocioLiquidacion => _nombreSocio
        ?? (LiquidacionSocioId.Length > 0 ? "Socio vinculado desde la baja." : string.Empty);

    public string ResumenLiquidacionAPagar => !string.IsNullOrWhiteSpace(PagoLiquidacionId) || !string.IsNullOrWhiteSpace(LiquidacionOperativaParaFicha)
        ? "Liquidación calculada lista para pago."
        : "Calcule primero la liquidación en la tarjeta superior.";

    public string ResumenPagoTurno => !string.IsNullOrWhiteSpace(PagoTurnoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Si el pago es en efectivo, se utilizará el turno abierto de su usuario.";

    public string ResumenPagoAprobacion => string.IsNullOrWhiteSpace(PagoSolicitudAprobacionId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada desde la sesión.";

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        PuedeLiquidarHaberes = sesion.TieneCapacidad(CatalogoPermisos.LiquidarHaberesCalcular);
        PuedePagarLiquidacion = sesion.TieneCapacidad(CatalogoPermisos.LiquidarHaberesPagar);
    }

    protected override Task SeleccionarSocioAsync(OpcionBusquedaSocio opcion)
    {
        if (!PuedeEditar || !(PuedeLiquidarHaberes || PuedePagarLiquidacion))
        {
            return Task.CompletedTask;
        }

        if (LiquidacionSocioId != opcion.SocioId)
        {
            LimpiarFormulario();
        }

        if (opcion.SocioId.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Advertencia, "La persona encontrada no cuenta con registro de socio.");
            return Task.CompletedTask;
        }

        _nombreSocio = $"{opcion.NombreCompleto} · {opcion.Identificacion}";
        LiquidacionSocioId = opcion.SocioId;
        OnPropertyChanged(nameof(ResumenSocioLiquidacion));
        OnPropertyChanged(nameof(ResumenLiquidacionAPagar));
        MostrarDocumentoConfirmado(opcion.Identificacion);
        return Task.CompletedTask;
    }

    protected override void InvalidarSeleccionPorEdicion()
    {
        if (LiquidacionSocioId.Length != 0)
        {
            LimpiarFormulario(limpiarBusqueda: false);
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (LiquidacionSocioId.Length == 0 && Canal.Operativo.SocioConBajaRecienteId is { } socioId)
        {
            LiquidacionSocioId = socioId;
        }

        var version = VersionSesion;
        var plazo = Plazo();
        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, plazo, ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        UsuariosDisponibles.Clear();
        UsuariosDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin selección"));
        foreach (var u in usuarios)
        {
            UsuariosDisponibles.Add(u);
        }

        if (string.IsNullOrWhiteSpace(PagoAprobadoPor))
        {
            PagoAprobadoPorSeleccionado = UsuariosDisponibles[0];
        }
    }

    partial void OnPagoAprobadoPorSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        PagoAprobadoPor = value?.UsuarioId ?? string.Empty;

    [RelayCommand]
    private Task LiquidarHaberesAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeLiquidarHaberes)
        {
            return Task.CompletedTask;
        }

        var socioTexto = LiquidacionSocioId;
        if (!FormatosOperativos.TryParseUuid(socioTexto, out var socioId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del socio para liquidar haberes.");
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(FirmaCompensacionId, out var firmaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique el identificador de la firma de compensación.");
            return Task.CompletedTask;
        }

        var solicitud = new LiquidarHaberesSolicitud
        {
            SocioId = socioId.ToString("D"),
            AdmiteFirmaCompensacion = true,
            SolicitudCompensacionId = firmaId,
        };
        if (!string.IsNullOrWhiteSpace(PlazoDiasEstatutoTexto))
        {
            if (!int.TryParse(PlazoDiasEstatutoTexto.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var plazo) || plazo <= 0)
            {
                PublicarAviso(TipoNotificacion.Error, "El plazo estatutario en días debe ser un entero positivo.");
                return Task.CompletedTask;
            }

            solicitud.PlazoDiasEstatuto = plazo;
        }

        return EjecutarEscrituraAsync(
            "D3.LiquidarHaberes",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .LiquidarHaberesAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Liquidacion is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo calcular la liquidación de haberes." },
            r =>
            {
                var l = r.Liquidacion!;
                PagoSolicitudAprobacionId = PagoAprobadoPor = ResumenPagoLiquidacion = string.Empty;
                if (!string.IsNullOrEmpty(l.SolicitudCompensacionPendienteId))
                {
                    PagoLiquidacionId = string.Empty;
                    Canal.Operativo.SocioDeUltimaLiquidacionId = Canal.Operativo.UltimaLiquidacionId = null;
                    FirmaCompensacionId = l.SolicitudCompensacionPendienteId;
                    Canal.Operativo.UltimaSolicitudAprobacionId = FirmaCompensacionId;
                    ResumenLiquidacion = $"Compensación de {FormatosOperativos.FormatearDolares(l.DeudasCompensadasCentavos)} pendiente de firma. "
                        + $"Solicitud {FirmaCompensacionId}. Después de la aprobación, vuelva a calcular la liquidación.";
                    PublicarAviso(TipoNotificacion.Advertencia, "El supervisor debe aprobar la compensación antes de liquidar.");
                    return;
                }

                FirmaCompensacionId = string.Empty;
                Canal.Operativo.SocioDeUltimaLiquidacionId = solicitud.SocioId;
                Canal.Operativo.UltimaLiquidacionId = l.LiquidacionId;
                PagoLiquidacionId = l.LiquidacionId;
                ResumenLiquidacion = $"Liquidación {l.LiquidacionId} ({l.Estado}) · Bruto {FormatosOperativos.FormatearDolares(l.HaberesBrutosCentavos)} · "
                    + $"Compensado {FormatosOperativos.FormatearDolares(l.DeudasCompensadasCentavos)} · "
                    + $"Neto {FormatosOperativos.FormatearDolares(l.ValorNetoCentavos)} · Vence {FechaVisible.Formatear(l.FechaLimite)}";
                PublicarAviso(TipoNotificacion.Exito, $"Liquidación calculada: neto {FormatosOperativos.FormatearDolares(l.ValorNetoCentavos)}.");
            },
            ct);
    }

    [RelayCommand]
    private Task PagarLiquidacionAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedePagarLiquidacion)
        {
            return Task.CompletedTask;
        }

        var liqTexto = string.IsNullOrWhiteSpace(PagoLiquidacionId) ? LiquidacionOperativaParaFicha : PagoLiquidacionId;
        var turnoTexto = string.IsNullOrWhiteSpace(PagoTurnoId) ? Canal.Operativo.TurnoActivoId : PagoTurnoId;
        if (!FormatosOperativos.TryParseUuid(liqTexto, out var liquidacionId)
            || PagoMedio is not { } medio
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(PagoSolicitudAprobacionId, out var solicitudAprobacionId)
            || !FormatosOperativos.TryParseUuidOpcional(PagoAprobadoPor, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique el identificador de liquidación, medio de pago y identificadores opcionales.");
            return Task.CompletedTask;
        }

        var solicitud = new PagarLiquidacionHaberesSolicitud
        {
            LiquidacionId = liquidacionId.ToString("D"),
            MedioPago = medio.Codigo,
            TurnoId = turnoId,
            DocumentoSoporte = PagoDocumentoSoporte.Trim(),
            SolicitudAprobacionId = solicitudAprobacionId,
            AprobadoPor = aprobadoPor,
        };
        if (!string.IsNullOrWhiteSpace(PagoBeneficiarioFinal) || !string.IsNullOrWhiteSpace(PagoOrigenFondos))
        {
            if (!FormatosOperativos.TryParseUuidOpcional(PagoArchivoLicitudId, out var archivoLicitudId))
            {
                PublicarAviso(TipoNotificacion.Error, "El identificador del archivo de licitud debe ser un identificador válido.");
                return Task.CompletedTask;
            }

            solicitud.FormularioLicitud = new FormularioLicitudLiquidacionEntrada
            {
                BeneficiarioFinal = PagoBeneficiarioFinal.Trim(),
                OrigenFondos = PagoOrigenFondos.Trim(),
                DestinoFondos = PagoDestinoFondos.Trim(),
                Forma = PagoFormaLicitud.Trim(),
                ArchivoId = archivoLicitudId,
            };
        }

        return EjecutarEscrituraAsync(
            "D3.PagarLiquidacionHaberes",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .PagarLiquidacionHaberesAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Pago is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo pagar la liquidación." },
            r =>
            {
                var p = r.Pago!;
                if (p.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = p.SolicitudAprobacionId;
                    PagoSolicitudAprobacionId = p.SolicitudAprobacionId;
                    ResumenPagoLiquidacion = $"Pendiente de doble firma · Solicitud {p.SolicitudAprobacionId}";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Pago requiere autorización de supervisor (solicitud {p.SolicitudAprobacionId}).");
                    return;
                }

                ResumenPagoLiquidacion = $"Comprobante {p.Comprobante} · Asiento {p.NumeroAsiento} · Neto {FormatosOperativos.FormatearDolares(p.ValorNetoPagadoCentavos)} · Cuenta {p.EstadoCuenta}";
                PublicarAviso(TipoNotificacion.Exito, $"Liquidación pagada · Comprobante {p.Comprobante}.");
            },
            ct);
    }
    protected override void LimpiarFormulario() => LimpiarFormulario(limpiarBusqueda: true);

    private void LimpiarFormulario(bool limpiarBusqueda)
    {
        if (limpiarBusqueda)
        {
            Buscador.Texto = string.Empty;
        }

        _nombreSocio = null;
        LiquidacionSocioId = PlazoDiasEstatutoTexto = FirmaCompensacionId = ResumenLiquidacion = string.Empty;
        PagoLiquidacionId = PagoTurnoId = PagoDocumentoSoporte = PagoSolicitudAprobacionId = PagoAprobadoPor =
            PagoBeneficiarioFinal = PagoOrigenFondos = PagoDestinoFondos = PagoFormaLicitud = PagoArchivoLicitudId =
            ResumenPagoLiquidacion = string.Empty;
        PagoAprobadoPorSeleccionado = UsuariosDisponibles.FirstOrDefault();
        PagoMedio = null;
    }
}
