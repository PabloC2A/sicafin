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
    string ValorTexto);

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
    public IReadOnlyList<string> Permisos { get; } = ["d8.elaborar_presupuesto_y_seguir_su_ejecucion"];

    internal override string RolRequerido => "CONTADOR";

    public ObservableCollection<FilaPartidaPresupuestoEntrada> PartidasEntrada { get; } = [];
    public PaginadorLista<FilaEjecucionPresupuestoTabla> PaginadorEjecucion { get; } = new(8);

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial FilaPartidaPresupuestoEntrada? PartidaSeleccionada { get; set; }

    // --- Tab 0: Ejecución ---
    [ObservableProperty] public partial string EjercicioEjecucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MesEjecucionTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string CuentaEjecucionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenEjecucion { get; private set; } = string.Empty;

    // --- Tab 1: Registrar y reformar ---
    [ObservableProperty] public partial string EjercicioRegistroId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResolucionRegistroId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CuentaPartidaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MesPartidaTexto { get; set; } = "1";
    [ObservableProperty] public partial string ValorPartidaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenRegistro { get; private set; } = string.Empty;

    [ObservableProperty] public partial string EjercicioReformaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResolucionReformaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CuentaReformaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string MesReformaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string NuevoValorReformaTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string MotivoReforma { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenReforma { get; private set; } = string.Empty;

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

        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado,
            async token =>
            {
                var solicitud = new ConsultarEjecucionPresupuestoSolicitud
                {
                    EjercicioId = ejercicioId.ToString("D"),
                    CuentaContableId = cuentaId,
                };
                if (mes is { } mValor)
                {
                    solicitud.Mes = mValor;
                }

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

                PaginadorEjecucion.RefrescarFuente(_partidasEjecucion);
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
    }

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
            FormatosOperativos.FormatearDolares(valor)));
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
                PublicarAviso(TipoNotificacion.Exito, $"Reforma presupuestaria aplicada ({r.Anio}).");
            },
            ct);
    }

    private void LimpiarEjecucion()
    {
        _partidasEjecucion.Clear();
        ResumenEjecucion = string.Empty;
        PaginadorEjecucion.RefrescarFuente(_partidasEjecucion);
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarEjecucionPresupuestoCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarEjecucionPresupuestoCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        EjercicioEjecucionId = MesEjecucionTexto = CuentaEjecucionId =
            EjercicioRegistroId = ResolucionRegistroId = CuentaPartidaId = ValorPartidaTexto = ResumenRegistro =
            EjercicioReformaId = ResolucionReformaId = CuentaReformaId = MesReformaTexto =
            NuevoValorReformaTexto = MotivoReforma = ResumenReforma = string.Empty;
        MesPartidaTexto = "1";
        PartidaSeleccionada = null;
        PartidasEntrada.Clear();
        LimpiarEjecucion();
    }
}
