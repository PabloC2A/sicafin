using System.Data.Common;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.D4;

/// <summary>Estado de autorización vivo del actor consultado dentro de la transacción actual.</summary>
public sealed record AutorizacionGobiernoDto(
    bool UsuarioActivo,
    bool EsSistema,
    bool EsSecretario,
    bool EsAuditor,
    bool TienePermisoRegistrarSesionYResoluciones);

/// <summary>Puerto de persistencia transaccional para órganos institucionales (<c>gob_organo</c>; <c>SCRUM-43 / CA-11</c>, <c>DEC-101</c>).</summary>
public interface IOrganoRepositorio
{
    /// <summary>Obtiene el órgano institucional por su identificador.</summary>
    Task<Organo?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid organoId,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo órgano institucional en <c>gob_organo</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Organo organo,
        CancellationToken ct = default);
}

/// <summary>Puerto de persistencia transaccional para sesiones y resoluciones de órganos (<c>SCRUM-43</c>).</summary>
public interface ISesionRepositorio
{
    /// <summary>Obtiene una sesión registrada en <c>gob_sesion</c>.</summary>
    Task<Sesion?> ObtenerSesionPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid sesionId,
        CancellationToken ct = default);

    /// <summary>Inserta una sesión nueva en <c>gob_sesion</c>.</summary>
    Task InsertarSesion(
        ITransaccionUnidadDeTrabajo transaccion,
        Sesion sesion,
        CancellationToken ct = default);

    /// <summary>Indica si el número de resolución ya fue utilizado en la sesión.</summary>
    Task<bool> ExisteNumeroResolucionEnSesion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid sesionId,
        string numero,
        CancellationToken ct = default);

    /// <summary>Inserta una resolución adoptada en <c>gob_resolucion_organo</c>.</summary>
    Task InsertarResolucion(
        ITransaccionUnidadDeTrabajo transaccion,
        ResolucionOrgano resolucion,
        CancellationToken ct = default);

    /// <summary>Verifica si la política de retención documental existe en <c>aud_politica_retencion</c>.</summary>
    Task<bool> PoliticaRetencionExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaRetencionId,
        CancellationToken ct = default);

    /// <summary>Consulta la fecha operativa abierta actual (<c>reg_fecha_operativa</c>).</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Consulta en base de datos si el actor sigue activo y autorizado para <c>CU-D4.3</c>.</summary>
    Task<AutorizacionGobiernoDto?> ObtenerAutorizacionActorEnFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid actorId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);
}

/// <summary>Puerto de persistencia para conceptos de cargo aprobados por resolución (<c>per_concepto_cargo</c>; <c>CA-5</c>).</summary>
public interface IConceptoCargoRepositorio
{
    /// <summary>Verifica si existe un concepto con el mismo código cuya vigencia se solape con el rango indicado.</summary>
    Task<bool> ExisteCodigoVigenteEnRango(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo concepto de cargo vinculado a la resolución.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        ConceptoCargo concepto,
        CancellationToken ct = default);

    /// <summary>Obtiene un concepto de cargo por su identificador.</summary>
    Task<ConceptoCargo?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid conceptoId,
        CancellationToken ct = default);
}

/// <summary>Puerto de persistencia para condonación de cargos al socio (<c>per_cargo_socio</c>; <c>CA-5</c>, <c>DEC-101</c>).</summary>
public interface ICargoSocioRepositorio
{
    /// <summary>Obtiene el cargo asignado a un socio por su identificador.</summary>
    Task<CargoSocio?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cargoSocioId,
        CancellationToken ct = default);

    /// <summary>Marca como condonado un cargo pendiente registrando <c>resolucion_condonacion_id</c> de forma atómica.</summary>
    Task<bool> MarcarCondonado(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cargoSocioId,
        Guid resolucionCondonacionId,
        CancellationToken ct = default);
}

/// <summary>Efecto monetario opcional asociado a la adopción de una resolución (<c>CA-5</c>).</summary>
public enum TipoEfectoMonetarioResolucion
{
    /// <summary>Resolución meramente declarativa o normativa sin movimiento directo sobre cargos.</summary>
    Ninguno = 0,

    /// <summary>Crea un nuevo concepto de cargo vinculado a la resolución (<c>CA-5</c>).</summary>
    CrearConceptoCargo = 1,

    /// <summary>Condona un cargo pendiente asignado a un socio registrando la resolución (<c>CA-5</c>, <c>ES-20</c>, <c>DEC-101</c>).</summary>
    CondonarCargoSocio = 2,
}

/// <summary>Comando de aplicación para registrar un órgano institucional antes de su primera sesión (<c>CA-11</c>, <c>DEC-101</c>).</summary>
public sealed record RegistrarOrganoComando(
    Guid ComandoId,
    string Tipo,
    bool EsUnipersonal,
    string ModalidadAsamblea);

/// <summary>Resultado persistido al registrar un órgano institucional (<c>CA-11</c>).</summary>
public sealed record OrganoRegistrado(
    Guid OrganoId,
    string Tipo,
    bool EsUnipersonal,
    string ModalidadAsamblea);

/// <summary>Comando de aplicación para registrar una sesión de órgano por conteos (<c>CA-1</c>, <c>CA-2</c>, <c>CA-6</c>, <c>DEC-102</c>).</summary>
public sealed record RegistrarSesionComando(
    Guid ComandoId,
    Guid OrganoId,
    string Clase,
    string Modalidad,
    DateTimeOffset InicioUtc,
    DateTimeOffset? FinUtc,
    int SociosHabilitados,
    int Presentes,
    int ConvocatoriaNumero);

/// <summary>
/// Datos de entrada del acta digital firmada que respalda una resolución (<c>CA-10</c>, <c>DEC-102</c>).
/// El secretario constata la habilitación previa de asistentes (SEPS-2025-0148 Art. 29) e incluye en el
/// archivo firmado el respaldo nominal correspondiente: listado firmado para sesión <c>PRESENCIAL</c>
/// (Art. 39 lit. c), confirmaciones por correo para sesión <c>VIRTUAL</c> (Art. 28 inc. 2) y delegaciones
/// escritas cuando apliquen (Art. 32). El servicio preserva el binario con huella SHA-256 sin parsear su contenido.
/// </summary>
public sealed record ActaResolucionEntrada(
    string NombreArchivo,
    string Clasificacion,
    ReadOnlyMemory<byte> Contenido,
    Guid PoliticaRetencionId,
    string? HuellaSha256Esperada = null,
    long? TamanoBytesDeclarado = null,
    DateOnly? ConservarHasta = null);

/// <summary>Datos de entrada del concepto de cargo a crear con una resolución (<c>CA-5</c>).</summary>
public sealed record DatosConceptoCargoEntrada(
    string Codigo,
    string TipoValor,
    long Valor,
    DateOnly? VigenteDesde = null,
    DateOnly? VigenteHasta = null);

/// <summary>Comando de aplicación para adoptar una resolución con acta firmada y efecto monetario opcional (<c>CA-1</c>, <c>CA-5</c>..<c>CA-10</c>).</summary>
public sealed record AdoptarResolucionComando(
    Guid ComandoId,
    Guid SesionId,
    string Numero,
    string Materia,
    string Texto,
    int VotosFavor,
    int VotosContra,
    int Abstenciones,
    bool VotoSecreto,
    ActaResolucionEntrada Acta,
    TipoEfectoMonetarioResolucion TipoEfecto = TipoEfectoMonetarioResolucion.Ninguno,
    DatosConceptoCargoEntrada? ConceptoCargo = null,
    Guid? CargoSocioId = null,
    bool VotoDirimentePresidente = false);

/// <summary>Resultado persistido al registrar una sesión de órgano (<c>gob_sesion</c>).</summary>
public sealed record SesionRegistrada(
    Guid SesionId,
    Guid OrganoId,
    string Clase,
    string Modalidad,
    DateTimeOffset InicioUtc,
    DateTimeOffset? FinUtc,
    int SociosHabilitados,
    int Presentes,
    bool Quorum,
    int ConvocatoriaNumero);

/// <summary>Resultado persistido al adoptar una resolución de órgano.</summary>
public sealed record ResolucionAdoptada(
    Guid ResolucionId,
    Guid SesionId,
    string Numero,
    string Materia,
    string Texto,
    int VotosFavor,
    int VotosContra,
    int Abstenciones,
    bool VotoSecreto,
    Guid ArchivoId,
    string HuellaActaSha256,
    long TamanoActaBytes,
    TipoEfectoMonetarioResolucion TipoEfecto,
    Guid? ConceptoCargoId,
    Guid? CargoSocioCondonadoId,
    DateOnly? ConceptoVigenteDesdeSolicitado,
    bool VotoDirimentePresidente);

/// <summary>Respuesta desacoplada de dominio para el adaptador gRPC al registrar órganos (<c>ADR-034</c>).</summary>
public sealed record RespuestaServicioOrgano(
    bool Exito,
    OrganoRegistrado? Organo,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>Respuesta desacoplada de dominio para el adaptador gRPC al registrar sesiones (<c>ADR-034</c>).</summary>
public sealed record RespuestaServicioSesion(
    bool Exito,
    SesionRegistrada? Sesion,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>Respuesta desacoplada de dominio para el adaptador gRPC al adoptar resoluciones (<c>ADR-034</c>).</summary>
public sealed record RespuestaServicioResolucion(
    bool Exito,
    ResolucionAdoptada? Resolucion,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>
/// Caso de uso <c>CU-D4.3 Registrar sesión y resoluciones</c> (<c>SCRUM-43</c>).
/// Coordina el registro inicial de órganos (Flujo 1a / <c>CA-11</c>), verificación de quórum
/// sobre conteos (<c>CA-2</c>, <c>CA-6</c>, <c>DEC-100</c>, <c>DEC-102</c>), idempotencia (<c>CA-3</c>),
/// bitácora encadenada (<c>CA-4</c>), efectos monetarios sobre cargos (<c>CA-5</c>, <c>DEC-101</c>),
/// votación y voto secreto (<c>CA-7</c>..<c>CA-9</c>) y archivado inmutable del acta firmada (<c>CA-10</c>).
/// </summary>
public sealed class ServicioRegistrarSesionYResoluciones
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D4.3</c>.</summary>
    public const string PermisoRegistrarSesionYResoluciones = "d4.registrar_sesion_y_resoluciones";

    private const string OperacionRegistrarOrgano = "REGISTRAR_ORGANO";
    private const string OperacionRegistrarSesion = "REGISTRAR_SESION";
    private const string OperacionAdoptarResolucion = "ADOPTAR_RESOLUCION";
    private const string TablaOrgano = "gob_organo";
    private const string TablaSesion = "gob_sesion";
    private const string TablaResolucion = "gob_resolucion_organo";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ISesion _sesion;
    private readonly IOrganoRepositorio _organos;
    private readonly ISesionRepositorio _sesiones;
    private readonly IConceptoCargoRepositorio _conceptos;
    private readonly ICargoSocioRepositorio _cargos;
    private readonly IArchivoDigitalRepositorio _archivos;
    private readonly IAlmacenArchivoDigital? _almacen;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio de aplicación de gobierno institucional (<c>D4</c>).</summary>
    public ServicioRegistrarSesionYResoluciones(
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        IOrganoRepositorio organos,
        ISesionRepositorio sesiones,
        IConceptoCargoRepositorio conceptos,
        ICargoSocioRepositorio cargos,
        IArchivoDigitalRepositorio archivos,
        IAlmacenArchivoDigital? almacen,
        ITraductorErrores traductorErrores,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(organos);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(conceptos);
        ArgumentNullException.ThrowIfNull(cargos);
        ArgumentNullException.ThrowIfNull(archivos);
        ArgumentNullException.ThrowIfNull(traductorErrores);
        ArgumentNullException.ThrowIfNull(reloj);

        _unidadDeTrabajo = unidadDeTrabajo;
        _sesion = sesion;
        _organos = organos;
        _sesiones = sesiones;
        _conceptos = conceptos;
        _cargos = cargos;
        _archivos = archivos;
        _almacen = almacen;
        _traductorErrores = traductorErrores;
        _reloj = reloj;
    }

    /// <summary>Ejecuta el registro de órgano devolviendo una respuesta libre de tipos de dominio.</summary>
    public async Task<RespuestaServicioOrgano> RegistrarOrganoParaServicio(
        RegistrarOrganoComando comando,
        CancellationToken ct = default)
    {
        var resultado = await RegistrarOrgano(comando, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaServicioOrgano(true, resultado.Valor, null, null, false)
            : new RespuestaServicioOrgano(
                false,
                null,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    /// <summary>Ejecuta el registro de sesión devolviendo una respuesta libre de tipos de dominio.</summary>
    public async Task<RespuestaServicioSesion> RegistrarSesionParaServicio(
        RegistrarSesionComando comando,
        CancellationToken ct = default)
    {
        var resultado = await RegistrarSesion(comando, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaServicioSesion(true, resultado.Valor, null, null, false)
            : new RespuestaServicioSesion(
                false,
                null,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    /// <summary>Ejecuta la adopción de resolución devolviendo una respuesta libre de tipos de dominio.</summary>
    public async Task<RespuestaServicioResolucion> AdoptarResolucionParaServicio(
        AdoptarResolucionComando comando,
        CancellationToken ct = default)
    {
        var resultado = await AdoptarResolucion(comando, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaServicioResolucion(true, resultado.Valor, null, null, false)
            : new RespuestaServicioResolucion(
                false,
                null,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    /// <summary>
    /// Registra un órgano institucional antes de su primera sesión (Flujo 1a / <c>CA-11</c>, <c>DEC-101</c>),
    /// con idempotencia estricta por <see cref="RegistrarOrganoComando.ComandoId"/> (<c>CA-3</c>).
    /// </summary>
    public async Task<Resultado<OrganoRegistrado>> RegistrarOrgano(
        RegistrarOrganoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        var tipo = Organo.ParsearTipo(comando.Tipo);
        if (tipo.EsFallo)
        {
            return tipo.Error;
        }

        var modalidadAsamblea = Organo.ParsearModalidadAsamblea(comando.ModalidadAsamblea);
        if (modalidadAsamblea.EsFallo)
        {
            return modalidadAsamblea.Error;
        }

        var organoNuevo = Organo.Crear(
            Guid.CreateVersion7(),
            tipo.Valor,
            comando.EsUnipersonal,
            modalidadAsamblea.Valor);
        if (organoNuevo.EsFallo)
        {
            return organoNuevo.Error;
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

            var permiso = await ValidarAutorizacionEnTransaccionAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }

            var previo = await tx.YaProcesado(comando.ComandoId, OperacionRegistrarOrgano, TablaOrgano, ct)
                .ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                var resultadoPrevio = existente.Como<OrganoRegistrado>();
                await tx.Deshacer(ct).ConfigureAwait(false);
                return OrganoCoincideConComando(resultadoPrevio, organoNuevo.Valor)
                    ? resultadoPrevio
                    : Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue utilizado con parámetros de órgano distintos.");
            }

            var entidad = organoNuevo.Valor;
            await _organos.Insertar(tx, entidad, ct).ConfigureAwait(false);

            var salida = new OrganoRegistrado(
                entidad.OrganoId,
                entidad.TipoComoTexto(),
                entidad.EsUnipersonal,
                entidad.ModalidadAsambleaComoTexto());

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionRegistrarOrgano,
                TablaOrgano,
                entidad.OrganoId.ToString("D"),
                salida,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Registra una sesión de órgano institucional por conteos (<c>DEC-102</c>) evaluando el quórum
    /// de convocatoria 1 o 2 (<c>DEC-100</c>, <c>CA-6</c>) y dejando constancia aun sin quórum
    /// (Flujo 2a / <c>CA-2</c>, <c>CA-7</c>).
    /// </summary>
    public async Task<Resultado<SesionRegistrada>> RegistrarSesion(
        RegistrarSesionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        var clase = Sesion.ParsearClase(comando.Clase);
        if (clase.EsFallo)
        {
            return clase.Error;
        }

        var modalidad = Sesion.ParsearModalidad(comando.Modalidad);
        if (modalidad.EsFallo)
        {
            return modalidad.Error;
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

            var permiso = await ValidarAutorizacionEnTransaccionAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }

            var previo = await tx.YaProcesado(comando.ComandoId, OperacionRegistrarSesion, TablaSesion, ct)
                .ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                var resultadoPrevio = existente.Como<SesionRegistrada>();
                await tx.Deshacer(ct).ConfigureAwait(false);
                return SesionCoincideConComando(resultadoPrevio, comando, clase.Valor, modalidad.Valor)
                    ? resultadoPrevio
                    : Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue utilizado con parámetros de sesión distintos.");
            }

            var organo = await _organos.ObtenerPorId(tx, comando.OrganoId, ct).ConfigureAwait(false);
            if (organo is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-GOB-ORGANO-NO-ENCONTRADO", "El órgano institucional indicado no existe.");
            }

            var sesionNueva = Sesion.Crear(
                Guid.CreateVersion7(),
                organo.OrganoId,
                organo.EsUnipersonal,
                clase.Valor,
                modalidad.Valor,
                comando.InicioUtc,
                comando.FinUtc,
                comando.SociosHabilitados,
                comando.Presentes,
                comando.ConvocatoriaNumero);

            if (sesionNueva.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return sesionNueva.Error;
            }

            var sesionEntidad = sesionNueva.Valor;
            await _sesiones.InsertarSesion(tx, sesionEntidad, ct).ConfigureAwait(false);

            var salida = new SesionRegistrada(
                sesionEntidad.SesionId,
                sesionEntidad.OrganoId,
                sesionEntidad.ClaseComoTexto(),
                sesionEntidad.ModalidadComoTexto(),
                sesionEntidad.InicioUtc,
                sesionEntidad.FinUtc,
                sesionEntidad.SociosHabilitados,
                sesionEntidad.Presentes,
                sesionEntidad.Quorum,
                sesionEntidad.ConvocatoriaNumero);

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionRegistrarSesion,
                TablaSesion,
                sesionEntidad.SesionId.ToString("D"),
                salida,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Adopta una resolución en una sesión con quórum válido, archiva su acta digital firmada (<c>CA-10</c>)
    /// y aplica de forma atómica el efecto monetario correspondiente (<c>CA-1</c>, <c>CA-5</c>, <c>DEC-101</c>).
    /// </summary>
    public async Task<Resultado<ResolucionAdoptada>> AdoptarResolucion(
        AdoptarResolucionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var prevalidacion = PrevalidarComandoResolucion(comando);
        if (prevalidacion.EsFallo)
        {
            return prevalidacion.Error;
        }

        var (actorId, clasificacionActa, materia, tipoValorConcepto) = prevalidacion.Valor;
        Guid? archivoGuardadoId = null;

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

            var autorizacion = await ValidarAutorizacionEnTransaccionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizacion.Error;
            }

            var fechaOperativa = autorizacion.Valor;
            var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
            var actaResultado = ArchivoDigital.RegistrarActa(
                Guid.CreateVersion7(),
                comando.Acta.NombreArchivo,
                clasificacionActa,
                comando.Acta.Contenido.Span,
                ahoraUtc,
                actorId,
                comando.Acta.PoliticaRetencionId,
                comando.Acta.ConservarHasta,
                comando.Acta.HuellaSha256Esperada,
                comando.Acta.TamanoBytesDeclarado);
            if (actaResultado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return actaResultado.Error;
            }

            var actaPreparada = actaResultado.Valor;
            var previo = await tx.YaProcesado(comando.ComandoId, OperacionAdoptarResolucion, TablaResolucion, ct)
                .ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                var resultadoPrevio = existente.Como<ResolucionAdoptada>();
                var idempotencia = await ValidarIdempotenciaResolucionAsync(
                    tx,
                    resultadoPrevio,
                    comando,
                    materia,
                    actaPreparada,
                    tipoValorConcepto,
                    ct).ConfigureAwait(false);
                await tx.Deshacer(ct).ConfigureAwait(false);
                return idempotencia;
            }

            if (_almacen is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Tecnico(
                    "E-CMP-ALMACEN-NO-CONFIGURADO",
                    "El almacén binario de archivos digitales no está configurado en el servicio.");
            }

            if (!await _sesiones.PoliticaRetencionExiste(tx, comando.Acta.PoliticaRetencionId, ct).ConfigureAwait(false))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-CMP-POLITICA-NO-ENCONTRADA",
                    "La política de retención documental indicada no existe.");
            }

            var sesion = await _sesiones.ObtenerSesionPorId(tx, comando.SesionId, ct).ConfigureAwait(false);
            if (sesion is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-GOB-SESION-NO-ENCONTRADA", "La sesión de órgano indicada no existe.");
            }

            var resolucionResultado = sesion.Adoptar(
                Guid.CreateVersion7(),
                comando.Numero,
                materia,
                comando.Texto,
                comando.VotosFavor,
                comando.VotosContra,
                comando.Abstenciones,
                comando.VotoSecreto,
                actaPreparada,
                comando.VotoDirimentePresidente);
            if (resolucionResultado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return resolucionResultado.Error;
            }

            var resolucion = resolucionResultado.Valor;
            if (await _sesiones.ExisteNumeroResolucionEnSesion(tx, sesion.SesionId, resolucion.Numero, ct)
                .ConfigureAwait(false))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-GOB-RESOLUCION-DUPLICADA",
                    "Ya existe una resolución registrada con ese número en la sesión indicada.");
            }

            ConceptoCargo? conceptoNuevo = null;
            Guid? cargoCondonadoId = null;

            if (comando.TipoEfecto == TipoEfectoMonetarioResolucion.CrearConceptoCargo)
            {
                var entradaConcepto = comando.ConceptoCargo!;
                var vigenteDesde = entradaConcepto.VigenteDesde ?? fechaOperativa;
                var conceptoResultado = ConceptoCargo.Crear(
                    Guid.CreateVersion7(),
                    entradaConcepto.Codigo,
                    tipoValorConcepto!.Value,
                    entradaConcepto.Valor,
                    vigenteDesde,
                    entradaConcepto.VigenteHasta,
                    fechaOperativa,
                    resolucion.ResolucionId);
                if (conceptoResultado.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return conceptoResultado.Error;
                }

                conceptoNuevo = conceptoResultado.Valor;
                if (await _conceptos.ExisteCodigoVigenteEnRango(
                        tx,
                        conceptoNuevo.Codigo,
                        conceptoNuevo.VigenteDesde,
                        conceptoNuevo.VigenteHasta,
                        ct).ConfigureAwait(false))
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(
                        "E-GOB-CONCEPTO-SOLAPADO",
                        "Ya existe un concepto de cargo vigente con ese código en el rango de fechas indicado.");
                }
            }
            else if (comando.TipoEfecto == TipoEfectoMonetarioResolucion.CondonarCargoSocio)
            {
                var cargo = await _cargos.ObtenerPorId(tx, comando.CargoSocioId!.Value, ct).ConfigureAwait(false);
                if (cargo is null)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional("E-GOB-CARGO-NO-ENCONTRADO", "El cargo al socio indicado no existe.");
                }

                var condonacion = cargo.Condonar(resolucion.ResolucionId);
                if (condonacion.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return condonacion.Error;
                }

                cargoCondonadoId = condonacion.Valor.CargoSocioId;
            }

            await _archivos.Insertar(tx, actaPreparada, ct).ConfigureAwait(false);
            await _almacen.Guardar(actaPreparada.ArchivoId, comando.Acta.Contenido, ct).ConfigureAwait(false);
            archivoGuardadoId = actaPreparada.ArchivoId;

            await _sesiones.InsertarResolucion(tx, resolucion, ct).ConfigureAwait(false);

            if (conceptoNuevo is not null)
            {
                await _conceptos.Insertar(tx, conceptoNuevo, ct).ConfigureAwait(false);
            }
            else if (cargoCondonadoId.HasValue)
            {
                var actualizado = await _cargos.MarcarCondonado(
                        tx,
                        cargoCondonadoId.Value,
                        resolucion.ResolucionId,
                        ct)
                    .ConfigureAwait(false);
                if (!actualizado)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    await LimpiarArchivoHuerfanoAsync(archivoGuardadoId).ConfigureAwait(false);
                    return Error.Funcional(
                        "E-GOB-CARGO-CONCURRENCIA",
                        "El cargo al socio cambió de estado concurrentemente y ya no admite condonación.");
                }
            }

            var salida = new ResolucionAdoptada(
                resolucion.ResolucionId,
                resolucion.SesionId,
                resolucion.Numero,
                resolucion.MateriaComoTexto(),
                resolucion.Texto,
                resolucion.VotosFavor,
                resolucion.VotosContra,
                resolucion.Abstenciones,
                resolucion.VotoSecreto,
                actaPreparada.ArchivoId,
                actaPreparada.Huella,
                actaPreparada.TamanoBytes,
                comando.TipoEfecto,
                conceptoNuevo?.ConceptoId,
                cargoCondonadoId,
                comando.ConceptoCargo?.VigenteDesde,
                resolucion.VotoDirimentePresidente);

            var confirmacion = await tx.Confirmar(
                comando.ComandoId,
                OperacionAdoptarResolucion,
                TablaResolucion,
                resolucion.ResolucionId.ToString("D"),
                salida,
                ct).ConfigureAwait(false);

            if (confirmacion.EsFallo
                || (confirmacion.EsExito && confirmacion.Valor.ArchivoId != actaPreparada.ArchivoId))
            {
                await LimpiarArchivoHuerfanoAsync(archivoGuardadoId).ConfigureAwait(false);
            }

            return confirmacion;
        }
        catch (DbException ex)
        {
            await LimpiarArchivoHuerfanoAsync(archivoGuardadoId).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        catch
        {
            await LimpiarArchivoHuerfanoAsync(archivoGuardadoId).ConfigureAwait(false);
            throw;
        }
    }

    private Resultado<(Guid ActorId, ClasificacionArchivo ClasificacionActa, MateriaResolucion Materia, TipoValorCargo? TipoValor)> PrevalidarComandoResolucion(
        AdoptarResolucionComando comando)
    {
        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        if (comando.SesionId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-SESION-ID", "El identificador de la sesión es obligatorio.");
        }

        if (!Enum.IsDefined(comando.TipoEfecto))
        {
            return Error.Funcional("E-GOB-EFECTO-INVALIDO", "El tipo de efecto monetario de la resolución no es válido.");
        }

        var materia = ResolucionOrgano.ParsearMateria(comando.Materia);
        if (materia.EsFallo)
        {
            return materia.Error;
        }

        if (comando.Acta is null)
        {
            return Error.Funcional("E-GOB-ACTA-REQUERIDA", "Toda resolución requiere un acta digital firmada.");
        }

        if (comando.Acta.PoliticaRetencionId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-POLITICA-RETENCION", "La política de retención documental es obligatoria.");
        }

        var nombreLimpio = comando.Acta.NombreArchivo?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(nombreLimpio)
            || nombreLimpio.Length > ArchivoDigital.LongitudMaximaNombre
            || ContieneCaracteresDeRutaInseguros(nombreLimpio))
        {
            return Error.Funcional(
                "E-CMP-NOMBRE-ARCHIVO",
                "El nombre del acta debe tener entre 1 y 200 caracteres y no incluir rutas ni separadores.");
        }

        var clasificacion = ArchivoDigital.ParsearClasificacion(comando.Acta.Clasificacion);
        if (clasificacion.EsFallo)
        {
            return clasificacion.Error;
        }

        if (clasificacion.Valor is not (ClasificacionArchivo.Publica or ClasificacionArchivo.Interna or ClasificacionArchivo.Confidencial))
        {
            return Error.Funcional(
                "E-CMP-CLASIFICACION",
                "La clasificación indicada no es válida para un acta de órgano de gobierno.");
        }

        if (comando.Acta.Contenido.IsEmpty)
        {
            return Error.Funcional("E-CMP-CONTENIDO-VACIO", "El acta firmada no puede estar vacía.");
        }

        if (comando.Acta.Contenido.Length > ArchivoDigital.TamanoMaximoActaBytes)
        {
            return Error.Funcional("E-CMP-TAMANO-EXCEDIDO", "El acta firmada excede el límite máximo permitido de 20 MiB.");
        }

        TipoValorCargo? tipoValor = null;
        switch (comando.TipoEfecto)
        {
            case TipoEfectoMonetarioResolucion.Ninguno:
                if (comando.ConceptoCargo is not null || (comando.CargoSocioId.HasValue && comando.CargoSocioId != Guid.Empty))
                {
                    return Error.Funcional(
                        "E-GOB-EFECTO-INCONSISTENTE",
                        "Una resolución sin efecto monetario no debe adjuntar concepto de cargo ni cargo a condonar.");
                }

                break;

            case TipoEfectoMonetarioResolucion.CrearConceptoCargo:
                if (comando.ConceptoCargo is null || (comando.CargoSocioId.HasValue && comando.CargoSocioId != Guid.Empty))
                {
                    return Error.Funcional(
                        "E-GOB-EFECTO-INCONSISTENTE",
                        "Debe indicar los datos del concepto de cargo a crear y omitir el cargo a condonar.");
                }

                var parsedTipoValor = ConceptoCargo.ParsearTipoValor(comando.ConceptoCargo.TipoValor);
                if (parsedTipoValor.EsFallo)
                {
                    return parsedTipoValor.Error;
                }

                tipoValor = parsedTipoValor.Valor;
                break;

            case TipoEfectoMonetarioResolucion.CondonarCargoSocio:
                if (comando.ConceptoCargo is not null || !comando.CargoSocioId.HasValue || comando.CargoSocioId == Guid.Empty)
                {
                    return Error.Funcional(
                        "E-GOB-EFECTO-INCONSISTENTE",
                        "Debe indicar el identificador válido del cargo al socio a condonar y omitir conceptos nuevos.");
                }

                break;
        }

        return (actor.Valor, clasificacion.Valor, materia.Valor, tipoValor);
    }

    private static bool ContieneCaracteresDeRutaInseguros(string nombre) =>
        nombre.Contains('/', StringComparison.Ordinal)
        || nombre.Contains('\\', StringComparison.Ordinal)
        || nombre.Contains("..", StringComparison.Ordinal)
        || nombre.Any(char.IsControl);

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para operar en Gobierno institucional.")
            : actorId;

    private async Task<Resultado<DateOnly>> ValidarAutorizacionEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var fechaOperativa = await _sesiones.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                "E-OP-FECHA-NO-ABIERTA",
                "No existe una fecha operativa abierta para registrar actuaciones de gobierno.");
        }

        var autorizacion = await _sesiones.ObtenerAutorizacionActorEnFecha(tx, actorId, fechaOperativa.Value, ct)
            .ConfigureAwait(false);
        if (autorizacion is null || !autorizacion.UsuarioActivo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para registrar sesiones o resoluciones.");
        }

        if (autorizacion.EsSistema)
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "La cuenta técnica de sistema no puede aprobar sesiones ni resoluciones de gobierno.");
        }

        if (autorizacion.EsAuditor)
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede registrar sesiones ni resoluciones.");
        }

        if (!autorizacion.EsSecretario || !autorizacion.TienePermisoRegistrarSesionYResoluciones)
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Solo un Secretario vigente con el permiso d4.registrar_sesion_y_resoluciones puede ejecutar esta acción.");
        }

        return fechaOperativa.Value;
    }

    private static bool OrganoCoincideConComando(OrganoRegistrado previo, Organo solicitado) =>
        string.Equals(previo.Tipo, solicitado.TipoComoTexto(), StringComparison.Ordinal)
        && previo.EsUnipersonal == solicitado.EsUnipersonal
        && string.Equals(previo.ModalidadAsamblea, solicitado.ModalidadAsambleaComoTexto(), StringComparison.Ordinal);

    private static bool SesionCoincideConComando(
        SesionRegistrada previa,
        RegistrarSesionComando comando,
        ClaseSesion clase,
        ModalidadSesion modalidad) =>
        previa.OrganoId == comando.OrganoId
        && string.Equals(previa.Clase, TextoClase(clase), StringComparison.Ordinal)
        && string.Equals(previa.Modalidad, TextoModalidad(modalidad), StringComparison.Ordinal)
        && previa.InicioUtc == comando.InicioUtc.ToUniversalTime()
        && previa.FinUtc == comando.FinUtc?.ToUniversalTime()
        && previa.SociosHabilitados == comando.SociosHabilitados
        && previa.Presentes == comando.Presentes
        && previa.ConvocatoriaNumero == comando.ConvocatoriaNumero;

    private async Task<Resultado<ResolucionAdoptada>> ValidarIdempotenciaResolucionAsync(
        ITransaccionUnidadDeTrabajo tx,
        ResolucionAdoptada previa,
        AdoptarResolucionComando comando,
        MateriaResolucion materia,
        ArchivoDigital actaActual,
        TipoValorCargo? tipoValorConcepto,
        CancellationToken ct)
    {
        var coincideBase = previa.SesionId == comando.SesionId
            && string.Equals(previa.Numero, comando.Numero.Trim(), StringComparison.Ordinal)
            && string.Equals(previa.Materia, TextoMateria(materia), StringComparison.Ordinal)
            && string.Equals(previa.Texto, comando.Texto.Trim(), StringComparison.Ordinal)
            && previa.VotosFavor == comando.VotosFavor
            && previa.VotosContra == comando.VotosContra
            && previa.Abstenciones == comando.Abstenciones
            && previa.VotoSecreto == comando.VotoSecreto
            && previa.VotoDirimentePresidente == comando.VotoDirimentePresidente
            && string.Equals(previa.HuellaActaSha256, actaActual.Huella, StringComparison.Ordinal)
            && previa.TamanoActaBytes == actaActual.TamanoBytes
            && previa.TipoEfecto == comando.TipoEfecto;

        if (!coincideBase)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con una resolución o acta distinta.");
        }

        if (comando.TipoEfecto == TipoEfectoMonetarioResolucion.CondonarCargoSocio
            && previa.CargoSocioCondonadoId != comando.CargoSocioId)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con un cargo al socio distinto.");
        }

        if (comando.TipoEfecto == TipoEfectoMonetarioResolucion.CrearConceptoCargo)
        {
            if (previa.ConceptoCargoId is not { } conceptoId)
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros de cargo distintos.");
            }

            var conceptoPrevio = await _conceptos.ObtenerPorId(tx, conceptoId, ct).ConfigureAwait(false);
            if (conceptoPrevio is null
                || !string.Equals(conceptoPrevio.Codigo, comando.ConceptoCargo!.Codigo.Trim().ToUpperInvariant(), StringComparison.Ordinal)
                || conceptoPrevio.TipoValor != tipoValorConcepto
                || conceptoPrevio.Valor != comando.ConceptoCargo.Valor
                || previa.ConceptoVigenteDesdeSolicitado != comando.ConceptoCargo.VigenteDesde
                || (comando.ConceptoCargo.VigenteDesde.HasValue
                    && conceptoPrevio.VigenteDesde != comando.ConceptoCargo.VigenteDesde.Value)
                || conceptoPrevio.VigenteHasta != comando.ConceptoCargo.VigenteHasta)
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con un concepto de cargo distinto.");
            }
        }

        var archivoPrevio = await _archivos.ObtenerPorId(tx, previa.ArchivoId, ct).ConfigureAwait(false);
        if (archivoPrevio is null)
        {
            return Error.Tecnico(
                "E-CMP-RESPALDO-NO-DISPONIBLE",
                "Los metadatos del acta digital archivada no se encuentran disponibles.");
        }

        if (!string.Equals(archivoPrevio.Nombre, actaActual.Nombre, StringComparison.Ordinal)
            || archivoPrevio.Clasificacion != actaActual.Clasificacion
            || archivoPrevio.PoliticaRetencionId != actaActual.PoliticaRetencionId
            || archivoPrevio.ConservarHasta != actaActual.ConservarHasta
            || archivoPrevio.TamanoBytes != actaActual.TamanoBytes
            || !string.Equals(archivoPrevio.Huella, actaActual.Huella, StringComparison.Ordinal)
            || archivoPrevio.TipoDocumental != actaActual.TipoDocumental)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con metadatos de acta digital distintos.");
        }

        return previa;
    }

    private async Task LimpiarArchivoHuerfanoAsync(Guid? archivoId)
    {
        if (archivoId is not { } id || _almacen is null)
        {
            return;
        }

        try
        {
            await _almacen.EliminarSiExiste(id, CancellationToken.None).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // No ocultar el error previo de persistencia o transacción si falla la limpieza en disco.
        }
    }

    private static string TextoClase(ClaseSesion clase) => clase switch
    {
        ClaseSesion.Ordinaria => "ORDINARIA",
        ClaseSesion.Extraordinaria => "EXTRAORDINARIA",
        ClaseSesion.Informativa => "INFORMATIVA",
        _ => throw new InvalidOperationException("Clase de sesión no soportada."),
    };

    private static string TextoModalidad(ModalidadSesion modalidad) => modalidad switch
    {
        ModalidadSesion.Presencial => "PRESENCIAL",
        ModalidadSesion.Virtual => "VIRTUAL",
        _ => throw new InvalidOperationException("Modalidad de sesión no soportada."),
    };

    private static string TextoMateria(MateriaResolucion materia) => materia switch
    {
        MateriaResolucion.AprobacionEeff => "APROBACION_EEFF",
        MateriaResolucion.Credito => "CREDITO",
        MateriaResolucion.Tasas => "TASAS",
        MateriaResolucion.Excedentes => "EXCEDENTES",
        MateriaResolucion.Auditor => "AUDITOR",
        MateriaResolucion.Exclusion => "EXCLUSION",
        MateriaResolucion.Eleccion => "ELECCION",
        MateriaResolucion.Reglamento => "REGLAMENTO",
        MateriaResolucion.Otra => "OTRA",
        _ => throw new InvalidOperationException("Materia de resolución no soportada."),
    };
}
