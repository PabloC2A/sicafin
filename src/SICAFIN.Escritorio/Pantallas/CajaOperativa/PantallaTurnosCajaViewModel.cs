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
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.AbrirTurno, CatalogoPermisos.CerrarTurnoConArqueo];


    public ObservableCollection<OpcionCajaVentanilla> CajasDisponibles { get; } = [];

    public ObservableCollection<OpcionUsuarioCatalogo> TestigosDisponibles { get; } =
        [new OpcionUsuarioCatalogo(string.Empty, "Sin testigo")];

    public IReadOnlyList<OpcionPoliticaRetencion> PoliticasRetencion { get; } = CatalogoPoliticasRetencion.Predeterminadas;

    public IReadOnlyList<FilaDenominacionArqueo> Denominaciones { get; } = FilaDenominacionArqueo.CrearTablaEcuador();

    public IReadOnlyList<string> ClasificacionesActa { get; } = ["INTERNA", "CONFIDENCIAL", "PUBLICA"];

    [ObservableProperty] public partial int IndicePestana { get; set; }
    [ObservableProperty] public partial bool PuedeAbrirTurno { get; private set; } = true;
    [ObservableProperty] public partial bool PuedeCerrarTurno { get; private set; } = true;

    [ObservableProperty] public partial OpcionCajaVentanilla? CajaSeleccionada { get; set; }
    [ObservableProperty] public partial string CajaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SaldoInicialTexto { get; set; } = "0.00";
    [ObservableProperty] public partial string ResumenTurno { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenTurnoCierre))]
    public partial string TurnoCierreId { get; set; } = string.Empty;

    [ObservableProperty] public partial OpcionUsuarioCatalogo? TestigoSeleccionado { get; set; }
    [ObservableProperty] public partial string TestigoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string Justificacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ClasificacionActa { get; set; } = "CONFIDENCIAL";
    [ObservableProperty] public partial OpcionPoliticaRetencion? PoliticaRetencionSeleccionada { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital;
    [ObservableProperty] public partial string PoliticaRetencionId { get; set; } = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
    [ObservableProperty] public partial string NombreActa { get; private set; } = string.Empty;
    [ObservableProperty] public partial string SaldoSistemaArqueo { get; private set; } = string.Empty;
    [ObservableProperty] public partial string FisicoArqueo { get; private set; } = string.Empty;
    [ObservableProperty] public partial string DiferenciaArqueo { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ResumenArqueo { get; private set; } = string.Empty;

    /// <summary>Resumen legible del turno que se cerrará o arqueará automáticamente.</summary>
    public string ResumenTurnoCierre => !string.IsNullOrWhiteSpace(TurnoCierreId) || !string.IsNullOrWhiteSpace(Canal.Operativo.TurnoActivoId)
        ? "Turno operativo activo listo en esta sesión."
        : "Se utilizará el turno abierto de su usuario (o pulse Precargar turno de sesión).";

    /// <inheritdoc />
    public override void AplicarSesion(ContextoSesionCliente sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        EstablecerAutorizacion(
            sesion.TieneCapacidad(CatalogoPermisos.AbrirTurno),
            sesion.TieneCapacidad(CatalogoPermisos.CerrarTurnoConArqueo));
    }

    internal void EstablecerAutorizacion(bool puedeAbrir, bool puedeCerrar)
    {
        PuedeAbrirTurno = puedeAbrir;
        PuedeCerrarTurno = puedeCerrar;
        IndicePestana = puedeAbrir ? 0 : 1;
    }

    internal void ConectarSelectorActa(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> seleccionar) =>
        _seleccionarActa = seleccionar;

    internal void DesconectarSelectorActa(Func<Func<string, Stream, CancellationToken, Task>, CancellationToken, Task> seleccionar)
    {
        if (ReferenceEquals(_seleccionarActa, seleccionar))
        {
            _seleccionarActa = null;
        }
    }

    partial void OnCajaSeleccionadaChanged(OpcionCajaVentanilla? value)
    {
        if (value is not null)
        {
            CajaId = value.CajaId;
        }
    }

    partial void OnTestigoSeleccionadoChanged(OpcionUsuarioCatalogo? value) =>
        TestigoId = value?.UsuarioId ?? string.Empty;

    partial void OnPoliticaRetencionSeleccionadaChanged(OpcionPoliticaRetencion? value)
    {
        if (value is not null)
        {
            PoliticaRetencionId = value.PoliticaId;
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        PrecargarTurnoSesion();
        await CargarCajasAsync(ct);
        PrecargarTurnoSesion();
        var (usuarios, _) = await ConsultasRapidasCanal.ListarUsuariosActivosAsync(Canal, Plazo(), ct);
        TestigosDisponibles.Clear();
        TestigosDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin testigo"));
        foreach (var usuario in usuarios)
        {
            TestigosDisponibles.Add(usuario);
        }

        TestigoSeleccionado = TestigosDisponibles[0];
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
            CajaSeleccionada = CajasDisponibles.FirstOrDefault(c => string.Equals(c.CajaId, CajaId, StringComparison.OrdinalIgnoreCase));
        }

        OnPropertyChanged(nameof(ResumenTurnoCierre));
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
                var ventanillas = 0;
                var fondos = 0;
                foreach (var caja in r.Cajas)
                {
                    var numero = caja.Tipo == TipoCajaContrato.TipoCajaFondo ? ++fondos : ++ventanillas;
                    var tipo = caja.Tipo == TipoCajaContrato.TipoCajaFondo ? "Fondo" : "Ventanilla";
                    CajasDisponibles.Add(new OpcionCajaVentanilla(
                        caja.CajaId,
                        $"{tipo} #{numero} · Límite {FormatosOperativos.FormatearDolares(caja.LimiteEfectivo?.Centavos ?? 0)}"));
                }

                if (CajasDisponibles.Count > 0 && CajaSeleccionada is null)
                {
                    CajaSeleccionada = CajasDisponibles[0];
                }
            },
            () => CajasDisponibles.Clear(),
            () => CajasDisponibles.Count > 0,
            "No se pudieron consultar las cajas disponibles.",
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
                SaldoSistemaArqueo = FormatosOperativos.FormatearDolares(r.TotalSistema?.Centavos ?? 0);
                FisicoArqueo = FormatosOperativos.FormatearDolares(r.TotalFisico?.Centavos ?? 0);
                DiferenciaArqueo = FormatosOperativos.FormatearDolares(r.Diferencia?.Centavos ?? 0);
                ResumenArqueo = $"Sistema {FormatosOperativos.FormatearDolares(r.TotalSistema?.Centavos ?? 0)} · "
                    + $"Físico {FormatosOperativos.FormatearDolares(r.TotalFisico?.Centavos ?? 0)} · "
                    + $"Diferencia {FormatosOperativos.FormatearDolares(r.Diferencia?.Centavos ?? 0)} ({r.Resultado})"
                    + (r.ExigeTestigo ? " · Exige testigo" : string.Empty)
                    + (r.RequiereJustificacion ? " · Requiere justificación" : string.Empty);
                PublicarAviso(TipoNotificacion.Informacion, $"Previsualización de arqueo: {r.Resultado}.");
            },
            LimpiarPrevisualizacion,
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
        FilaDenominacionArqueo.ConstruirDetalles(
            Denominaciones,
            static (dinero, cantidad) => new DetalleConteoContrato { Denominacion = dinero, Cantidad = cantidad });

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

    private void LimpiarPrevisualizacion() =>
        SaldoSistemaArqueo = FisicoArqueo = DiferenciaArqueo = ResumenArqueo = string.Empty;

    protected override void LimpiarFormulario()
    {
        CajasDisponibles.Clear();
        CajaSeleccionada = null;
        TestigosDisponibles.Clear();
        TestigosDisponibles.Add(new OpcionUsuarioCatalogo(string.Empty, "Sin testigo"));
        TestigoSeleccionado = TestigosDisponibles[0];
        PoliticaRetencionSeleccionada = CatalogoPoliticasRetencion.PorDefectoDigital;
        LimpiarPrevisualizacion();
        CajaId = TurnoCierreId = TestigoId = Justificacion = NombreActa = ResumenTurno = ResumenArqueo = string.Empty;
        PoliticaRetencionId = CatalogoPoliticasRetencion.PorDefectoDigital.PoliticaId;
        SaldoInicialTexto = "0.00";
        ClasificacionActa = "CONFIDENCIAL";
        _acta = null;
        FilaDenominacionArqueo.Reiniciar(Denominaciones);
    }
}
