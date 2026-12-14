using System.Collections.ObjectModel;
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

    public string ResumenCreditoCastigo => !string.IsNullOrWhiteSpace(CreditoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoCreditoId)
        ? "Crédito en categoría E vinculado desde la sesión."
        : "Consulte o seleccione el crédito previamente y presione Precargar desde sesión.";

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
        ResolucionSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        SupervisorSeleccionado = SupervisoresDisponibles.FirstOrDefault();
    }
}
