using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed record FormularioNotaDebitoCredito(PantallaNotasDebitoCreditoViewModel Pantalla);

/// <summary>Nota de débito o crédito contable registrada durante la sesión.</summary>
public sealed record FilaNotaContableTabla(
    string Comprobante,
    string NumeroAsiento,
    string NumeroCuenta,
    string TipoNota,
    string Monto,
    string SaldoResultante,
    string FechaContable);

/// <summary>Registro de notas de débito y crédito sobre cuentas de ahorro.</summary>
public sealed partial class PantallaNotasDebitoCreditoViewModel(CanalServicio canal)
    : PantallaConConfirmacionViewModel(canal), IPantalla
{
    private readonly List<FilaNotaContableTabla> _notas = [];

    /// <inheritdoc />
    public string Titulo => "Notas de débito y crédito";

    /// <inheritdoc />
    public string Modulo => "Registro y cierre";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarNotaDeDebitoODeCredito];


    public IReadOnlyList<string> TiposNota { get; } = ["Débito", "Crédito"];

    public ObservableCollection<OpcionUsuarioCatalogo> SupervisoresDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado")];

    public PaginadorLista<FilaNotaContableTabla> PaginadorNotas { get; } = new(8);

    [ObservableProperty] public partial string TextoBusqueda { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCuentaAhorro))]
    public partial string CuentaAhorroId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenCuentaAhorro))]
    public partial string NumeroCuenta { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TipoNotaVisible))]
    public partial string TipoNota { get; set; } = "DEBITO";
    [ObservableProperty] public partial string MontoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string Motivo { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoporte { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAprobacionNota))]
    public partial string SolicitudAprobacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorSeleccionado { get; set; }
    [ObservableProperty] public partial string AprobadoPor { get; set; } = string.Empty;
    [ObservableProperty] public partial bool PendienteDobleFirma { get; private set; }
    [ObservableProperty] public partial string ResumenNota { get; private set; } = string.Empty;

    public string TipoNotaVisible
    {
        get => EtiquetaTipoNota(TipoNota);
        set => TipoNota = value == "Crédito" ? "CREDITO" : "DEBITO";
    }

    private static string EtiquetaTipoNota(string tipo) => tipo.Trim().ToUpperInvariant() switch
    {
        "CREDITO" => "Crédito",
        "DEBITO" => "Débito",
        _ => "Tipo de nota no disponible",
    };

    internal void AlDesmontarVista() => CancelarConfirmacion();

    private bool CoincideContexto(RegistrarNotaDebitoOCreditoSolicitud solicitud)
    {
        var aprobacion = string.IsNullOrWhiteSpace(SolicitudAprobacionId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId
            : SolicitudAprobacionId;

        return FormatosOperativos.TryParseUuidOpcional(CuentaAhorroId, out var cuenta)
            && FormatosOperativos.TryParseUuidOpcional(aprobacion, out var aprobacionId)
            && FormatosOperativos.TryParseUuidOpcional(AprobadoPor, out var supervisor)
            && FormatosOperativos.TryParseCentavos(MontoTexto, out var monto)
            && solicitud.CuentaAhorroId == cuenta
            && solicitud.NumeroCuenta == NumeroCuenta.Trim()
            && solicitud.SolicitudAprobacionId == aprobacionId
            && solicitud.AprobadoPor == supervisor
            && solicitud.TipoNota == TipoNota
            && solicitud.Monto.Centavos == monto
            && solicitud.Motivo == Motivo.Trim()
            && solicitud.DocumentoSoporte == DocumentoSoporte.Trim();
    }

    public string ResumenCuentaAhorro => !string.IsNullOrWhiteSpace(NumeroCuenta)
        ? $"Cuenta N.º {NumeroCuenta.Trim()}"
        : !string.IsNullOrWhiteSpace(CuentaAhorroId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimaCuentaAhorroId)
            ? "Cuenta de ahorro vinculada desde la sesión."
            : "Ingrese el número de cuenta de ahorro.";

    public string ResumenAprobacionNota => !string.IsNullOrWhiteSpace(SolicitudAprobacionId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimaSolicitudAprobacionId)
        ? "Solicitud de doble firma vinculada desde la sesión."
        : "Sin solicitud de doble firma vinculada.";

    partial void OnSupervisorSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        AprobadoPor = value?.UsuarioId ?? string.Empty;

    partial void OnTextoBusquedaChanged(string value) => AplicarFiltroNotas();

    [RelayCommand]
    private void LimpiarBusquedaNotas() => TextoBusqueda = string.Empty;

    [RelayCommand]
    private void BuscarNotas() => AplicarFiltroNotas();

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(CuentaAhorroId) && Canal.Operativo.UltimaCuentaAhorroId is { Length: > 0 } cuentaId)
        {
            CuentaAhorroId = cuentaId;
        }

        if (string.IsNullOrWhiteSpace(NumeroCuenta) && Canal.Operativo.UltimoNumeroCuenta is { Length: > 0 } numero)
        {
            NumeroCuenta = numero;
        }

        if (string.IsNullOrWhiteSpace(SolicitudAprobacionId) && Canal.Operativo.UltimaSolicitudAprobacionId is { Length: > 0 } solId)
        {
            SolicitudAprobacionId = solId;
        }

        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        SupervisoresDisponibles.Clear();
        SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
        foreach (var u in usuarios)
        {
            SupervisoresDisponibles.Add(u);
        }

        if (string.IsNullOrWhiteSpace(AprobadoPor))
        {
            SupervisorSeleccionado = SupervisoresDisponibles[0];
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimaCuentaAhorroId is { Length: > 0 } cuentaId)
        {
            CuentaAhorroId = cuentaId;
        }

        if (Canal.Operativo.UltimoNumeroCuenta is { Length: > 0 } numero)
        {
            NumeroCuenta = numero;
        }

        if (Canal.Operativo.UltimaSolicitudAprobacionId is { Length: > 0 } solId)
        {
            SolicitudAprobacionId = solId;
        }
    }

    [RelayCommand]
    private void AbrirFormularioNota()
    {
        if (PuedeEditar && !Ocupado)
        {
            AbrirModalFlotante(new FormularioNotaDebitoCredito(this), 680);
        }
    }

    [RelayCommand]
    private void RegistrarNota()
    {
        if (!PuedeEditar)
        {
            return;
        }

        var solAprobTexto = string.IsNullOrWhiteSpace(SolicitudAprobacionId)
            ? Canal.Operativo.UltimaSolicitudAprobacionId
            : SolicitudAprobacionId;
        if (!FormatosOperativos.TryParseUuidOpcional(CuentaAhorroId, out var cuentaId)
            || !FormatosOperativos.TryParseUuidOpcional(solAprobTexto, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPor, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Uno de los identificadores ingresados es inválido.");
            return;
        }

        var numero = NumeroCuenta.Trim();
        if (cuentaId.Length == 0 && numero.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el número de cuenta de ahorro o precargue la cuenta desde la sesión.");
            return;
        }

        if (!FormatosOperativos.TryParseCentavos(MontoTexto, out var monto)
            || string.IsNullOrWhiteSpace(Motivo)
            || string.IsNullOrWhiteSpace(DocumentoSoporte))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un monto positivo en USD, el documento soporte y el motivo de la nota.");
            return;
        }

        var tipo = TipoNota;
        var solicitud = new RegistrarNotaDebitoOCreditoSolicitud
        {
            CuentaAhorroId = cuentaId,
            NumeroCuenta = numero,
            TipoNota = tipo,
            Monto = new Dinero { Centavos = monto },
            Motivo = Motivo.Trim(),
            DocumentoSoporte = DocumentoSoporte.Trim(),
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
        };

        CerrarFormularioFlotanteAlExito();
        PrepararConfirmacion(
            $"Confirmar nota de {EtiquetaTipoNota(tipo).ToLowerInvariant()}",
            "Verifique cuenta, tipo de nota e importe antes de aplicar la afectación contable.",
            $"Cuenta: {(numero.Length > 0 ? numero : "Cuenta vinculada")}\nTipo: {(tipo == "CREDITO" ? "Crédito" : "Débito")}\nImporte: {FormatosOperativos.FormatearDolares(monto)}\nMotivo: {solicitud.Motivo}",
            "Registrar nota",
            token => EnviarNotaAsync(solicitud, token),
            () => UsuarioActualId is not null && PuedeEditar && CoincideContexto(solicitud));
    }

    private Task EnviarNotaAsync(RegistrarNotaDebitoOCreditoSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            OperacionesIdempotentes.RegistrarNotaDebitoCredito,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .RegistrarNotaDebitoOCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar la nota contable." },
            r =>
            {
                CerrarFormularioFlotanteAlExito();
                if (!string.IsNullOrWhiteSpace(r.CuentaAhorroId))
                {
                    Canal.Operativo.UltimaCuentaAhorroId = r.CuentaAhorroId;
                }

                if (!string.IsNullOrWhiteSpace(r.NumeroCuenta))
                {
                    Canal.Operativo.UltimoNumeroCuenta = r.NumeroCuenta;
                }

                PendienteDobleFirma = r.PendienteDobleFirma;
                if (PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = r.SolicitudAprobacionId;
                    SolicitudAprobacionId = r.SolicitudAprobacionId;
                    ResumenNota = $"Pendiente de doble firma · Tipo {(r.TipoNota == "CREDITO" ? "Crédito" : "Débito")}";
                    PublicarAviso(TipoNotificacion.Advertencia, "La nota requiere doble firma antes de contabilizarse.");
                    return;
                }

                Canal.Operativo.UltimoAsientoId = r.AsientoId;
                _notas.Insert(0, new FilaNotaContableTabla(
                    r.Comprobante,
                    r.NumeroAsiento,
                    r.NumeroCuenta,
                    EtiquetaTipoNota(r.TipoNota),
                    FormatosOperativos.FormatearDolares(r.Monto?.Centavos ?? 0),
                    FormatosOperativos.FormatearDolares(r.SaldoResultante?.Centavos ?? 0),
                    r.FechaContable));
                AplicarFiltroNotas();

                var alertasTexto = r.Alertas.Count > 0
                    ? "\nAlertas: " + string.Join(" | ", r.Alertas.Select(a => $"{a.Mensaje}"))
                    : string.Empty;
                ResumenNota =
                    $"Comprobante {r.Comprobante} · Asiento {r.NumeroAsiento} · Saldo resultante {FormatosOperativos.FormatearDolares(r.SaldoResultante?.Centavos ?? 0)}" +
                    alertasTexto;
                PublicarAviso(TipoNotificacion.Exito, $"Nota de {EtiquetaTipoNota(r.TipoNota).ToLowerInvariant()} registrada ({r.Comprobante}).");
            },
            ct);

    private void AplicarFiltroNotas()
    {
        var termino = TextoBusqueda.Trim();
        if (termino.Length == 0)
        {
            PaginadorNotas.RefrescarFuente(_notas);
            return;
        }

        var filtradas = _notas.Where(n =>
            n.Comprobante.Contains(termino, StringComparison.OrdinalIgnoreCase)
            || n.NumeroAsiento.Contains(termino, StringComparison.OrdinalIgnoreCase)
            || n.NumeroCuenta.Contains(termino, StringComparison.OrdinalIgnoreCase)
            || n.TipoNota.Contains(termino, StringComparison.OrdinalIgnoreCase)).ToList();
        PaginadorNotas.RefrescarFuente(filtradas);
    }

    protected override void LimpiarFormulario()
    {
        TextoBusqueda = string.Empty;
        CancelarConfirmacion();
        CuentaAhorroId = NumeroCuenta = MontoTexto = Motivo = DocumentoSoporte =
            SolicitudAprobacionId = AprobadoPor = ResumenNota = string.Empty;
        TipoNota = "DEBITO";
        PendienteDobleFirma = false;
        SupervisorSeleccionado = SupervisoresDisponibles.FirstOrDefault();
        _notas.Clear();
        PaginadorNotas.RefrescarFuente(_notas);
    }
}
