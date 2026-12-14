using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Institucion;

namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>Comando idempotente para actualizar el estado y modalidad de una capacidad institucional.</summary>
public sealed record ActualizarCapacidadInstitucionalComando(
    Guid ComandoId,
    string CodigoCapacidad,
    EstadoCapacidadInstitucional NuevoEstado,
    ModalidadCapacidad NuevaModalidad,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    string? MotivoCambio);

/// <summary>Proyección libre de dominio de una capacidad institucional.</summary>
public sealed record CapacidadInstitucionalDto(
    Guid CapacidadInstitucionId,
    string Codigo,
    string Nombre,
    CategoriaCapacidad Categoria,
    bool PuedeDeshabilitarse,
    bool PermiteModalidadExterna,
    string Descripcion,
    EstadoCapacidadInstitucional Estado,
    ModalidadCapacidad Modalidad,
    bool PermiteOperacionEscritura,
    bool PermiteConsulta,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    string? MotivoCambio,
    DateTimeOffset ActualizadoEn);

/// <summary>
/// Servicio de aplicación para consultar y administrar la matriz de capacidades institucionales
/// habilitadas para la caja de ahorro o caja comunal.
/// </summary>
public sealed class ServicioConfigurarCapacidadesInstitucionales
{
    private const string OperacionActualizar = "institucion.configurar_capacidades";
    private const string EntidadTabla = "cfg_capacidad_institucion";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly ICapacidadInstitucionalRepositorio _capacidades;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ISesion _sesion;
    private readonly TimeProvider _reloj;

    /// <summary>Crea el servicio.</summary>
    public ServicioConfigurarCapacidadesInstitucionales(
        EjecutorComandoIdempotente ejecutor,
        ICapacidadInstitucionalRepositorio capacidades,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(capacidades);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);
        _ejecutor = ejecutor;
        _capacidades = capacidades;
        _sesiones = sesiones;
        _sesion = sesion;
        _reloj = reloj;
    }

    /// <summary>Lista todas las capacidades institucionales y su estado vigente.</summary>
    public async Task<Resultado<IReadOnlyList<CapacidadInstitucionalDto>>> Listar(CancellationToken ct = default)
    {
        var lista = await _capacidades.ListarTodas(ct).ConfigureAwait(false);
        return lista.Select(Mapear).ToList();
    }

    /// <summary>Actualiza el estado y modalidad de una capacidad configurable de manera idempotente y auditada.</summary>
    public Task<Resultado<CapacidadInstitucionalDto>> Actualizar(
        ActualizarCapacidadInstitucionalComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Task.FromResult<Resultado<CapacidadInstitucionalDto>>(
                Error.Funcional("E-COM-COMANDO-INVALIDO", "El identificador del comando es obligatorio."));
        }

        if (string.IsNullOrWhiteSpace(comando.CodigoCapacidad))
        {
            return Task.FromResult<Resultado<CapacidadInstitucionalDto>>(
                Error.Funcional("E-INS-CAPACIDAD-CODIGO", "El código de capacidad institucional es obligatorio."));
        }

        if (!_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Task.FromResult<Resultado<CapacidadInstitucionalDto>>(
                Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para configurar capacidades institucionales."));
        }

        return _ejecutor.Ejecutar(new EstrategiaActualizar(this, comando, actorId), ct);
    }

    private sealed class EstrategiaActualizar(
        ServicioConfigurarCapacidadesInstitucionales servicio,
        ActualizarCapacidadInstitucionalComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<CapacidadInstitucionalDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionActualizar;
        public string EntidadTabla => ServicioConfigurarCapacidadesInstitucionales.EntidadTabla;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            async (tx, ct) =>
            {
                var rolesYPermisos = await servicio._sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
                var politica = PoliticaAutorizacion.PermisoEfectivo(
                    PermisosSistema.ConfigurarCapacidades,
                    "No tiene permiso para configurar capacidades institucionales.");
                return politica.Evaluar(rolesYPermisos);
            };

        public async Task<Resultado<SalidaComando<CapacidadInstitucionalDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default)
        {
            var actual = await servicio._capacidades
                .ObtenerPorCodigo(transaccion, comando.CodigoCapacidad, ct)
                .ConfigureAwait(false);
            if (actual is null)
            {
                return Error.Funcional(
                    "E-INS-CAPACIDAD-DESCONOCIDA",
                    $"No existe una capacidad institucional con el código '{comando.CodigoCapacidad}'.");
            }

            var cambio = actual.CambiarConfiguracion(
                comando.NuevoEstado,
                comando.NuevaModalidad,
                comando.VigenteDesde,
                comando.VigenteHasta,
                comando.MotivoCambio,
                actorId,
                servicio._reloj.GetUtcNow());
            if (cambio.EsFallo)
            {
                return cambio.Error;
            }

            await servicio._capacidades.Actualizar(transaccion, cambio.Valor, ct).ConfigureAwait(false);
            var dto = Mapear(cambio.Valor);
            return new SalidaComando<CapacidadInstitucionalDto>(cambio.Valor.CapacidadInstitucionId.ToString("D"), dto);
        }
    }

    private static CapacidadInstitucionalDto Mapear(CapacidadInstitucional c) => new(
        c.CapacidadInstitucionId,
        c.Codigo,
        c.Nombre,
        c.Categoria,
        c.PuedeDeshabilitarse,
        c.PermiteModalidadExterna,
        c.Descripcion,
        c.Estado,
        c.Modalidad,
        c.PermiteOperacionEscritura,
        c.PermiteConsulta,
        c.VigenteDesde,
        c.VigenteHasta,
        c.MotivoCambio,
        c.ActualizadoEn);
}
