using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Ajuste manual por empleado y concepto incluido al liquidar rol.</summary>
public sealed record FilaAjusteNominaEntrada(
    string EmpleadoId,
    string ConceptoNominaId,
    long ValorCentavos,
    string ValorTexto)
{
    public string EmpleadoReferencia => Guid.TryParse(EmpleadoId, out var id) ? $"Ref. {id.ToString("N")[..8].ToUpperInvariant()}" : "Sin referencia";
    public string ConceptoReferencia => Guid.TryParse(ConceptoNominaId, out var id) ? $"Ref. {id.ToString("N")[..8].ToUpperInvariant()}" : "Sin referencia";
}

/// <summary>Detalle calculado por empleado y concepto en la respuesta del rol de pagos.</summary>
public sealed record FilaDetalleRolPagosTabla(
    string EmpleadoReferencia,
    string CodigoConcepto,
    string TipoConcepto,
    string Base,
    string Valor);

/// <summary>Liquidación y aprobación contable del rol de pagos.</summary>
public sealed partial class PantallaNominaViewModel(CanalServicio canal)
    : PantallaConConfirmacionViewModel(canal), IPantalla
{
    private readonly List<FilaDetalleRolPagosTabla> _detalles = [];

    [ObservableProperty] public partial bool PuedeOperarNomina { get; private set; }
    [ObservableProperty] public partial string IngresosRol { get; private set; } = "—";
    [ObservableProperty] public partial string DescuentosRol { get; private set; } = "—";
    [ObservableProperty] public partial string NetoRol { get; private set; } = "—";
    [ObservableProperty] public partial string PeriodoRol { get; private set; } = "Sin liquidación";
    public string ReferenciaRol => string.IsNullOrWhiteSpace(RolPagosAprobarId) ? "Sin rol vinculado" : Referencia(RolPagosAprobarId);
    public string ReferenciaSolicitud => string.IsNullOrWhiteSpace(SolicitudAprobacionRolId) ? "Sin solicitud de doble firma" : Referencia(SolicitudAprobacionRolId);

    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        PuedeOperarNomina = sesion.TieneCapacidad(CatalogoPermisos.LiquidarRolDePagos);
        if (!PuedeOperarNomina)
        {
            CancelarConfirmacion();
        }
    }

    private static string Referencia(string id) =>
        Guid.TryParse(id, out var valor) ? $"Ref. {valor.ToString("N")[..8].ToUpperInvariant()}" : "Sin referencia";

    /// <inheritdoc />
    public string Titulo => "Nómina";

    /// <inheritdoc />
    public string Modulo => "Registro y cierre";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.LiquidarRolDePagos];


    public ObservableCollection<FilaAjusteNominaEntrada> AjustesManuales { get; } = [];
    public PaginadorLista<FilaDetalleRolPagosTabla> PaginadorDetalles { get; } = new(8);

    [NotifyPropertyChangedFor(nameof(ResumenPeriodoNomina))]
    [ObservableProperty] public partial string PeriodoNominaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string EmpleadoAjusteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConceptoAjusteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ValorAjusteTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial FilaAjusteNominaEntrada? AjusteSeleccionado { get; set; }
    [ObservableProperty] public partial string ResumenLiquidacion { get; private set; } = string.Empty;

    [NotifyPropertyChangedFor(nameof(ResumenRolPagosAprobar), nameof(ReferenciaRol))]
    [ObservableProperty] public partial string RolPagosAprobarId { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenSolicitudAprobacionRol), nameof(ReferenciaSolicitud))]
    [ObservableProperty] public partial string SolicitudAprobacionRolId { get; set; } = string.Empty;
    [ObservableProperty] public partial string TipoTransaccionRolId { get; set; } = string.Empty;
    [ObservableProperty] public partial string GlosaRol { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenAprobacion { get; private set; } = string.Empty;

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (!PuedeOperarNomina || !PuedeEditar)
        {
            return;
        }

        if (Canal.Operativo.UltimoPeriodoContableId is { Length: > 0 } periodoId)
        {
            PeriodoNominaId = periodoId;
        }

        if (Canal.Operativo.UltimoRolPagosId is { Length: > 0 } rolId)
        {
            RolPagosAprobarId = rolId;
        }

        if (Canal.Operativo.UltimaSolicitudAprobacionId is { Length: > 0 } solId)
        {
            SolicitudAprobacionRolId = solId;
        }
    }

    [RelayCommand]
    private void AgregarAjusteNomina()
    {
        if (!PuedeOperarNomina || !PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(EmpleadoAjusteId, out var empId)
            || !FormatosOperativos.TryParseUuid(ConceptoAjusteId, out var conceptoId)
            || !FormatosOperativos.TryParseCentavos(ValorAjusteTexto, out var centavos))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador de empleado, identificador de concepto y monto positivo en USD.");
            return;
        }

        AjustesManuales.Add(new FilaAjusteNominaEntrada(
            empId.ToString("D"),
            conceptoId.ToString("D"),
            centavos,
            FormatosOperativos.FormatearDolares(centavos)));
        EmpleadoAjusteId = ConceptoAjusteId = ValorAjusteTexto = string.Empty;
    }

    [RelayCommand]
    private void QuitarAjusteNomina()
    {
        if (!PuedeOperarNomina || !PuedeEditar)
        {
            return;
        }

        if (AjusteSeleccionado is { } ajuste)
        {
            AjustesManuales.Remove(ajuste);
            AjusteSeleccionado = null;
        }
    }

    [RelayCommand]
    private async Task LiquidarRolDePagosAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeOperarNomina)
        {
            return;
        }

        var perTexto = string.IsNullOrWhiteSpace(PeriodoNominaId) ? Canal.Operativo.UltimoPeriodoContableId : PeriodoNominaId;
        if (!FormatosOperativos.TryParseUuid(perTexto, out var periodoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del período contable.");
            return;
        }

        var solicitud = new LiquidarRolDePagosSolicitud { PeriodoContableId = periodoId.ToString("D") };
        solicitud.AjustesManuales.AddRange(AjustesManuales.Select(static a => new AjusteConceptoNominaDatos
        {
            EmpleadoId = a.EmpleadoId,
            ConceptoNominaId = a.ConceptoNominaId,
            Valor = new Dinero { Centavos = a.ValorCentavos },
        }));

        await EjecutarEscrituraAsync(
            "D8.LiquidarRolDePagos",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .LiquidarRolDePagosAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo liquidar el rol de pagos." },
            r =>
            {
                Canal.Operativo.UltimoPeriodoContableId = r.PeriodoContableId;
                Canal.Operativo.UltimoRolPagosId = r.RolPagosId;
                RolPagosAprobarId = r.RolPagosId;
                CargarDetalles(r);
                ResumenLiquidacion =
                    $"{Referencia(r.RolPagosId)} · Período {r.Periodo} ({r.Estado}) · Ingresos {FormatosOperativos.FormatearDolares(r.TotalIngresos?.Centavos ?? 0)} · " +
                    $"Descuentos {FormatosOperativos.FormatearDolares(r.TotalDescuentos?.Centavos ?? 0)} · Neto {FormatosOperativos.FormatearDolares(r.NetoAPagar?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Rol de pagos liquidado ({r.Periodo}).");
            },
            ct);
    }

    [RelayCommand]
    private void AprobarRolDePagos()
    {
        if (!PuedeEditar || !PuedeOperarNomina)
        {
            return;
        }

        var rolTexto = string.IsNullOrWhiteSpace(RolPagosAprobarId) ? Canal.Operativo.UltimoRolPagosId : RolPagosAprobarId;
        var solAprobTexto = SolicitudAprobacionRolId;
        if (!FormatosOperativos.TryParseUuid(rolTexto, out var rolId)
            || !FormatosOperativos.TryParseUuidOpcional(solAprobTexto, out var solAprobId)
            || !FormatosOperativos.TryParseUuidOpcional(TipoTransaccionRolId, out var tipoTxId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido del rol de pagos y identificadores opcionales válidos.");
            return;
        }

        var solicitud = new AprobarRolDePagosSolicitud
        {
            RolPagosId = rolId.ToString("D"),
            SolicitudAprobacionId = solAprobId,
            TipoTransaccionId = tipoTxId,
            Glosa = GlosaRol.Trim(),
        };

        var version = VersionSesion;
        bool Autorizada() => EsSesionVigente(version) && UsuarioActualId is not null && PuedeEditar && PuedeOperarNomina
            && (string.IsNullOrWhiteSpace(RolPagosAprobarId) ? Canal.Operativo.UltimoRolPagosId : RolPagosAprobarId) == rolTexto
            && SolicitudAprobacionRolId == solAprobTexto && GlosaRol.Trim() == solicitud.Glosa
            && FormatosOperativos.TryParseUuidOpcional(TipoTransaccionRolId, out var tipoActual) && tipoActual == tipoTxId;

        PrepararConfirmacion(
            "Confirmar aprobación de rol de pagos",
            "Esta acción aprueba y contabiliza el rol de pagos del período.",
            $"{Referencia(solicitud.RolPagosId)}\nGlosa: {(solicitud.Glosa.Length == 0 ? "(predeterminada)" : solicitud.Glosa)}",
            "Aprobar rol de pagos",
            token => EnviarAprobacionRolAsync(solicitud, token),
            Autorizada);
    }

    private Task EnviarAprobacionRolAsync(AprobarRolDePagosSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraAsync(
            "D8.AprobarRolDePagos",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .AprobarRolDePagosAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo aprobar el rol de pagos." },
            r =>
            {
                Canal.Operativo.UltimoRolPagosId = r.RolPagosId;
                CargarDetalles(r);
                ResumenAprobacion = $"{Referencia(r.RolPagosId)} ({r.Estado}) · Comprobante {r.Comprobante} · Asiento {r.NumeroAsiento} · Neto {FormatosOperativos.FormatearDolares(r.NetoAPagar?.Centavos ?? 0)}";
                PublicarAviso(TipoNotificacion.Exito, $"Rol de pagos aprobado ({r.Comprobante}).");
            },
            ct);

    private void CargarDetalles(RolDePagosRespuesta r)
    {
        PeriodoRol = string.IsNullOrWhiteSpace(r.Periodo) ? "Sin período informado" : r.Periodo;
        IngresosRol = FormatosOperativos.FormatearDolares(r.TotalIngresos?.Centavos ?? 0);
        DescuentosRol = FormatosOperativos.FormatearDolares(r.TotalDescuentos?.Centavos ?? 0);
        NetoRol = FormatosOperativos.FormatearDolares(r.NetoAPagar?.Centavos ?? 0);
        _detalles.Clear();
        foreach (var d in r.Detalles)
        {
            _detalles.Add(new FilaDetalleRolPagosTabla(
                Referencia(d.EmpleadoId),
                d.CodigoConcepto,
                d.TipoConcepto switch
                {
                    "INGRESO" => "Ingreso",
                    "DESCUENTO" => "Descuento",
                    "APORTE_PATRONAL" => "Aporte patronal",
                    "PROVISION" => "Provisión",
                    _ => "Tipo no informado",
                },
                FormatosOperativos.FormatearDolares(d.Base?.Centavos ?? 0),
                FormatosOperativos.FormatearDolares(d.Valor?.Centavos ?? 0)));
        }

        PaginadorDetalles.RefrescarFuente(_detalles);
    }

    protected override void LimpiarFormulario()
    {
        TipoTransaccionSeleccionado = null;
        CancelarConfirmacion();
        PeriodoNominaId = EmpleadoAjusteId = ConceptoAjusteId = ValorAjusteTexto = ResumenLiquidacion =
            RolPagosAprobarId = SolicitudAprobacionRolId = TipoTransaccionRolId = GlosaRol = ResumenAprobacion = string.Empty;
        AjusteSeleccionado = null;
        AjustesManuales.Clear();
        PeriodoRol = "Sin liquidación";
        IngresosRol = DescuentosRol = NetoRol = "—";
        _detalles.Clear();
        PaginadorDetalles.RefrescarFuente(_detalles);
    }

    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionTipoTransaccionCatalogo> TiposTransaccionDisponibles { get; private set; } = [new(string.Empty, "Sin tipo de transacción asignado")];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionTipoTransaccionCatalogo? TipoTransaccionSeleccionado { get; set; }

    partial void OnTipoTransaccionSeleccionadoChanged(OpcionTipoTransaccionCatalogo? oldValue, OpcionTipoTransaccionCatalogo? newValue)
    {
        if (newValue is not null && (!string.IsNullOrWhiteSpace(newValue.TipoId) || string.IsNullOrWhiteSpace(TipoTransaccionRolId)))
        {
            TipoTransaccionRolId = newValue.TipoId;
        }
        else if (newValue is not null && oldValue is not null && TipoTransaccionRolId == oldValue.TipoId)
        {
            TipoTransaccionRolId = string.Empty;
        }
    }


    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var (tipos, aviso) = await ConsultasRapidasCanal.ListarTiposTransaccionAsync(Canal, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        TiposTransaccionDisponibles = [new(string.Empty, "Sin tipo de transacción asignado"), .. tipos];
        TipoTransaccionSeleccionado = TiposTransaccionDisponibles.FirstOrDefault(opcion => opcion.TipoId == TipoTransaccionRolId);
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            PublicarAviso(TipoNotificacion.Advertencia, aviso);
        }
    }


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenPeriodoNomina => string.IsNullOrWhiteSpace(PeriodoNominaId)
        ? "Cargue el último período de la sesión."
        : "Período contable seleccionado.";


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenRolPagosAprobar => string.IsNullOrWhiteSpace(RolPagosAprobarId)
        ? "Liquide un rol o cargue el último de la sesión."
        : "Rol de pagos seleccionado.";


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenSolicitudAprobacionRol => string.IsNullOrWhiteSpace(SolicitudAprobacionRolId)
        ? "Sin solicitud de doble firma vinculada."
        : "Solicitud de doble firma vinculada.";

    protected override void AlCambiarUsuario()
    {
        PuedeOperarNomina = false;
        TiposTransaccionDisponibles = [new(string.Empty, "Sin tipo de transacción asignado")];
        base.AlCambiarUsuario();
    }

}
