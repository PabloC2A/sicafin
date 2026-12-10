using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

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
    public IReadOnlyList<string> Permisos { get; } = ["d8.registrar_nota_de_debito_o_de_credito"];

    internal override string RolRequerido => "CONTADOR";

    public IReadOnlyList<string> TiposNota { get; } = ["DEBITO", "CREDITO"];

    public PaginadorLista<FilaNotaContableTabla> PaginadorNotas { get; } = new(8);

    [ObservableProperty] public partial string CuentaAhorroId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroCuenta { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoNota { get; set; } = "DEBITO";
    [ObservableProperty] public partial string MontoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string Motivo { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoporte { get; set; } = string.Empty;
    [ObservableProperty] public partial string SolicitudAprobacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AprobadoPor { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenNota { get; private set; } = string.Empty;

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
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la cuenta de ahorro o su número de cuenta.");
            return;
        }

        if (!FormatosOperativos.TryParseCentavos(MontoTexto, out var monto) || string.IsNullOrWhiteSpace(Motivo))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un monto positivo en USD y el motivo de la nota.");
            return;
        }

        var tipo = string.IsNullOrWhiteSpace(TipoNota) ? "DEBITO" : TipoNota;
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

        PrepararConfirmacion(
            $"Confirmar nota de {tipo.ToLowerInvariant()}",
            "Verifique cuenta, tipo de nota e importe antes de aplicar la afectación contable.",
            $"Cuenta: {(numero.Length > 0 ? numero : cuentaId)}\nTipo: {tipo}\nImporte: {FormatosOperativos.FormatearDolares(monto)}\nMotivo: {solicitud.Motivo}",
            "Registrar nota",
            token => EnviarNotaAsync(solicitud, token),
            () => UsuarioActualId is not null && PuedeEditar);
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
                if (!string.IsNullOrWhiteSpace(r.CuentaAhorroId))
                {
                    Canal.Operativo.UltimaCuentaAhorroId = r.CuentaAhorroId;
                }

                if (!string.IsNullOrWhiteSpace(r.NumeroCuenta))
                {
                    Canal.Operativo.UltimoNumeroCuenta = r.NumeroCuenta;
                }

                if (r.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = r.SolicitudAprobacionId;
                    SolicitudAprobacionId = r.SolicitudAprobacionId;
                    ResumenNota = $"Pendiente de doble firma · Solicitud {r.SolicitudAprobacionId} · Tipo {r.TipoNota}";
                    PublicarAviso(TipoNotificacion.Advertencia, "La nota requiere doble firma antes de contabilizarse.");
                    return;
                }

                Canal.Operativo.UltimoAsientoId = r.AsientoId;
                _notas.Insert(0, new FilaNotaContableTabla(
                    r.Comprobante,
                    r.NumeroAsiento,
                    r.NumeroCuenta,
                    r.TipoNota,
                    FormatosOperativos.FormatearDolares(r.Monto?.Centavos ?? 0),
                    FormatosOperativos.FormatearDolares(r.SaldoResultante?.Centavos ?? 0),
                    r.FechaContable));
                PaginadorNotas.RefrescarFuente(_notas);

                var alertasTexto = r.Alertas.Count > 0
                    ? "\nAlertas: " + string.Join(" | ", r.Alertas.Select(a => $"{a.Codigo}: {a.Mensaje}"))
                    : string.Empty;
                ResumenNota =
                    $"Comprobante {r.Comprobante} · Asiento {r.NumeroAsiento} · Saldo resultante {FormatosOperativos.FormatearDolares(r.SaldoResultante?.Centavos ?? 0)}" +
                    alertasTexto;
                PublicarAviso(TipoNotificacion.Exito, $"Nota de {r.TipoNota} registrada ({r.Comprobante}).");
            },
            ct);

    protected override void LimpiarFormulario()
    {
        CancelarConfirmacion();
        CuentaAhorroId = NumeroCuenta = MontoTexto = Motivo = DocumentoSoporte =
            SolicitudAprobacionId = AprobadoPor = ResumenNota = string.Empty;
        TipoNota = "DEBITO";
        _notas.Clear();
        PaginadorNotas.RefrescarFuente(_notas);
    }
}
