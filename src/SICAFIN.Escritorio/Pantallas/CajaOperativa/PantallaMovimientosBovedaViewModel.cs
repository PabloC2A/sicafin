using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.CajaOperativa;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Movimientos de efectivo entre caja de ventanilla y bóveda.</summary>
public sealed partial class PantallaMovimientosBovedaViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public string Titulo => "Movimientos con bóveda";

    /// <inheritdoc />
    public string Modulo => "Caja y ventanilla";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.MoverEfectivoConLaBoveda];


    public IReadOnlyList<OpcionSentidoBoveda> Sentidos { get; } =
    [
        new("DOTACION", "Dotación (bóveda a caja)"),
        new("DEVOLUCION", "Devolución (caja a bóveda)"),
    ];

    public ObservableCollection<OpcionCajaCatalogo> BovedasDisponibles { get; } =
        [new OpcionCajaCatalogo(string.Empty, "Bóveda predeterminada de la oficina", true)];

    public ObservableCollection<OpcionUsuarioCatalogo> SupervisoresDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado")];

    [ObservableProperty] public partial OpcionSentidoBoveda? Sentido { get; set; }
    [ObservableProperty] public partial string MontoTexto { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurno))]
    public partial string TurnoId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionCajaCatalogo? BovedaSeleccionada { get; set; }
    [ObservableProperty] public partial string BovedaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CodigoTipoTransaccion { get; set; } = string.Empty;
    [ObservableProperty] public partial string DocumentoSoporte { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenAprobacion))]
    public partial string SolicitudAprobacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionUsuarioCatalogo? SupervisorSeleccionado { get; set; }
    [ObservableProperty] public partial string AprobadoPor { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenMovimiento { get; private set; } = string.Empty;

    public string ResumenTurno => !string.IsNullOrWhiteSpace(TurnoId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Se utilizará el turno abierto de su usuario.";

    public string ResumenAprobacion => string.IsNullOrWhiteSpace(SolicitudAprobacionId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada desde la sesión.";

    partial void OnBovedaSeleccionadaChanged(OpcionCajaCatalogo? value) =>
        BovedaId = value?.CajaId ?? string.Empty;

    partial void OnSupervisorSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        AprobadoPor = value?.UsuarioId ?? string.Empty;

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        PrecargarDesdeSesion();
        var (cajas, _) = await ConsultasRapidasCanal.ListarCajasDisponiblesAsync(Canal, Plazo(), ct);
        BovedasDisponibles.Clear();
        BovedasDisponibles.Add(new OpcionCajaCatalogo(string.Empty, "Bóveda predeterminada de la oficina", true));
        foreach (var caja in cajas.Where(static c => c.EsFondo))
        {
            BovedasDisponibles.Add(caja);
        }

        BovedaSeleccionada = BovedasDisponibles[0];

        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        SupervisoresDisponibles.Clear();
        SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
        foreach (var usuario in usuarios)
        {
            SupervisoresDisponibles.Add(usuario);
        }

        SupervisorSeleccionado = SupervisoresDisponibles[0];
        OnPropertyChanged(nameof(ResumenTurno));
        OnPropertyChanged(nameof(ResumenAprobacion));
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (!string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId))
        {
            TurnoId = Canal.Operativo.TurnoActivoId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.UltimaSolicitudAprobacionId))
        {
            SolicitudAprobacionId = Canal.Operativo.UltimaSolicitudAprobacionId;
        }
    }

    [RelayCommand]
    private Task RegistrarMovimientoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || Sentido is not { } sentido)
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione el sentido del movimiento con bóveda.");
            return Task.CompletedTask;
        }

        var turnoTexto = string.IsNullOrWhiteSpace(TurnoId) ? Canal.Operativo.TurnoActivoId : TurnoId;
        if (!FormatosOperativos.TryParseCentavos(MontoTexto, out var montoCentavos)
            || !FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(BovedaId, out var bovedaId)
            || !FormatosOperativos.TryParseUuidOpcional(SolicitudAprobacionId, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(AprobadoPor, out var aprobadoPor))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique el monto positivo y los identificadores opcionales de turno, bóveda o aprobación.");
            return Task.CompletedTask;
        }

        var solicitud = new MoverEfectivoConLaBovedaSolicitud
        {
            Sentido = sentido.Codigo,
            Monto = new Dinero { Centavos = montoCentavos },
            TurnoId = turnoId,
            BovedaId = bovedaId,
            CodigoTipoTransaccion = CodigoTipoTransaccion.Trim(),
            DocumentoSoporte = DocumentoSoporte.Trim(),
            SolicitudAprobacionId = solAprobId,
            AprobadoPor = aprobadoPor,
        };

        return EjecutarEscrituraAsync(
            "D1.MoverEfectivoConLaBoveda",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .MoverEfectivoConLaBovedaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo mover efectivo con la bóveda." },
            r =>
            {
                if (r.PendienteDobleFirma)
                {
                    Canal.Operativo.UltimaSolicitudAprobacionId = r.SolicitudAprobacionId;
                    SolicitudAprobacionId = r.SolicitudAprobacionId;
                    ResumenMovimiento = "Pendiente de doble firma · Solicitud vinculada.";
                    PublicarAviso(TipoNotificacion.Advertencia, $"Movimiento con bóveda pendiente de doble firma ({r.SolicitudAprobacionId}).");
                    return;
                }

                var etiquetaSentido = r.Sentido switch
                {
                    "DOTACION" => "Dotación de efectivo",
                    "DEVOLUCION" => "Devolución a bóveda",
                    "ENTREGA" => "Entrega de efectivo",
                    _ => "Movimiento de efectivo",
                };
                ResumenMovimiento = $"{etiquetaSentido} · Comp. {r.Comprobante} · Asiento {r.NumeroAsiento} · "
                    + $"Saldo turno {FormatosOperativos.FormatearDolares(r.SaldoTurnoResultante?.Centavos ?? 0)} / Límite {FormatosOperativos.FormatearDolares(r.LimiteEfectivoCaja?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"{etiquetaSentido} confirmado · Comprobante {r.Comprobante}.");
            },
            ct);
    }

    protected override void AlLiberar() => base.AlLiberar();

    protected override void LimpiarFormulario()
    {
        Sentido = null;
        MontoTexto = TurnoId = BovedaId = CodigoTipoTransaccion = DocumentoSoporte =
            SolicitudAprobacionId = AprobadoPor = ResumenMovimiento = string.Empty;
        BovedasDisponibles.Clear();
        BovedasDisponibles.Add(new OpcionCajaCatalogo(string.Empty, "Bóveda predeterminada de la oficina", true));
        BovedaSeleccionada = BovedasDisponibles[0];
        SupervisoresDisponibles.Clear();
        SupervisoresDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin supervisor asignado"));
        SupervisorSeleccionado = SupervisoresDisponibles[0];
    }

    public sealed record OpcionSentidoBoveda(string Codigo, string Etiqueta);
}
