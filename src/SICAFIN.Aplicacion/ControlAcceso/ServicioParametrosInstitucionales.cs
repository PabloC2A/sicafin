using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Institucion;

namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>Comando idempotente para registrar una versión de parámetro institucional sin biblioteca jurídica.</summary>
public sealed record RegistrarParametroInstitucionalComando(
    Guid ComandoId,
    string Codigo,
    long Valor,
    string Unidad,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null,
    string? ReferenciaOrigen = null,
    Guid? AutorizacionId = null);

/// <summary>Proyección libre de dominio de un parámetro institucional versionado.</summary>
public sealed record ParametroInstitucionalDto(
    Guid ParametroInstitucionalId,
    string Codigo,
    long Valor,
    string Unidad,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    string? ReferenciaOrigen,
    Guid? AutorizacionId,
    Guid RegistradoPor,
    DateTimeOffset RegistradoEn);

/// <summary>
/// Administra parámetros institucionales versionados por vigencia (<c>cfg_parametro_institucional</c>)
/// sin requerir gestión de cuerpos legales ni artículos normativos (<c>reg_articulo_norma</c>).
/// </summary>
public sealed class ServicioParametrosInstitucionales
{
    private const string OperacionRegistrar = "institucion.registrar_parametro";
    private const string EntidadTabla = "cfg_parametro_institucional";

    private static readonly PoliticaAutorizacion PoliticaAdministrar =
        PoliticaAutorizacion.PermisoEfectivo(
            PermisosSistema.ConfigurarInstitucion,
            "No tiene permiso efectivo para configurar parámetros institucionales.");

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IParametroInstitucionalRepositorio _parametros;
    private readonly IEventoOperacionRepositorio _historial;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ISesion _sesion;
    private readonly TimeProvider _reloj;

    public ServicioParametrosInstitucionales(
        EjecutorComandoIdempotente ejecutor,
        IParametroInstitucionalRepositorio parametros,
        IEventoOperacionRepositorio historial,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(parametros);
        ArgumentNullException.ThrowIfNull(historial);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);
        _ejecutor = ejecutor;
        _parametros = parametros;
        _historial = historial;
        _sesiones = sesiones;
        _sesion = sesion;
        _reloj = reloj;
    }

    public Task<Resultado<ParametroInstitucionalDto>> Registrar(
        RegistrarParametroInstitucionalComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Task.FromResult<Resultado<ParametroInstitucionalDto>>(
                Error.Funcional("E-COM-COMANDO-INVALIDO", "El identificador del comando es obligatorio."));
        }

        if (!_sesion.Autenticada || _sesion.EsSistema
            || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            || _sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return Task.FromResult<Resultado<ParametroInstitucionalDto>>(
                Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para registrar parámetros institucionales."));
        }

        return _ejecutor.Ejecutar(new EstrategiaRegistrar(this, comando, actorId, sesionId), ct);
    }

    public async Task<Resultado<IReadOnlyList<ParametroInstitucionalDto>>> Listar(
        string? codigo = null,
        int limite = 200,
        CancellationToken ct = default)
    {
        if (!_sesion.Autenticada || _sesion.EsSistema)
        {
            return Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para consultar parámetros institucionales.");
        }

        var items = await _parametros.Listar(codigo, limite, ct).ConfigureAwait(false);
        return items.Select(Mapear).ToList();
    }

    public async Task<RespuestaAplicacion<ParametroInstitucionalDto>> RegistrarParaServicio(
        RegistrarParametroInstitucionalComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await Registrar(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<IReadOnlyList<ParametroInstitucionalDto>>> ListarParaServicio(
        string? codigo = null,
        int limite = 200,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await Listar(codigo, limite, ct).ConfigureAwait(false));

    private sealed class EstrategiaRegistrar(
        ServicioParametrosInstitucionales servicio,
        RegistrarParametroInstitucionalComando comando,
        Guid actorId,
        Guid sesionId) : IEstrategiaComandoIdempotente<ParametroInstitucionalDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrar;
        public string EntidadTabla => ServicioParametrosInstitucionales.EntidadTabla;

        public async Task<Resultado<SalidaComando<ParametroInstitucionalDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default)
        {
            var ahora = servicio._reloj.GetUtcNow();
            var roles = await servicio._sesiones.ObtenerRolesYPermisos(transaccion, actorId, ct)
                .ConfigureAwait(false);
            var auth = PoliticaAdministrar.Evaluar(roles);
            if (auth.EsFallo)
            {
                return auth.Error;
            }

            var id = Guid.CreateVersion7();
            var creacion = ParametroInstitucional.Crear(
                id,
                comando.Codigo,
                comando.Valor,
                comando.Unidad,
                comando.VigenteDesde,
                comando.VigenteHasta,
                comando.ReferenciaOrigen,
                comando.AutorizacionId,
                actorId,
                ahora);
            if (creacion.EsFallo)
            {
                return creacion.Error;
            }

            await servicio._parametros.Insertar(transaccion, creacion.Valor, ct).ConfigureAwait(false);

            var evento = EventoOperacionAuditoria.Crear(
                Guid.CreateVersion7(),
                sesionId,
                actorId,
                comando.ComandoId,
                ahora,
                "INSTITUCION",
                OperacionRegistrar,
                EntidadTabla,
                id.ToString("D"),
                ResultadoEventoOperacion.Exito,
                autorizacionId: comando.AutorizacionId,
                detalleResumen: $"Parámetro {creacion.Valor.Codigo} = {creacion.Valor.Valor} ({creacion.Valor.Unidad}) vigente desde {creacion.Valor.VigenteDesde:yyyy-MM-dd}");
            if (evento.EsExito)
            {
                await servicio._historial.Insertar(transaccion, evento.Valor, ct).ConfigureAwait(false);
            }

            var dto = Mapear(creacion.Valor);
            return new SalidaComando<ParametroInstitucionalDto>(id.ToString("D"), dto);
        }
    }

    private static ParametroInstitucionalDto Mapear(ParametroInstitucional p) => new(
        p.ParametroInstitucionalId,
        p.Codigo,
        p.Valor,
        p.Unidad,
        p.VigenteDesde,
        p.VigenteHasta,
        p.ReferenciaOrigen,
        p.AutorizacionId,
        p.RegistradoPor,
        p.RegistradoEn);
}
