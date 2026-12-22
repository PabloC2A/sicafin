using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Partida presupuestaria preparada para registrar presupuesto anual.</summary>
public sealed record FilaPartidaPresupuestoEntrada(
    string CuentaContableId,
    int Mes,
    long ValorCentavos,
    string ValorTexto,
    string EtiquetaCuenta = "")
{
    public string CuentaMostrar => string.IsNullOrWhiteSpace(EtiquetaCuenta) ? "Cuenta seleccionada" : EtiquetaCuenta;
}

/// <summary>Fila de ejecución presupuestaria comparada por cuenta y mes.</summary>
public sealed record FilaEjecucionPresupuestoTabla(
    string CuentaContableId,
    string CodigoCuenta,
    string NombreCuenta,
    int Mes,
    string Presupuestado,
    string Ejecutado,
    string Variacion,
    string PorcentajeEjecucion);

/// <summary>Contenedor del cajón lateral para registrar el presupuesto anual.</summary>
public sealed record FormularioRegistrarPresupuesto(PantallaPresupuestoViewModel Pantalla);

/// <summary>Contenedor del modal para reformar una partida presupuestaria.</summary>
public sealed record FormularioReformarPresupuesto(PantallaPresupuestoViewModel Pantalla);

/// <summary>Presupuesto anual, reformas y consulta de ejecución presupuestaria.</summary>
public sealed partial class PantallaPresupuestoViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    private readonly List<FilaEjecucionPresupuestoTabla> _partidasEjecucion = [];

    /// <inheritdoc />
    public string Titulo => "Presupuesto y ejecución";

    /// <inheritdoc />
    public string Modulo => "Registro y cierre";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.ElaborarPresupuestoYSeguirSuEjecucion];


    public ObservableCollection<OpcionCuentaContableCatalogo> CuentasContablesDisponibles { get; } =
        [new OpcionCuentaContableCatalogo(string.Empty, "Seleccione una cuenta contable")];

    public ObservableCollection<OpcionResolucionOrganoCatalogo> ResolucionesDisponibles { get; } =
        [new OpcionResolucionOrganoCatalogo(string.Empty, "Seleccione una resolución")];

    public ObservableCollection<FilaPartidaPresupuestoEntrada> PartidasEntrada { get; } = [];
    public PaginadorLista<FilaEjecucionPresupuestoTabla> PaginadorEjecucion { get; } = new(8);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial FilaPartidaPresupuestoEntrada? PartidaSeleccionada { get; set; }

    // --- Tab 0: Ejecución ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEjercicioEjecucion))]
    public partial string EjercicioEjecucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MesEjecucionTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string TextoBusquedaPartidas { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaEjecucionSeleccionada { get; set; }
    [ObservableProperty] public partial string CuentaEjecucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EjecucionPreliminar { get; private set; }
    [ObservableProperty] public partial string ResumenEjecucion { get; private set; } = string.Empty;
    [ObservableProperty] public partial string TotalPresupuestadoTexto { get; private set; } = "$ 0.00";
    [ObservableProperty] public partial string TotalEjecutadoTexto { get; private set; } = "$ 0.00";

    // --- Tab 1: Registrar y reformar ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEjercicioRegistro))]
    public partial string EjercicioRegistroId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionRegistroSeleccionada { get; set; }
    [ObservableProperty] public partial string ResolucionRegistroId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaPartidaSeleccionada { get; set; }
    [ObservableProperty] public partial string CuentaPartidaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MesPartidaTexto { get; set; } = "1";
    [ObservableProperty] public partial string ValorPartidaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenRegistro { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenEjercicioReforma))]
    public partial string EjercicioReformaId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionResolucionOrganoCatalogo? ResolucionReformaSeleccionada { get; set; }
    [ObservableProperty] public partial string ResolucionReformaId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionCuentaContableCatalogo? CuentaReformaSeleccionada { get; set; }
    [ObservableProperty] public partial string CuentaReformaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MesReformaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevoValorReformaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoReforma { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenReforma { get; private set; } = string.Empty;

    public string ResumenEjercicioEjecucion => !string.IsNullOrWhiteSpace(EjercicioEjecucionId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoEjercicioId)
        ? "Ejercicio contable vinculado desde la sesión."
        : "Sin ejercicio vinculado todavía; abra Cierres contables para vincular uno.";

    public string ResumenEjercicioRegistro => !string.IsNullOrWhiteSpace(EjercicioRegistroId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoEjercicioId)
        ? "Ejercicio contable vinculado desde la sesión."
        : "Sin ejercicio vinculado todavía; consulte primero la ejecución o cierres.";

    public string ResumenEjercicioReforma => !string.IsNullOrWhiteSpace(EjercicioReformaId) || !string.IsNullOrWhiteSpace(Canal.Operativo.UltimoEjercicioId)
        ? "Ejercicio contable vinculado desde la sesión."
        : "Sin ejercicio vinculado todavía; registre primero un presupuesto.";

    partial void OnCuentaEjecucionSeleccionadaChanged(OpcionCuentaContableCatalogo? value) =>
        CuentaEjecucionId = value?.CuentaContableId ?? string.Empty;

    partial void OnCuentaPartidaSeleccionadaChanged(OpcionCuentaContableCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.CuentaContableId) || string.IsNullOrWhiteSpace(CuentaPartidaId)))
        {
            CuentaPartidaId = value.CuentaContableId;
        }
    }

    partial void OnCuentaReformaSeleccionadaChanged(OpcionCuentaContableCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.CuentaContableId) || string.IsNullOrWhiteSpace(CuentaReformaId)))
        {
            CuentaReformaId = value.CuentaContableId;
        }
    }

    partial void OnResolucionRegistroSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionRegistroId)))
        {
            ResolucionRegistroId = value.ResolucionId;
        }
    }

    partial void OnResolucionReformaSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionReformaId)))
        {
            ResolucionReformaId = value.ResolucionId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        if (Canal.Operativo.UltimoEjercicioId is { Length: > 0 } ejercicioId)
        {
            if (string.IsNullOrWhiteSpace(EjercicioEjecucionId))
            {
                EjercicioEjecucionId = ejercicioId;
            }

            if (string.IsNullOrWhiteSpace(EjercicioRegistroId))
            {
                EjercicioRegistroId = ejercicioId;
            }

            if (string.IsNullOrWhiteSpace(EjercicioReformaId))
            {
                EjercicioReformaId = ejercicioId;
            }
        }

        var (cuentas, _) = await ConsultasRapidasCanal.ListarCuentasContablesAsync(Canal, Plazo(), ct);
        CuentasContablesDisponibles.Clear();
        CuentasContablesDisponibles.Add(new OpcionCuentaContableCatalogo(string.Empty, "Seleccione una cuenta contable"));
        foreach (var c in cuentas)
        {
            CuentasContablesDisponibles.Add(c);
        }

        if (string.IsNullOrWhiteSpace(CuentaEjecucionId))
        {
            CuentaEjecucionSeleccionada = CuentasContablesDisponibles[0];
        }

        if (string.IsNullOrWhiteSpace(CuentaPartidaId))
        {
            CuentaPartidaSeleccionada = CuentasContablesDisponibles[0];
        }

        if (string.IsNullOrWhiteSpace(CuentaReformaId))
        {
            CuentaReformaSeleccionada = CuentasContablesDisponibles[0];
        }

        var (_, resoluciones, _) = await ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        ResolucionesDisponibles.Clear();
        ResolucionesDisponibles.Add(new OpcionResolucionOrganoCatalogo(string.Empty, "Seleccione una resolución"));
        foreach (var r in resoluciones)
        {
            ResolucionesDisponibles.Add(r);
        }

        if (string.IsNullOrWhiteSpace(ResolucionRegistroId))
        {
            ResolucionRegistroSeleccionada = ResolucionesDisponibles[0];
        }

        if (string.IsNullOrWhiteSpace(ResolucionReformaId))
        {
            ResolucionReformaSeleccionada = ResolucionesDisponibles[0];
        }
    }

    [RelayCommand]
    private void AbrirRegistrarPresupuesto()
    {
        if (!PuedeEditar || Ocupado)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(EjercicioRegistroId) && Canal.Operativo.UltimoEjercicioId is { Length: > 0 } ejercicioId)
        {
            EjercicioRegistroId = ejercicioId;
        }

        AbrirDrawerFlotante(new FormularioRegistrarPresupuesto(this));
    }

    [RelayCommand]
    private void AbrirReformaPartida(FilaEjecucionPresupuestoTabla? fila)
    {
        if (!PuedeEditar || Ocupado || fila is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(EjercicioReformaId) && Canal.Operativo.UltimoEjercicioId is { Length: > 0 } ejercicioId)
        {
            EjercicioReformaId = ejercicioId;
        }

        CuentaReformaId = fila.CuentaContableId;
        CuentaReformaSeleccionada = CuentasContablesDisponibles.FirstOrDefault(c =>
            string.Equals(c.CuentaContableId, fila.CuentaContableId, StringComparison.OrdinalIgnoreCase))
            ?? CuentasContablesDisponibles.FirstOrDefault();
        MesReformaTexto = fila.Mes.ToString(System.Globalization.CultureInfo.InvariantCulture);
        NuevoValorReformaTexto = string.Empty;
        MotivoReforma = string.Empty;
        ResumenReforma = string.Empty;
        AbrirModalFlotante(new FormularioReformarPresupuesto(this), 620);
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        if (Canal.Operativo.UltimoEjercicioId is { Length: > 0 } ejercicioId)
        {
            EjercicioEjecucionId = ejercicioId;
            EjercicioRegistroId = ejercicioId;
            EjercicioReformaId = ejercicioId;
        }
    }

    [RelayCommand]
    private async Task ConsultarEjecucionPresupuestoAsync(CancellationToken ct)
    {
        var ejTexto = string.IsNullOrWhiteSpace(EjercicioEjecucionId) ? Canal.Operativo.UltimoEjercicioId : EjercicioEjecucionId;
        if (!FormatosOperativos.TryParseUuid(ejTexto, out var ejercicioId)
            || !FormatosOperativos.TryParseUuidOpcional(CuentaEjecucionId, out var cuentaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador válido del ejercicio (y cuenta contable opcional).");
            return;
        }

        int? mes = null;
        if (!string.IsNullOrWhiteSpace(MesEjecucionTexto))
        {
            if (!FormatosOperativos.TryParseEntero(MesEjecucionTexto, 1, 12, out var m))
            {
                PublicarAviso(TipoNotificacion.Error, "El mes de consulta debe estar entre 1 y 12.");
                return;
            }

            mes = m;
        }

        var solicitud = new ConsultarEjecucionPresupuestoSolicitud
        {
            EjercicioId = ejercicioId.ToString("D"),
            CuentaContableId = cuentaId,
        };
        if (mes is { } mValor)
        {
            solicitud.Mes = mValor;
        }

        _ultimaConsulta = solicitud;
        await EjecutarUltimaConsultaAsync(solicitud, ct);
    }

    private ConsultarEjecucionPresupuestoSolicitud? _ultimaConsulta;

    private Task EjecutarUltimaConsultaAsync(ConsultarEjecucionPresupuestoSolicitud solicitud, CancellationToken ct) =>
        EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .ConsultarEjecucionPresupuestoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                Canal.Operativo.UltimoEjercicioId = r.EjercicioId;
                _partidasEjecucion.Clear();
                foreach (var p in r.Partidas)
                {
                    _partidasEjecucion.Add(new FilaEjecucionPresupuestoTabla(
                        p.CuentaContableId,
                        p.CodigoCuenta,
                        p.NombreCuenta,
                        p.Mes,
                        FormatosOperativos.FormatearDolares(p.Presupuestado?.Centavos ?? 0),
                        FormatosOperativos.FormatearDolares(p.Ejecutado?.Centavos ?? 0),
                        FormatosOperativos.FormatearDolares(p.Variacion?.Centavos ?? 0),
                        FormatosOperativos.FormatearPorcentaje(p.PorcentajeEjecucionMillonesimas)));
                }

                TotalPresupuestadoTexto = FormatosOperativos.FormatearDolares(r.TotalPresupuestado?.Centavos ?? 0);
                TotalEjecutadoTexto = FormatosOperativos.FormatearDolares(r.TotalEjecutado?.Centavos ?? 0);
                AplicarFiltroPartidas();
                EjecucionPreliminar = r.EsPreliminar;
                ResumenEjecucion =
                    $"Ejercicio {r.Anio} · Presupuestado {FormatosOperativos.FormatearDolares(r.TotalPresupuestado?.Centavos ?? 0)} · " +
                    $"Ejecutado {FormatosOperativos.FormatearDolares(r.TotalEjecutado?.Centavos ?? 0)} · " +
                    $"Variación {FormatosOperativos.FormatearDolares(r.TotalVariacion?.Centavos ?? 0)} ({FormatosOperativos.FormatearPorcentaje(r.PorcentajeEjecucionTotalMillonesimas)})" +
                    (r.EsPreliminar ? " · Preliminar" : string.Empty);
                PublicarAviso(TipoNotificacion.Informacion, $"Ejecución presupuestaria cargada ({_partidasEjecucion.Count} partidas).");
            },
            LimpiarEjecucion,
            () => _partidasEjecucion.Count > 0,
            "No se pudo consultar la ejecución presupuestaria.",
            ct);

    internal void AlDesmontarVista() => CancelarConsultaActiva(ConsultarEjecucionPresupuestoCommand, ReintentarConsultaCommand);

    partial void OnEjercicioEjecucionIdChanged(string value) => InvalidarConsultaPorFiltro();
    partial void OnCuentaEjecucionIdChanged(string value) => InvalidarConsultaPorFiltro();
    partial void OnMesEjecucionTextoChanged(string value) => InvalidarConsultaPorFiltro();
    partial void OnTextoBusquedaPartidasChanged(string value) => AplicarFiltroPartidas();

    [RelayCommand]
    private void AplicarFiltroPartidasManual() => AplicarFiltroPartidas();

    [RelayCommand]
    private void LimpiarBusquedaPartidas() => TextoBusquedaPartidas = string.Empty;

    private void AplicarFiltroPartidas()
    {
        var termino = TextoBusquedaPartidas.Trim();
        IEnumerable<FilaEjecucionPresupuestoTabla> partidas = termino.Length == 0
            ? _partidasEjecucion
            : _partidasEjecucion.Where(x =>
                x.CodigoCuenta.Contains(termino, StringComparison.OrdinalIgnoreCase)
                || x.NombreCuenta.Contains(termino, StringComparison.OrdinalIgnoreCase)
                || x.Mes.ToString(System.Globalization.CultureInfo.InvariantCulture).Contains(termino, StringComparison.OrdinalIgnoreCase)
                || x.Presupuestado.Contains(termino, StringComparison.OrdinalIgnoreCase)
                || x.Ejecutado.Contains(termino, StringComparison.OrdinalIgnoreCase)
                || x.Variacion.Contains(termino, StringComparison.OrdinalIgnoreCase)
                || x.PorcentajeEjecucion.Contains(termino, StringComparison.OrdinalIgnoreCase));
        PaginadorEjecucion.RefrescarFuente(partidas);
    }

    private void InvalidarConsultaPorFiltro()
    {
        AlDesmontarVista();
        _ultimaConsulta = null;
        Mensaje = null;
        LimpiarEjecucion();
    }

    [RelayCommand]
    private Task ReintentarConsultaAsync(CancellationToken ct) => _ultimaConsulta is { } solicitud
        ? EjecutarUltimaConsultaAsync(solicitud, ct)
        : Task.CompletedTask;

    [RelayCommand]
    private void AgregarPartidaPresupuesto()
    {
        if (!FormatosOperativos.TryParseUuid(CuentaPartidaId, out var cuentaId)
            || !FormatosOperativos.TryParseEntero(MesPartidaTexto, 1, 12, out var mes)
            || !FormatosOperativos.TryParseCentavos(ValorPartidaTexto, out var valor, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador de cuenta, mes (1 a 12) y valor no negativo en USD.");
            return;
        }

        PartidasEntrada.Add(new FilaPartidaPresupuestoEntrada(
            cuentaId.ToString("D"),
            mes,
            valor,
            FormatosOperativos.FormatearDolares(valor),
            CuentaPartidaSeleccionada?.Etiqueta ?? string.Empty));
        CuentaPartidaSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        CuentaPartidaId = ValorPartidaTexto = string.Empty;
    }

    [RelayCommand]
    private void QuitarPartidaPresupuesto()
    {
        if (PartidaSeleccionada is { } p)
        {
            PartidasEntrada.Remove(p);
            PartidaSeleccionada = null;
        }
    }

    [RelayCommand]
    private async Task RegistrarPresupuestoAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var ejTexto = string.IsNullOrWhiteSpace(EjercicioRegistroId) ? Canal.Operativo.UltimoEjercicioId : EjercicioRegistroId;
        if (!FormatosOperativos.TryParseUuid(ejTexto, out var ejercicioId)
            || !FormatosOperativos.TryParseUuid(ResolucionRegistroId, out var resolucionId)
            || PartidasEntrada.Count == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificador de ejercicio, identificador de resolución y al menos una partida.");
            return;
        }

        var solicitud = new RegistrarPresupuestoSolicitud
        {
            EjercicioId = ejercicioId.ToString("D"),
            ResolucionId = resolucionId.ToString("D"),
        };
        solicitud.Partidas.AddRange(PartidasEntrada.Select(static p => new PartidaPresupuestoDatos
        {
            CuentaContableId = p.CuentaContableId,
            Mes = p.Mes,
            Valor = new Dinero { Centavos = p.ValorCentavos },
        }));

        await EjecutarEscrituraAsync(
            "D8.RegistrarPresupuesto",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .RegistrarPresupuestoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar el presupuesto." },
            r =>
            {
                Canal.Operativo.UltimoEjercicioId = r.EjercicioId;
                ResumenRegistro = $"Ejercicio {r.Anio} · Partidas: {r.Partidas.Count} · Total {FormatosOperativos.FormatearDolares(r.TotalPresupuestado?.Centavos ?? 0)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Presupuesto {r.Anio} registrado.");
            },
            ct);
    }

    [RelayCommand]
    private async Task ReformarPresupuestoAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        var ejTexto = string.IsNullOrWhiteSpace(EjercicioReformaId) ? Canal.Operativo.UltimoEjercicioId : EjercicioReformaId;
        if (!FormatosOperativos.TryParseUuid(ejTexto, out var ejercicioId)
            || !FormatosOperativos.TryParseUuid(ResolucionReformaId, out var resolucionId)
            || !FormatosOperativos.TryParseUuid(CuentaReformaId, out var cuentaId)
            || !FormatosOperativos.TryParseEntero(MesReformaTexto, 1, 12, out var mes)
            || !FormatosOperativos.TryParseCentavos(NuevoValorReformaTexto, out var nuevoValor, permitirCero: true)
            || string.IsNullOrWhiteSpace(MotivoReforma))
        {
            PublicarAviso(TipoNotificacion.Error, "Complete ejercicio, resolución, cuenta, mes (1-12), nuevo valor y motivo de reforma.");
            return;
        }

        var solicitud = new ReformarPresupuestoSolicitud
        {
            EjercicioId = ejercicioId.ToString("D"),
            ResolucionId = resolucionId.ToString("D"),
            CuentaContableId = cuentaId.ToString("D"),
            Mes = mes,
            NuevoValor = new Dinero { Centavos = nuevoValor },
            Motivo = MotivoReforma.Trim(),
        };

        await EjecutarEscrituraAsync(
            "D8.ReformarPresupuesto",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                    .ReformarPresupuestoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo reformar la partida presupuestaria." },
            r =>
            {
                Canal.Operativo.UltimoEjercicioId = r.EjercicioId;
                ResumenReforma = $"Reforma aplicada ({r.Anio}) · Total presupuestado {FormatosOperativos.FormatearDolares(r.TotalPresupuestado?.Centavos ?? 0)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, $"Reforma presupuestaria aplicada ({r.Anio}).");
            },
            ct);
    }

    private void LimpiarEjecucion()
    {
        _partidasEjecucion.Clear();
        TotalPresupuestadoTexto = "$ 0.00";
        TotalEjecutadoTexto = "$ 0.00";
        ResumenEjecucion = string.Empty;
        EjecucionPreliminar = false;
        AplicarFiltroPartidas();
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        AlDesmontarVista();
    }

    protected override void AlLiberar()
    {
        AlDesmontarVista();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        _ultimaConsulta = null;
        TextoBusquedaPartidas = string.Empty;
        EjercicioEjecucionId = MesEjecucionTexto = CuentaEjecucionId =
            EjercicioRegistroId = ResolucionRegistroId = CuentaPartidaId = ValorPartidaTexto = ResumenRegistro =
            EjercicioReformaId = ResolucionReformaId = CuentaReformaId = MesReformaTexto =
            NuevoValorReformaTexto = MotivoReforma = ResumenReforma = string.Empty;
        MesPartidaTexto = "1";
        PartidaSeleccionada = null;
        CuentaEjecucionSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        CuentaPartidaSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        CuentaReformaSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        ResolucionRegistroSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        ResolucionReformaSeleccionada = ResolucionesDisponibles.FirstOrDefault();
        PartidasEntrada.Clear();
        LimpiarEjecucion();
    }
}
