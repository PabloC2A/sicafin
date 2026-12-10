using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.RiesgoCrediticio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Castigo contable y financiero de créditos provisionados al 100 %.</summary>
public sealed partial class PantallaCastigoCreditoViewModel(CanalServicio canal)
    : PantallaConConfirmacionViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public string Titulo => "Castigo de créditos";

    /// <inheritdoc />
    public string Modulo => "Riesgo de cartera";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d7.castigar_credito"];

    internal override string RolRequerido => "CONTADOR";

    [ObservableProperty] public partial string CreditoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResolucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudAprobacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AprobadoPor { get; set; } = string.Empty;
    [ObservableProperty] public partial bool PorIncobrabilidad { get; set; } = true;
    [ObservableProperty] public partial string DocumentoSoporte { get; set; } = string.Empty;
    [ObservableProperty] public partial string Glosa { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCastigo { get; private set; } = string.Empty;

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoCreditoId is { Length: > 0 } creditoId)
        {
            CreditoId = creditoId;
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

        var credTexto = string.IsNullOrWhiteSpace(CreditoId) ? Canal.Operativo.UltimoCreditoId : CreditoId;
        var solTexto = string.IsNullOrWhiteSpace(SolicitudAprobacionId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId
            : SolicitudAprobacionId;
        if (!FormatosOperativos.TryParseUuid(credTexto, out var creditoId)
            || !FormatosOperativos.TryParseUuid(ResolucionId, out var resolucionId)
            || !FormatosOperativos.TryParseUuidOpcional(solTexto, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPor, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador válido del crédito, resolución del órgano y identificadores opcionales.");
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

        PrepararConfirmacion(
            "Confirmar castigo de crédito",
            "Esta acción castiga el crédito contra cuentas de orden y regulariza sus intereses devengados.",
            $"Crédito ID: {solicitud.CreditoId}\nResolución ID: {solicitud.ResolucionId}\nPor incobrabilidad: {(PorIncobrabilidad ? "Sí" : "No")}",
            "Castigar crédito",
            token => EnviarCastigoAsync(solicitud, token),
            () => UsuarioActualId is not null && PuedeEditar);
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
                    $"Castigo {c.CastigoId} · Operación {c.NumeroOperacion} ({c.EstadoCreditoResultante}) · Capital {FormatosOperativos.FormatearDolares(c.Capital?.Centavos ?? 0)} · " +
                    $"Intereses regularizados {FormatosOperativos.FormatearDolares(c.InteresesRegularizados?.Centavos ?? 0)} · Comprobante {c.Comprobante} · Asiento {c.NumeroAsiento}";
                PublicarAviso(TipoNotificacion.Exito, $"Crédito castigado ({c.NumeroOperacion}).");
            },
            ct);

    protected override void LimpiarFormulario()
    {
        CancelarConfirmacion();
        CreditoId = ResolucionId = SolicitudAprobacionId = AprobadoPor = DocumentoSoporte = Glosa = ResumenCastigo = string.Empty;
        PorIncobrabilidad = true;
    }
}
