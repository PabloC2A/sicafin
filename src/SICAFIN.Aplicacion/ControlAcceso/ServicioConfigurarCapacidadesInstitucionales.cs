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

/// <summary>Proyección 100% libre de enums de dominio para el adaptador gRPC.</summary>
public sealed record CapacidadInstitucionalServicioDto(
    Guid CapacidadInstitucionId,
    string Codigo,
    string Nombre,
    string Categoria,
    bool PuedeDeshabilitarse,
    bool PermiteModalidadExterna,
    string Descripcion,
    string Estado,
    string Modalidad,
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

    /// <summary>Lista todas las capacidades institucionales en proyección desacoplada de dominio para gRPC.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<CapacidadInstitucionalServicioDto>>> ListarParaServicio(
        CancellationToken ct = default)
    {
        var res = await Listar(ct).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return RespuestaAplicacion.Desde<IReadOnlyList<CapacidadInstitucionalServicioDto>>(res.Error);
        }

        IReadOnlyList<CapacidadInstitucionalServicioDto> lista = [.. res.Valor.Select(MapearServicio)];
        return RespuestaAplicacion<IReadOnlyList<CapacidadInstitucionalServicioDto>>.CrearExito(lista);
    }

    /// <summary>Actualiza una capacidad institucional desde textos SQL/gRPC desacoplados de enums de dominio.</summary>
    public async Task<RespuestaAplicacion<CapacidadInstitucionalServicioDto>> ActualizarParaServicio(
        Guid comandoId,
        string codigoCapacidad,
        string nuevoEstado,
        string nuevaModalidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string? motivoCambio,
        CancellationToken ct = default)
    {
        if (!TryParsearEstado(nuevoEstado, out var estado))
        {
            return RespuestaAplicacion<CapacidadInstitucionalServicioDto>.CrearFallo(
                ErrorAplicacion.Funcional(
                    "E-INS-CAPACIDAD-ESTADO",
                    "El estado de capacidad indicado no es válido (ACTIVA, SOLO_CONSULTA o DESHABILITADA)."));
        }

        if (!TryParsearModalidad(nuevaModalidad, out var modalidad))
        {
            return RespuestaAplicacion<CapacidadInstitucionalServicioDto>.CrearFallo(
                ErrorAplicacion.Funcional(
                    "E-INS-CAPACIDAD-MODALIDAD",
                    "La modalidad de capacidad indicada no es válida (INTERNA o EXTERNA)."));
        }

        var res = await Actualizar(
            new ActualizarCapacidadInstitucionalComando(
                comandoId,
                codigoCapacidad,
                estado,
                modalidad,
                vigenteDesde,
                vigenteHasta,
                motivoCambio),
            ct).ConfigureAwait(false);

        return res.EsExito
            ? RespuestaAplicacion<CapacidadInstitucionalServicioDto>.CrearExito(MapearServicio(res.Valor))
            : RespuestaAplicacion.Desde<CapacidadInstitucionalServicioDto>(res.Error);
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

    private static CapacidadInstitucionalServicioDto MapearServicio(CapacidadInstitucionalDto d) => new(
        d.CapacidadInstitucionId,
        d.Codigo,
        d.Nombre,
        CategoriaATexto(d.Categoria),
        d.PuedeDeshabilitarse,
        d.PermiteModalidadExterna,
        d.Descripcion,
        EstadoATexto(d.Estado),
        ModalidadATexto(d.Modalidad),
        d.PermiteOperacionEscritura,
        d.PermiteConsulta,
        d.VigenteDesde,
        d.VigenteHasta,
        d.MotivoCambio,
        d.ActualizadoEn);

    private static bool TryParsearEstado(string? texto, out EstadoCapacidadInstitucional estado)
    {
        switch ((texto ?? string.Empty).Trim().ToUpperInvariant())
        {
            case "ACTIVA":
                estado = EstadoCapacidadInstitucional.Activa;
                return true;
            case "SOLO_CONSULTA":
                estado = EstadoCapacidadInstitucional.SoloConsulta;
                return true;
            case "DESHABILITADA":
                estado = EstadoCapacidadInstitucional.Deshabilitada;
                return true;
            default:
                estado = default;
                return false;
        }
    }

    private static bool TryParsearModalidad(string? texto, out ModalidadCapacidad modalidad)
    {
        switch ((texto ?? string.Empty).Trim().ToUpperInvariant())
        {
            case "INTERNA":
                modalidad = ModalidadCapacidad.Interna;
                return true;
            case "EXTERNA":
                modalidad = ModalidadCapacidad.Externa;
                return true;
            default:
                modalidad = default;
                return false;
        }
    }

    private static string CategoriaATexto(CategoriaCapacidad categoria) => categoria switch
    {
        CategoriaCapacidad.Nucleo => "NUCLEO",
        CategoriaCapacidad.Configurable => "CONFIGURABLE",
        CategoriaCapacidad.Transversal => "TRANSVERSAL",
        CategoriaCapacidad.Complementaria => "COMPLEMENTARIA",
        CategoriaCapacidad.Externa => "EXTERNA",
        _ => categoria.ToString().ToUpperInvariant(),
    };

    private static string EstadoATexto(EstadoCapacidadInstitucional estado) => estado switch
    {
        EstadoCapacidadInstitucional.Activa => "ACTIVA",
        EstadoCapacidadInstitucional.SoloConsulta => "SOLO_CONSULTA",
        EstadoCapacidadInstitucional.Deshabilitada => "DESHABILITADA",
        _ => estado.ToString().ToUpperInvariant(),
    };

    private static string ModalidadATexto(ModalidadCapacidad modalidad) => modalidad switch
    {
        ModalidadCapacidad.Interna => "INTERNA",
        ModalidadCapacidad.Externa => "EXTERNA",
        _ => modalidad.ToString().ToUpperInvariant(),
    };
}
