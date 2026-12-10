using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.CajaOperativa;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Opción seleccionable de caja consultada.</summary>
public sealed record OpcionCajaVentanilla(string CajaId, string Descripcion);

/// <summary>Apertura, previsualización de arqueo y cierre definitivo de turno en ventanilla.</summary>
public sealed partial class PantallaTurnosCajaViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    private const long LimiteActaBytes = 10 * 1024 * 1024;
    private Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task>? _seleccionarActa;
    private ArchivoDigitalCargado? _acta;

    /// <inheritdoc />
    public string Titulo => "Turnos y arqueo";

    /// <inheritdoc />
    public string Modulo => "Caja y ventanilla";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d1.abrir_turno", "d1.cerrar_turno_con_arqueo"];

    internal override string RolRequerido => "CAJERO";

    public ObservableCollection<OpcionCajaVentanilla> CajasDisponibles { get; } = [];

    public IReadOnlyList<FilaDenominacionArqueo> Denominaciones { get; } = FilaDenominacionArqueo.CrearTablaEcuador();

    public IReadOnlyList<string> ClasificacionesActa { get; } = ["INTERNA", "CONFIDENCIAL", "PUBLICA"];

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeAbrirTurno { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeCerrarTurno { get; private set; } = true;

    [ObservableProperty] public partial OpcionCajaVentanilla? CajaSeleccionada { get; set; }
    [ObservableProperty] public partial string CajaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SaldoInicialTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string ResumenTurno { get; private set; } = string.Empty;

    [ObservableProperty] public partial string TurnoCierreId { get; set; } = string.Empty;
    [ObservableProperty] public partial string TestigoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string Justificacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ClasificacionActa { get; set; } = "CONFIDENCIAL";
    [ObservableProperty] public partial string PoliticaRetencionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NombreActa { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ResumenArqueo { get; private set; } = string.Empty;

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.PuedeOperar(sesion.EsCajero, "d1.abrir_turno"),
            sesion.PuedeOperar(sesion.EsCajero, "d1.cerrar_turno_con_arqueo"));
    }

    internal void EstablecerAutorizacion(bool puedeAbrir, bool puedeCerrar)
    {
        PuedeAbrirTurno = puedeAbrir;
        PuedeCerrarTurno = puedeCerrar;
        IndicePestana = puedeAbrir ? 0 : 1;
    }

    internal void ConectarSelectorActa(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> seleccionar) =>
        _seleccionarActa = seleccionar;

    partial void OnCajaSeleccionadaChanged(OpcionCajaVentanilla? value)
    {
        if (value is not null)
        {
            CajaId = value.CajaId;
        }
    }

    [RelayCommand]
    private void PrecargarTurnoSesion()
    {
        if (!string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId))
        {
            TurnoCierreId = Canal.Operativo.TurnoActivoId;
        }

        if (!string.IsNullOrWhiteSpace(Canal.Operativo.CajaActivaId))
        {
            CajaId = Canal.Operativo.CajaActivaId;
        }
    }

    [RelayCommand]
    private Task CargarCajasAsync(CancellationToken ct) =>
        EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .ListarCajasYTiposTransaccionAsync(
                        new ListarCajasYTiposTransaccionSolicitud(),
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                CajasDisponibles.Clear();
                foreach (var caja in r.Cajas)
                {
                    CajasDisponibles.Add(new OpcionCajaVentanilla(
                        caja.CajaId,
                        $"{caja.Tipo} · Límite {FormatosOperativos.FormatearDolares(caja.LimiteEfectivo?.Centavos ?? 0)} · {caja.CajaId}"));
                }

                if (CajasDisponibles.Count > 0 && CajaSeleccionada is null)
                {
                    CajaSeleccionada = CajasDisponibles[0];
                }
            },
            () => CajasDisponibles.Clear(),
            () => CajasDisponibles.Count > 0,
            "No se pudieron consultar las cajas (puede ingresar el identificador manualmente si no posee permiso de configuración de cajas).",
            ct);

    [RelayCommand]
    private Task AbrirTurnoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeAbrirTurno)
        {
            return Task.CompletedTask;
        }

        if (!FormatosOperativos.TryParseUuid(CajaId, out var cajaUuid)
            || !FormatosOperativos.TryParseCentavos(SaldoInicialTexto, out var saldoCentavos, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la caja y un saldo inicial válido (>= 0).");
            return Task.CompletedTask;
        }

        var solicitud = new AbrirTurnoSolicitud
        {
            CajaId = cajaUuid.ToString("D"),
            SaldoInicial = new Dinero { Centavos = saldoCentavos },
        };

        return EjecutarEscrituraAsync(
            "D1.AbrirTurno",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .AbrirTurnoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo abrir el turno." },
            r =>
            {
                Canal.Operativo.TurnoActivoId = r.TurnoId;
                Canal.Operativo.CajaActivaId = r.CajaId;
                TurnoCierreId = r.TurnoId;
                ResumenTurno = $"Turno abierto {r.TurnoId} · Fecha {FechaVisible.Formatear(r.Fecha)} · Saldo sistema {FormatosOperativos.FormatearDolares(r.SaldoSistema?.Centavos ?? 0)} ({r.Estado})";
                PublicarAviso(TipoNotificacion.Exito, $"Turno abierto en caja ({FechaVisible.Formatear(r.Fecha)}).");
            },
            ct);
    }

    [RelayCommand]
    private Task CalcularArqueoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeCerrarTurno)
        {
            return Task.CompletedTask;
        }

        if (FilaDenominacionArqueo.ObtenerErrorConteo(Denominaciones) is { } errorConteo)
        {
            PublicarAviso(TipoNotificacion.Error, errorConteo);
            return Task.CompletedTask;
        }

        var turnoTexto = string.IsNullOrWhiteSpace(TurnoCierreId) ? Canal.Operativo.TurnoActivoId : TurnoCierreId;
        if (!FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId))
        {
            PublicarAviso(TipoNotificacion.Error, "El identificador del turno debe tener formato estándar o quedar vacío para usar el turno abierto del cajero.");
            return Task.CompletedTask;
        }

        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeCerrarTurno,
            async token =>
            {
                var sol = new ArquearTurnoSolicitud { TurnoId = turnoId };
                sol.Detalles.AddRange(ConstruirDetallesConteo());
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .ArquearTurnoAsync(sol, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                Canal.Operativo.TurnoActivoId = r.TurnoId;
                TurnoCierreId = r.TurnoId;
                ResumenArqueo = $"Sistema {FormatosOperativos.FormatearDolares(r.TotalSistema?.Centavos ?? 0)} · "
                    + $"Físico {FormatosOperativos.FormatearDolares(r.TotalFisico?.Centavos ?? 0)} · "
                    + $"Diferencia {FormatosOperativos.FormatearDolares(r.Diferencia?.Centavos ?? 0)} ({r.Resultado})"
                    + (r.ExigeTestigo ? " · Exige testigo" : string.Empty)
                    + (r.RequiereJustificacion ? " · Requiere justificación" : string.Empty);
                PublicarAviso(TipoNotificacion.Informacion, $"Previsualización de arqueo: {r.Resultado}.");
            },
            () => ResumenArqueo = string.Empty,
            static () => false,
            "No se pudo calcular el arqueo del turno.",
            ct);
    }

    internal Task CargarActaAsync(string nombre, Stream flujo, CancellationToken ct) =>
        CargarArchivoDigitalProtegidoAsync(
            nombre,
            flujo,
            LimiteActaBytes,
            archivo =>
            {
                _acta = archivo;
                NombreActa = archivo.Nombre;
            },
            "No se pudo leer el acta seleccionada.",
            ct);

    [RelayCommand]
    private Task ElegirActaAsync(CancellationToken ct) =>
        ElegirArchivoDigitalProtegidoAsync(
            _seleccionarActa,
            LimiteActaBytes,
            archivo =>
            {
                _acta = archivo;
                NombreActa = archivo.Nombre;
            },
            "No se pudo leer el acta seleccionada.",
            ct);

    [RelayCommand]
    private Task CerrarTurnoConArqueoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeCerrarTurno)
        {
            return Task.CompletedTask;
        }

        if (FilaDenominacionArqueo.ObtenerErrorConteo(Denominaciones) is { } errorConteo)
        {
            PublicarAviso(TipoNotificacion.Error, errorConteo);
            return Task.CompletedTask;
        }

        var turnoTexto = string.IsNullOrWhiteSpace(TurnoCierreId) ? Canal.Operativo.TurnoActivoId : TurnoCierreId;
        if (!FormatosOperativos.TryParseUuidOpcional(turnoTexto, out var turnoId)
            || !FormatosOperativos.TryParseUuidOpcional(TestigoId, out var testigoId)
            || !FormatosOperativos.TryParseUuid(PoliticaRetencionId, out var politicaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique el identificador de política de retención y los identificadores opcionales de turno y testigo.");
            return Task.CompletedTask;
        }

        if (_acta is not { } acta)
        {
            PublicarAviso(TipoNotificacion.Error, "Adjunte el acta firmada del arqueo antes de cerrar el turno.");
            return Task.CompletedTask;
        }

        var solicitud = new CerrarTurnoConArqueoSolicitud
        {
            TurnoId = turnoId,
            TestigoId = testigoId,
            Justificacion = Justificacion.Trim(),
            Acta = new ActaArqueoContrato
            {
                NombreArchivo = acta.Nombre,
                Clasificacion = ClasificacionActa,
                Contenido = acta.Contenido,
                PoliticaRetencionId = politicaId.ToString("D"),
                HuellaSha256Esperada = acta.HuellaSha256,
                TamanoBytesDeclarado = acta.TamanoBytes,
            },
        };
        solicitud.Detalles.AddRange(ConstruirDetallesConteo());

        return EjecutarEscrituraAsync(
            "D1.CerrarTurnoConArqueo",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                    .CerrarTurnoConArqueoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo cerrar el turno con arqueo." },
            r =>
            {
                Canal.Operativo.TurnoActivoId = null;
                Canal.Operativo.CajaActivaId = null;
                ResumenArqueo = $"Turno {r.EstadoTurno} · Arqueo {r.Resultado} · Diferencia {FormatosOperativos.FormatearDolares(r.Diferencia?.Centavos ?? 0)}"
                    + (r.PendienteRegularizar ? " · Pendiente regularización contable" : string.Empty);
                PublicarAviso(TipoNotificacion.Exito, $"Turno cerrado con arqueo ({r.Resultado}).");
            },
            ct);
    }

    private IEnumerable<DetalleConteoContrato> ConstruirDetallesConteo() =>
        Denominaciones
            .Where(static d => d.Cantidad > 0)
            .Select(static d => new DetalleConteoContrato
            {
                Denominacion = new Dinero { Centavos = d.DenominacionCentavos },
                Cantidad = d.Cantidad,
            });

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(CargarCajasCommand, CalcularArqueoCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(CargarCajasCommand, CalcularArqueoCommand);
        _seleccionarActa = null;
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        CajasDisponibles.Clear();
        CajaSeleccionada = null;
        CajaId = TurnoCierreId = TestigoId = Justificacion = PoliticaRetencionId = NombreActa = ResumenTurno = ResumenArqueo = string.Empty;
        SaldoInicialTexto = "0.00";
        ClasificacionActa = "CONFIDENCIAL";
        _acta = null;
        foreach (var fila in Denominaciones)
        {
            fila.CantidadTexto = "0";
        }
    }
}
