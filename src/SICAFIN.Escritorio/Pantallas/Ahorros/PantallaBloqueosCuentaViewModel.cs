using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para aplicar una orden judicial o retención UAFE sobre una cuenta.</summary>
public sealed record FormularioAplicarBloqueoCuenta(PantallaBloqueosCuentaViewModel Pantalla);

public enum AccionGestionBloqueo { Ratificar, Levantar, Trasladar }

/// <summary>Formulario contextual de gestión de un bloqueo.</summary>
public sealed record FormularioGestionBloqueoCuenta(PantallaBloqueosCuentaViewModel Pantalla, AccionGestionBloqueo Accion);

/// <summary>Fila de bloqueo judicial o retención UAFE consultada sobre una cuenta.</summary>
public sealed record FilaBloqueoTabla(
    string BloqueoId,
    string Tipo,
    string Modalidad,
    string MontoOrdenado,
    string ValorRetenido,
    string Estado,
    string NumeroOrden,
    string Aviso)
{
    public bool Vigente => Estado == "VIGENTE";
    public bool PuedeTrasladar => Vigente && Tipo is "JUDICIAL" or "RETENCION_PLA";
    public bool PuedeRatificar => Vigente && Tipo == "RETENCION_PLA";
    public bool PuedeLevantar => Vigente && Tipo is "JUDICIAL" or "RETENCION_PLA";
    public string TipoVisible => Tipo switch
    {
        "JUDICIAL" => "Judicial",
        "RETENCION_PLA" => "Retención UAFE",
        "ENCAJE_CREDITO" => "Encaje de crédito",
        "GARANTE" => "Garante",
        _ => "Otro bloqueo",
    };
    public string EstadoVisible => Vigente ? "Vigente" : Estado == "LIBERADO" ? "Liberado" : "Sin estado";
}

/// <summary>Consulta y gestión de órdenes judiciales y retenciones UAFE sobre cuentas de ahorro.</summary>
public sealed partial class PantallaBloqueosCuentaViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    private const long LimiteOficioBytes = 10 * 1024 * 1024;
    private readonly List<FilaBloqueoTabla> _bloqueos = [];
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionarOficio;
    private ArchivoDigitalCargado? _oficio;
    private string _cuentaConsultada = string.Empty;
    private bool _esNumeroCuentaConsultado;
    private bool _bloqueosConsultados;

    /// <inheritdoc />
    public string Titulo => "Bloqueos y medidas sobre cuentas";

    /// <inheritdoc />
    public string Modulo => "Socios";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.AplicarOrdenJudicialAUnaCuenta];


    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeEditar))]
    public partial bool PuedeGestionarBloqueos { get; private set; } = false;
    public override bool PuedeEditar => base.PuedeEditar && PuedeGestionarBloqueos;
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        base.AplicarSesion(sesion);
        PuedeGestionarBloqueos = sesion.TieneCapacidad(CatalogoPermisos.AplicarOrdenJudicialAUnaCuenta);
    }

    public IReadOnlyList<OpcionBloqueo> TiposMedida { get; } =
    [
        new("JUDICIAL", "Retención judicial (monto)"),
        new("INMOVILIZAR_CUENTA", "Inmovilización total de cuenta"),
        new("RETENCION_PLA", "Retención UAFE (PLA)"),
    ];

    /// <summary>Paginador de bloqueos consultados (8 filas por hoja).</summary>
    public PaginadorLista<FilaBloqueoTabla> PaginadorBloqueos { get; } = new(8);

    public IReadOnlyList<OpcionPoliticaRetencion> PoliticasRetencion { get; } = CatalogoPoliticasRetencion.Predeterminadas;

    [ObservableProperty] public partial string BusquedaCuenta { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenBloqueoSeleccionado))]
    public partial FilaBloqueoTabla? BloqueoSeleccionado { get; set; }
    [ObservableProperty] public partial string ResumenCuenta { get; private set; } = string.Empty;

    [ObservableProperty] public partial string CuentaDestino { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionBloqueo? TipoMedida { get; set; }
    [ObservableProperty] public partial string MontoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrdenNumero { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrdenAutoridad { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrdenRecibidaUtc { get; set; } = canal.Reloj.GetUtcNow().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenBloqueoSeleccionado))]
    public partial string BloqueoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroActuacion { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionPoliticaRetencion? PoliticaRetencionSeleccionada { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital;
    [ObservableProperty] public partial string PoliticaRetencionId { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
    [ObservableProperty] public partial string NombreOficio { get; private set; } = string.Empty;

    internal void AplicarCuentaDesdePadron(string cuentaId, string numeroCuenta)
    {
        if (UsuarioActualId is null || string.IsNullOrWhiteSpace(numeroCuenta))
        {
            return;
        }

        BusquedaCuenta = numeroCuenta;
        BuscarBloqueosCommand.Execute(null);
    }

    [RelayCommand]
    private void AbrirGestionBloqueo(FilaBloqueoTabla? fila)
    {
        if (!PuedeEditar || fila is null || !fila.Vigente || fila.Tipo is not ("JUDICIAL" or "RETENCION_PLA"))
        {
            return;
        }

        BloqueoSeleccionado = fila;
        NumeroActuacion = NombreOficio = MontoTexto = string.Empty;
        _oficio = null;
        var accion = fila.Tipo == "RETENCION_PLA" ? AccionGestionBloqueo.Ratificar : AccionGestionBloqueo.Levantar;
        AbrirModalFlotante(new FormularioGestionBloqueoCuenta(this, accion), 620);
    }

    [RelayCommand]
    private void AbrirLevantamientoBloqueo(FilaBloqueoTabla? fila)
    {
        if (!PuedeEditar || fila is not { PuedeLevantar: true })
        {
            return;
        }

        BloqueoSeleccionado = fila;
        NumeroActuacion = NombreOficio = MontoTexto = string.Empty;
        _oficio = null;
        AbrirModalFlotante(new FormularioGestionBloqueoCuenta(this, AccionGestionBloqueo.Levantar), 620);
    }

    [RelayCommand]
    private void AbrirTrasladoBloqueo(FilaBloqueoTabla? fila)
    {
        if (!PuedeEditar || fila is null || fila.Estado != "VIGENTE" || fila.Tipo is not ("JUDICIAL" or "RETENCION_PLA"))
        {
            return;
        }

        BloqueoSeleccionado = fila;
        NumeroActuacion = NombreOficio = MontoTexto = string.Empty;
        _oficio = null;
        AbrirModalFlotante(new FormularioGestionBloqueoCuenta(this, AccionGestionBloqueo.Trasladar), 620);
    }

    [RelayCommand]
    private Task EjecutarGestionBloqueoAsync(AccionGestionBloqueo accion, CancellationToken ct)
    {
        if (!PuedeEditar || BloqueoSeleccionado is not { Vigente: true } fila || BloqueoId != fila.BloqueoId)
        {
            return Task.CompletedTask;
        }

        return accion switch
        {
            AccionGestionBloqueo.Ratificar when fila.Tipo == "RETENCION_PLA" => RatificarUafeAsync(ct),
            AccionGestionBloqueo.Levantar when fila.Tipo is "JUDICIAL" or "RETENCION_PLA" => LevantarOrdenAsync(ct),
            AccionGestionBloqueo.Trasladar when fila.PuedeTrasladar => TrasladarFondosBceAsync(ct),
            _ => Task.CompletedTask,
        };
    }

    public string ResumenBloqueoSeleccionado => BloqueoSeleccionado is { } bloqueo
        ? $"Orden {bloqueo.NumeroOrden} · {bloqueo.TipoVisible} ({bloqueo.EstadoVisible}) · Retenido {bloqueo.ValorRetenido}"
        : !string.IsNullOrWhiteSpace(BloqueoId)
            ? "Bloqueo seleccionado."
            : "Seleccione un bloqueo en la tabla superior.";

    partial void OnPoliticaRetencionSeleccionadaChanged(OpcionPoliticaRetencion? value)
    {
        if (value is not null)
        {
            PoliticaRetencionId = value.PoliticaId;
        }
    }

    internal void ConectarSelectorOficio(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> seleccionar) =>
        _seleccionarOficio = seleccionar;

    partial void OnBloqueoSeleccionadoChanged(FilaBloqueoTabla? value)
    {
        if (value is not null)
        {
            BloqueoId = value.BloqueoId;
        }
    }

    internal Task CargarOficioAsync(string nombre, Stream flujo, CancellationToken ct) =>
        CargarArchivoDigitalProtegidoAsync(
            nombre,
            flujo,
            LimiteOficioBytes,
            archivo =>
            {
                _oficio = archivo;
                NombreOficio = archivo.Nombre;
            },
            "No se pudo leer el oficio seleccionado.",
            ct);

    [RelayCommand]
    private void AbrirAplicarOrden()
    {
        if (PuedeEditar)
        {
            AbrirDrawerFlotante(new FormularioAplicarBloqueoCuenta(this));
        }
    }

    [RelayCommand]
    private Task ElegirOficioAsync(CancellationToken ct) =>
        ElegirArchivoDigitalProtegidoAsync(
            _seleccionarOficio,
            LimiteOficioBytes,
            archivo =>
            {
                _oficio = archivo;
                NombreOficio = archivo.Nombre;
            },
            "No se pudo leer el oficio seleccionado.",
            ct);

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var numero = Canal.Operativo.UltimoNumeroCuenta;
        if (string.IsNullOrWhiteSpace(numero))
        {
            return Task.CompletedTask;
        }

        BusquedaCuenta = numero;
        return ConsultarBloqueosInternoAsync(numero, true, null, ct);
    }

    partial void OnBusquedaCuentaChanged(string value)
    {
        CancelarConsultaActiva(BuscarBloqueosCommand);
        _bloqueosConsultados = false;
        BloqueoSeleccionado = null;
        BloqueoId = ResumenCuenta = string.Empty;
        _bloqueos.Clear();
        PaginadorBloqueos.RefrescarFuente(_bloqueos);
    }

    internal void DesconectarVista() => CancelarConsultaActiva(BuscarBloqueosCommand);

    [RelayCommand]
    private Task BuscarBloqueosAsync(CancellationToken ct)
    {
        var entrada = string.IsNullOrWhiteSpace(BusquedaCuenta)
            ? Canal.Operativo.UltimoNumeroCuenta ?? Canal.Operativo.UltimaCuentaAhorroId ?? string.Empty
            : BusquedaCuenta.Trim();
        if (entrada.Length == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador o número de la cuenta de ahorro a consultar.");
            return Task.CompletedTask;
        }

        BusquedaCuenta = entrada;
        var esUuid = FormatosOperativos.TryParseUuid(entrada, out _);
        return ConsultarBloqueosInternoAsync(entrada, !esUuid, null, ct);
    }

    [RelayCommand]
    private Task LimpiarBloqueosAsync(CancellationToken ct)
    {
        CancelarConsultaActiva(BuscarBloqueosCommand, LimpiarBloqueosCommand);
        BusquedaCuenta = ResumenCuenta = string.Empty;
        BloqueoSeleccionado = null;
        _bloqueosConsultados = false;
        _bloqueos.Clear();
        PaginadorBloqueos.RefrescarFuente(_bloqueos);
        return Task.CompletedTask;
    }

    private Task ConsultarBloqueosInternoAsync(string clave, bool esNumeroCuenta, string? mensajeConfirmacionPrevio, CancellationToken ct) =>
        EjecutarConsultaAsync(
            () => UsuarioActualId is not null,
            async token =>
            {
                var sol = esNumeroCuenta
                    ? new ConsultarBloqueosCuentaSolicitud { NumeroCuenta = clave }
                    : new ConsultarBloqueosCuentaSolicitud { CuentaAhorroId = clave };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .ConsultarBloqueosCuentaAsync(sol, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _bloqueosConsultados = true;
                _cuentaConsultada = clave;
                _esNumeroCuentaConsultado = esNumeroCuenta;
                CuentaDestino = r.NumeroCuenta;
                Canal.Operativo.UltimaCuentaAhorroId = r.CuentaAhorroId;
                Canal.Operativo.UltimoNumeroCuenta = r.NumeroCuenta;
                ResumenCuenta = $"Cuenta {r.NumeroCuenta} ({r.EstadoCuenta}) · Contable {FormatosOperativos.FormatearDolares(r.SaldoContableCentavos)} · "
                    + $"Bloqueado {FormatosOperativos.FormatearDolares(r.SaldoBloqueadoCentavos)} · "
                    + $"Disponible {FormatosOperativos.FormatearDolares(r.SaldoDisponibleCentavos)}";

                BloqueoSeleccionado = null;
                _bloqueos.Clear();
                _bloqueos.AddRange(r.Bloqueos.Select(static b => new FilaBloqueoTabla(
                    b.BloqueoId,
                    b.Tipo,
                    b.Modalidad,
                    FormatosOperativos.FormatearDolares(b.MontoOrdenadoCentavos),
                    FormatosOperativos.FormatearDolares(b.ValorRetenidoCentavos),
                    b.Estado,
                    b.OrdenNumero,
                    b.VencidaSinRatificacion ? $"Vencida UAFE: {b.AvisoVencimiento}" : b.AvisoSaldoDisponible)));
                PaginadorBloqueos.RefrescarFuente(_bloqueos);
            },
            () =>
            {
                _bloqueosConsultados = false;
                BloqueoSeleccionado = null;
                ResumenCuenta = string.Empty;
                _bloqueos.Clear();
                PaginadorBloqueos.RefrescarFuente(_bloqueos);
            },
            () => _bloqueos.Count > 0,
            "No se pudieron consultar los bloqueos de la cuenta.",
            ct,
            mensajeConfirmacionPrevio);

    [RelayCommand]
    private async Task AplicarOrdenAsync(CancellationToken ct)
    {
        if (!PuedeEditar || TipoMedida is not { } medida || string.IsNullOrWhiteSpace(OrdenNumero) || string.IsNullOrWhiteSpace(OrdenAutoridad))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique cuenta, tipo de medida, número de orden y autoridad emisora.");
            return;
        }

        if (!TryConstruirOficio(out var oficio))
        {
            return;
        }

        var clave = string.IsNullOrWhiteSpace(CuentaDestino) ? BusquedaCuenta.Trim() : CuentaDestino.Trim();
        var solicitud = new AplicarOrdenJudicialSolicitud
        {
            TipoMedida = medida.Codigo,
            OrdenNumero = OrdenNumero.Trim(),
            OrdenAutoridad = OrdenAutoridad.Trim(),
            OrdenRecibidaEnUtc = OrdenRecibidaUtc.Trim(),
            OficioDigital = oficio,
        };
        if (FormatosOperativos.TryParseUuid(clave, out var cuentaUuid))
        {
            solicitud.CuentaAhorroId = cuentaUuid.ToString("D");
        }
        else if (clave.Length > 0)
        {
            solicitud.NumeroCuenta = clave;
        }
        else
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador o número de cuenta afectada.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(MontoTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(MontoTexto, out var montoCentavos))
            {
                PublicarAviso(TipoNotificacion.Error, "El monto de retención debe ser un valor positivo en dólares.");
                return;
            }

            solicitud.MontoCentavos = montoCentavos;
        }

        await EjecutarOrdenJudicialAsync(
            "D3.AplicarOrdenJudicial",
            solicitud,
            async (id, s, token) =>
            {
                s.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .AplicarOrdenJudicialAsync(s, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            b => $"Orden {b.OrdenNumero} aplicada ({b.Estado}).",
            ct);
    }

    [RelayCommand]
    private Task LevantarOrdenAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !FormatosOperativos.TryParseUuid(BloqueoId, out var bloqueo) || string.IsNullOrWhiteSpace(NumeroActuacion))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione o ingrese el identificador del bloqueo y el número de oficio.");
            return Task.CompletedTask;
        }

        if (!TryConstruirOficio(out var oficio))
        {
            return Task.CompletedTask;
        }

        var solicitud = new LevantarOrdenJudicialSolicitud
        {
            BloqueoId = bloqueo.ToString("D"),
            LevantamientoNumero = NumeroActuacion.Trim(),
            OficioDigital = oficio,
        };
        return EjecutarOrdenJudicialAsync(
            "D3.LevantarOrdenJudicial",
            solicitud,
            async (id, s, token) =>
            {
                s.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .LevantarOrdenJudicialAsync(s, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            b => $"Orden levantada ({b.Estado}) · Disponible {FormatosOperativos.FormatearDolares(b.SaldoDisponibleCentavos)}.",
            ct);
    }

    [RelayCommand]
    private Task RatificarUafeAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !FormatosOperativos.TryParseUuid(BloqueoId, out var bloqueo) || string.IsNullOrWhiteSpace(NumeroActuacion))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione el identificador del bloqueo UAFE y el número de ratificación judicial.");
            return Task.CompletedTask;
        }

        if (!TryConstruirOficio(out var oficio))
        {
            return Task.CompletedTask;
        }

        var solicitud = new RatificarOrdenUafeSolicitud
        {
            BloqueoId = bloqueo.ToString("D"),
            RatificacionNumero = NumeroActuacion.Trim(),
            OficioDigital = oficio,
        };
        if (!string.IsNullOrWhiteSpace(MontoTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(MontoTexto, out var nuevoMonto))
            {
                PublicarAviso(TipoNotificacion.Error, "El nuevo monto de ratificación debe ser un valor positivo en dólares.");
                return Task.CompletedTask;
            }

            solicitud.NuevoMontoCentavos = nuevoMonto;
        }

        return EjecutarOrdenJudicialAsync(
            "D3.RatificarOrdenUafe",
            solicitud,
            async (id, s, token) =>
            {
                s.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .RatificarOrdenUafeAsync(s, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            b => $"Retención UAFE ratificada ({b.Estado}) · Oficio {b.RatificacionNumero}.",
            ct);
    }

    [RelayCommand]
    private async Task TrasladarFondosBceAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !FormatosOperativos.TryParseUuid(BloqueoId, out var bloqueo) || string.IsNullOrWhiteSpace(NumeroActuacion))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione el identificador del bloqueo y el número de orden de traslado BCE.");
            return;
        }

        if (!TryConstruirOficio(out var oficio))
        {
            return;
        }

        var solicitud = new TrasladarFondosOrdenJudicialSolicitud
        {
            BloqueoId = bloqueo.ToString("D"),
            OrdenNumero = NumeroActuacion.Trim(),
            OficioDigital = oficio,
        };
        if (!string.IsNullOrWhiteSpace(MontoTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(MontoTexto, out var montoTraslado))
            {
                PublicarAviso(TipoNotificacion.Error, "El monto a trasladar debe ser un valor positivo en dólares.");
                return;
            }

            solicitud.MontoCentavos = montoTraslado;
        }

        var generacion = GeneracionConsultaActual;
        await EjecutarEscrituraAsync(
            OperacionesIdempotentes.TrasladarFondosJudicial,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .TrasladarFondosOrdenJudicialAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Traslado is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo trasladar fondos al BCE." },
            r =>
            {
                CerrarFormularioFlotanteAlExito();
                var t = r.Traslado!;
                PublicarAviso(TipoNotificacion.Exito,
                    $"Traslado BCE {FormatosOperativos.FormatearDolares(t.MontoTrasladadoCentavos)} · Comp. {t.Comprobante} · Asiento {t.NumeroAsiento}.");
            },
            ct);

        await ReconsultarSiAplicaAsync(generacion, ct);
    }

    private async Task EjecutarOrdenJudicialAsync<TSolicitud>(
        string operacion,
        TSolicitud solicitud,
        Func<Guid, TSolicitud, CancellationToken, Task<OrdenJudicialRespuesta>> invocar,
        Func<BloqueoAhorroResumen, string> formatearExito,
        CancellationToken ct)
    {
        var generacion = GeneracionConsultaActual;
        await EjecutarEscrituraAsync(
            operacion,
            (id, token) => invocar(id, solicitud, token),
            static r => r.Exito && r.Bloqueo is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo procesar la orden judicial." },
            r =>
            {
                BloqueoId = r.Bloqueo!.BloqueoId;
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, formatearExito(r.Bloqueo));
            },
            ct);

        await ReconsultarSiAplicaAsync(generacion, ct);
    }

    private async Task ReconsultarSiAplicaAsync(int generacion, CancellationToken ct)
    {
        if (_bloqueosConsultados && TipoMensaje == TipoNotificacion.Exito
            && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            await ConsultarBloqueosInternoAsync(_cuentaConsultada, _esNumeroCuentaConsultado, Mensaje, ct);
        }
    }

    private bool TryConstruirOficio(out ArchivoRespaldoSolicitud oficio)
    {
        oficio = new ArchivoRespaldoSolicitud();
        if (_oficio is not { } archivo)
        {
            PublicarAviso(TipoNotificacion.Error, "Adjunte el oficio digitalizado antes de registrar la orden.");
            return false;
        }

        if (!FormatosOperativos.TryParseUuid(PoliticaRetencionId, out var politicaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique el identificador de la política de retención documental del oficio.");
            return false;
        }

        oficio = FormatosOperativos.CrearArchivoRespaldo(archivo, "EVIDENCIA", "CONFIDENCIAL", politicaId.ToString("D"));
        return true;
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(BuscarBloqueosCommand, LimpiarBloqueosCommand);
        _bloqueosConsultados = false;
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(BuscarBloqueosCommand, LimpiarBloqueosCommand);
        _seleccionarOficio = null;
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        BusquedaCuenta = ResumenCuenta = CuentaDestino = MontoTexto = OrdenNumero = OrdenAutoridad =
            BloqueoId = NumeroActuacion = NombreOficio = string.Empty;
        PoliticaRetencionSeleccionada = CatalogoPoliticasRetencion.PorDefectoDigital;
        PoliticaRetencionId = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
        OrdenRecibidaUtc = Canal.Reloj.GetUtcNow().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        TipoMedida = null;
        _oficio = null;
        BloqueoSeleccionado = null;
        _bloqueos.Clear();
        PaginadorBloqueos.RefrescarFuente(_bloqueos);
    }

    public sealed record OpcionBloqueo(string Codigo, string Etiqueta);
}
