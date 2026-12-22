using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.RiesgoCrediticio;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Castigo contable y financiero de créditos provisionados al 100 %.</summary>
public sealed partial class PantallaCastigoCreditoViewModel : PantallaConConfirmacionViewModel, IPantalla
{
    private OpcionBusquedaCredito? _creditoSeleccionado;

    public PantallaCastigoCreditoViewModel(CanalServicio canal)
        : base(canal)
    {
        BuscadorCredito = new BuscadorCreditoPredictivoViewModel(canal, SeleccionarCreditoAsync,
            estado: "VIGENTE", alInvalidarSeleccion: LimpiarCreditoSeleccionado);
    }

    public BuscadorCreditoPredictivoViewModel BuscadorCredito { get; }

    private Task SeleccionarCreditoAsync(OpcionBusquedaCredito opcion)
    {
        if (PuedeEditar)
        {
            CancelarConfirmacion();
            _creditoSeleccionado = opcion;
            CreditoId = opcion.CreditoId;
            OnPropertyChanged(nameof(ResumenCreditoCastigo));
        }

        return Task.CompletedTask;
    }

    private void LimpiarCreditoSeleccionado()
    {
        CancelarConfirmacion();
        _creditoSeleccionado = null;
        CreditoId = string.Empty;
        OnPropertyChanged(nameof(ResumenCreditoCastigo));
    }
    internal void AlDesmontarVista()
    {
        CancelarConfirmacion();
    }

    /// <inheritdoc />
    public string Titulo => "Castigo de créditos";

    /// <inheritdoc />
    public string Modulo => "Riesgo de cartera";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.CastigarCredito];


    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } =
        [new OpcionResolucionOrganoCatalogo(string.Empty, "Seleccione una resolución aprobada")];

    public ObservableCollection<OpcionUsuarioCatalogo> SupervisoresDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado")];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCreditoCastigo))]
    public partial string CreditoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionSeleccionada { get; set; }
    [ObservableProperty] public partial string ResolucionId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAprobacionCastigo))]
    public partial string SolicitudAprobacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorSeleccionado { get; set; }
    [ObservableProperty] public partial string AprobadoPor { get; set; } = string.Empty;
    [ObservableProperty] public partial bool PorIncobrabilidad { get; set; } = true;
    [ObservableProperty] public partial string DocumentoSoporte { get; set; } = string.Empty;
    [ObservableProperty] public partial string Glosa { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCastigo { get; private set; } = string.Empty;

    public string ResumenCreditoCastigo => FormatosOperativos.TryParseUuid(CreditoId, out var creditoId)
        ? ReferenciaCredito(creditoId.ToString("D"))
        : "Seleccione un crédito vigente.";

    private string ReferenciaCredito(string creditoId)
    {
        if (_creditoSeleccionado is { } elegido && string.Equals(creditoId, elegido.CreditoId, StringComparison.OrdinalIgnoreCase))
        {
            return elegido.Etiqueta;
        }

        return string.Equals(creditoId, Canal.Operativo.UltimoCreditoId, StringComparison.OrdinalIgnoreCase)
            && Canal.Operativo.UltimoNumeroOperacionCredito is { Length: > 0 } operacion
                ? $"Operación: {operacion}"
                : $"Referencia del crédito: {creditoId[^8..].ToUpperInvariant()}";
    }

    public string ResumenAprobacionCastigo => !string.IsNullOrWhiteSpace(SolicitudAprobacionId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimaSolicitudAprobacionId)
        ? "Solicitud de doble firma vinculada desde la sesión."
        : "Sin solicitud de doble firma vinculada.";

    partial void OnResolucionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionId)))
        {
            ResolucionId = value.ResolucionId;
        }
    }

    partial void OnSupervisorSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        AprobadoPor = value?.UsuarioId ?? string.Empty;

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var (_, resoluciones, _) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        ResolucionesDisponibles.Clear();
        ResolucionesDisponibles.Add(new OpcionResolucionOrganoCatalogo(string.Empty, "Seleccione una resolución aprobada"));
        foreach (var res in resoluciones)
        {
            ResolucionesDisponibles.Add(res);
        }

        if (string.IsNullOrWhiteSpace(ResolucionId))
        {
            ResolucionSeleccionada = ResolucionesDisponibles[0];
        }

        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        SupervisoresDisponibles.Clear();
        SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
        foreach (var usuario in usuarios)
        {
            SupervisoresDisponibles.Add(usuario);
        }

        if (string.IsNullOrWhiteSpace(AprobadoPor))
        {
            SupervisorSeleccionado = SupervisoresDisponibles[0];
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoCreditoId is { Length: > 0 } creditoId)
        {
            _creditoSeleccionado = null;
            CreditoId = creditoId;
            BuscadorCredito.EstablecerTexto(Canal.Operativo.UltimoNumeroOperacionCredito ?? string.Empty);
            OnPropertyChanged(nameof(ResumenCreditoCastigo));
        }

        if (Canal.Operativo.UltimaSolicitudAprobacionId is { Length: > 0 } solId)
        {
            SolicitudAprobacionId = solId;
        }
    }

    [RelayCommand]
    private void CastigarCredito()
    {
        if (!PuedeEditar)
        {
            return;
        }

        var solTexto = string.IsNullOrWhiteSpace(SolicitudAprobacionId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId
            : SolicitudAprobacionId;
        if (!FormatosOperativos.TryParseUuid(CreditoId, out var creditoId)
            || !FormatosOperativos.TryParseUuid(ResolucionId, out var resolucionId)
            || !FormatosOperativos.TryParseUuidOpcional(solTexto, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPor, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione el crédito y la resolución del órgano, y revise los datos opcionales.");
            return;
        }

        var solicitud = new CastigarCreditoSolicitud
        {
            CreditoId = creditoId.ToString("D"),
            ResolucionId = resolucionId.ToString("D"),
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
            PorIncobrabilidad = PorIncobrabilidad,
            DocumentoSoporte = DocumentoSoporte.Trim(),
            Glosa = Glosa.Trim(),
        };
        var resolucionVisible = ResolucionesDisponibles
            .FirstOrDefault(resolucion => string.Equals(resolucion.ResolucionId, solicitud.ResolucionId, StringComparison.Ordinal))
            ?.Etiqueta ?? "Resolución aprobada seleccionada";

        PrepararConfirmacion(
            "Confirmar castigo de crédito",
            "Esta acción castiga el crédito contra cuentas de orden y regulariza sus intereses devengados.",
            $"{ReferenciaCredito(solicitud.CreditoId)}\n{resolucionVisible}\n" +
            $"{(string.IsNullOrWhiteSpace(solicitud.SolicitudAprobacionId) ? "Sin solicitud de doble firma" : "Solicitud de doble firma vinculada")}\n" +
            $"Por incobrabilidad: {(PorIncobrabilidad ? "Sí" : "No")}",
            "Castigar crédito",
            token => EnviarCastigoAsync(solicitud, token),
            () => UsuarioActualId is not null && PuedeEditar && ContextoCapturadoSigueVigente(solicitud));
    }

    private bool ContextoCapturadoSigueVigente(CastigarCreditoSolicitud solicitud)
    {
        var solicitudActual = string.IsNullOrWhiteSpace(SolicitudAprobacionId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId
            : SolicitudAprobacionId;
        return FormatosOperativos.TryParseUuid(CreditoId, out var creditoId)
            && FormatosOperativos.TryParseUuid(solicitud.CreditoId, out var creditoCapturado)
            && creditoId == creditoCapturado
            && FormatosOperativos.TryParseUuid(ResolucionId, out var resolucionId)
            && FormatosOperativos.TryParseUuid(solicitud.ResolucionId, out var resolucionCapturada)
            && resolucionId == resolucionCapturada
            && FormatosOperativos.TryParseUuidOpcional(solicitudActual, out var aprobacionActual)
            && FormatosOperativos.TryParseUuidOpcional(solicitud.SolicitudAprobacionId, out var aprobacionCapturada)
            && string.Equals(aprobacionActual, aprobacionCapturada, StringComparison.Ordinal)
            && FormatosOperativos.TryParseUuidOpcional(AprobadoPor, out var aprobadorActual)
            && FormatosOperativos.TryParseUuidOpcional(solicitud.AprobadoPor, out var aprobadorCapturado)
            && string.Equals(aprobadorActual, aprobadorCapturado, StringComparison.Ordinal)
            && PorIncobrabilidad == solicitud.PorIncobrabilidad
            && string.Equals(DocumentoSoporte.Trim(), solicitud.DocumentoSoporte, StringComparison.Ordinal)
            && string.Equals(Glosa.Trim(), solicitud.Glosa, StringComparison.Ordinal);
    }

    private Task EnviarCastigoAsync(CastigarCreditoSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            "D7.CastigarCredito",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioRiesgoYProvisiones.ServicioRiesgoYProvisionesClient>()
                    .CastigarCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Castigo is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo castigar el crédito." },
            r =>
            {
                var c = r.Castigo!;
                Canal.Operativo.UltimoCreditoId = c.CreditoId;
                Canal.Operativo.UltimoAsientoId = c.AsientoId;
                ResumenCastigo =
                    $"Castigo registrado · Operación {c.NumeroOperacion} ({EtiquetaEstadoCredito(c.EstadoCreditoResultante)}) · Capital {FormatosOperativos.FormatearDolares(c.Capital?.Centavos ?? 0)} · " +
                    $"Intereses regularizados {FormatosOperativos.FormatearDolares(c.InteresesRegularizados?.Centavos ?? 0)} · Comprobante {c.Comprobante} · Asiento {c.NumeroAsiento}";
                PublicarAviso(TipoNotificacion.Exito, $"Crédito castigado ({c.NumeroOperacion}).");
            },
            ct);

    private static string EtiquetaEstadoCredito(string estado) => estado.Trim().ToUpperInvariant() switch
    {
        "VIGENTE" => "Vigente",
        "CONCEDIDO" => "Concedido",
        "CANCELADO" => "Cancelado",
        "CASTIGADO" => "Castigado",
        _ => "Actualizado",
    };

    protected override void AlLiberar()
    {
        BuscadorCredito.Dispose();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        CancelarConfirmacion();
        BuscadorCredito.Limpiar();
        CreditoId = ResolucionId = SolicitudAprobacionId = AprobadoPor = DocumentoSoporte = Glosa = ResumenCastigo = string.Empty;
        PorIncobrabilidad = true;
        ResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        SupervisorSeleccionado = SupervisoresDisponibles.FirstOrDefault();
    }
}
