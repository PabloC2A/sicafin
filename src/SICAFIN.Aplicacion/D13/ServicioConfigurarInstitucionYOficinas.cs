using System.Data.Common;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.D13;

/// <summary>Datos de entrada libres de dominio para registrar la institución única (SCRUM-34).</summary>
public sealed record DatosInstitucionSolicitud(
    string Ruc,
    string Denominacion,
    string TipoEntidad,
    string ResolucionSeps,
    DateOnly FechaResolucion,
    string? CodigoCatastro,
    string? CodigoUafe,
    DateOnly? FechaUltimaActualizacionUafe,
    string EstadoJuridico,
    string EstadoRegularizacion,
    DateOnly FechaLimiteRegularizacion,
    bool SeguroDepositos,
    string Telefono,
    string CorreoElectronico,
    string ReglaSocioGarante,
    bool ExigeAprobacionAsiento = true,
    bool ExigeTestigoArqueo = true);

/// <summary>Datos de entrada libres de dominio para registrar la única oficina activa.</summary>
public sealed record DatosOficinaSolicitud(
    string ParroquiaId,
    string CodigoSeps,
    string Direccion,
    string? Referencia,
    bool ExhibeAutorizacion);

/// <summary>Datos de entrada libres de dominio para registrar o renovar el vínculo común.</summary>
public sealed record DatosVinculoComunSolicitud(
    string Tipo,
    string? EntidadReferencia,
    string DocumentoLegal,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null);

/// <summary>Comando inicial de configuración institucional, oficina única y vínculo común (CU-D13.3 CA-1).</summary>
public sealed record ConfigurarInstitucionComando(
    Guid ComandoId,
    DatosInstitucionSolicitud Institucion,
    DatosOficinaSolicitud Oficina,
    DatosVinculoComunSolicitud VinculoComun);

/// <summary>Comando para actualizar la dirección y datos operativos de la oficina (Flujo 1a CA-2).</summary>
public sealed record ActualizarOficinaComando(
    Guid ComandoId,
    Guid OficinaId,
    string Direccion,
    string? Referencia,
    string? ParroquiaId = null,
    bool? ExhibeAutorizacion = null);

/// <summary>Comando para cerrar el vínculo común vigente y registrar uno nuevo compatible (Flujo 1b CA-3).</summary>
public sealed record CambiarVinculoComunComando(
    Guid ComandoId,
    Guid InstitucionId,
    DateOnly FechaCierreAnterior,
    DatosVinculoComunSolicitud NuevoVinculo);

/// <summary>Proyección libre de dominio de <see cref="Institucion"/>.</summary>
public sealed record InstitucionDto(
    Guid InstitucionId,
    string Ruc,
    string Denominacion,
    string TipoEntidad,
    string ResolucionSeps,
    DateOnly FechaResolucion,
    string? CodigoCatastro,
    string? CodigoUafe,
    DateOnly? FechaUltimaActualizacionUafe,
    string EstadoJuridico,
    string EstadoRegularizacion,
    DateOnly FechaLimiteRegularizacion,
    bool SeguroDepositos,
    string Telefono,
    string CorreoElectronico,
    string ReglaSocioGarante,
    bool ExigeAprobacionAsiento,
    bool ExigeTestigoArqueo);

/// <summary>Proyección libre de dominio de <see cref="Oficina"/>.</summary>
public sealed record OficinaDto(
    Guid OficinaId,
    Guid InstitucionId,
    string ParroquiaId,
    string CodigoSeps,
    string Direccion,
    string? Referencia,
    bool ExhibeAutorizacion);

/// <summary>Proyección libre de dominio de <see cref="VinculoComun"/>.</summary>
public sealed record VinculoComunDto(
    Guid VinculoId,
    Guid InstitucionId,
    string Tipo,
    string? EntidadReferencia,
    string DocumentoLegal,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Resultado consolidado de configuración inicial de institución, oficina y vínculo.</summary>
public sealed record ConfiguracionCreadaDto(
    InstitucionDto Institucion,
    OficinaDto Oficina,
    VinculoComunDto VinculoComun);

/// <summary>Resultado del reemplazo histórico de vínculo común.</summary>
public sealed record CambioVinculoComunDto(
    VinculoComunDto VinculoCerrado,
    VinculoComunDto VinculoVigente);

/// <summary>Estado completo de la configuración institucional vigente y su historial de vínculos.</summary>
public sealed record ConfiguracionInstitucionalDto(
    bool Configurada,
    InstitucionDto? Institucion,
    OficinaDto? Oficina,
    VinculoComunDto? VinculoVigente,
    IReadOnlyList<VinculoComunDto> HistorialVinculos);

/// <summary>Respuesta libre de dominio para adaptadores de transporte de configuración institucional (ADR-034).</summary>
public sealed record RespuestaServicioInstitucion<T>(
    bool Exito,
    T? Datos,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>
/// Caso de uso <c>CU-D13.3 Configurar institución y oficinas</c> (<c>SD-D13.3</c>, <c>SCRUM-34</c>):
/// registra la única institución de la instalación, su única oficina (Art. 316 JPRF) y su vínculo
/// común compatible (SEPS-2025-0148 Arts. 4 y 5), bajo transacciones <c>BEGIN IMMEDIATE</c>.
/// </summary>
public sealed class ServicioConfigurarInstitucionYOficinas
{
    /// <summary>Permiso funcional requerido para configurar institución, oficina y vínculo común.</summary>
    public const string PermisoConfigurarInstitucion = "d13.configurar_institucion_y_oficinas";

    private const string OperacionConfigurar = "D13.ConfigurarInstitucion";
    private const string OperacionActualizarOficina = "D13.ActualizarOficina";
    private const string OperacionCambiarVinculo = "D13.CambiarVinculoComun";

    private const string TablaInstitucion = "reg_institucion";
    private const string TablaOficina = "reg_oficina";
    private const string TablaVinculo = "reg_vinculo_comun";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IInstitucionRepositorio _instituciones;
    private readonly IOficinaRepositorio _oficinas;
    private readonly IVinculoComunRepositorio _vinculos;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ISesion _sesion;
    private readonly ITraductorErrores _traductorErrores;

    /// <summary>Inicializa el servicio de configuración institucional y oficinas.</summary>
    public ServicioConfigurarInstitucionYOficinas(
        IUnidadDeTrabajo unidadDeTrabajo,
        IInstitucionRepositorio instituciones,
        IOficinaRepositorio oficinas,
        IVinculoComunRepositorio vinculos,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        ITraductorErrores traductorErrores)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(instituciones);
        ArgumentNullException.ThrowIfNull(oficinas);
        ArgumentNullException.ThrowIfNull(vinculos);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _unidadDeTrabajo = unidadDeTrabajo;
        _instituciones = instituciones;
        _oficinas = oficinas;
        _vinculos = vinculos;
        _sesiones = sesiones;
        _sesion = sesion;
        _traductorErrores = traductorErrores;
    }

    /// <summary>Ejecuta <see cref="ConfigurarInstitucion"/> devolviendo un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaServicioInstitucion<ConfiguracionCreadaDto>> ConfigurarInstitucionParaServicio(
        ConfigurarInstitucionComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await ConfigurarInstitucion(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="ActualizarOficina"/> devolviendo un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaServicioInstitucion<OficinaDto>> ActualizarOficinaParaServicio(
        ActualizarOficinaComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await ActualizarOficina(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="CambiarVinculoComun"/> devolviendo un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaServicioInstitucion<CambioVinculoComunDto>> CambiarVinculoComunParaServicio(
        CambiarVinculoComunComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await CambiarVinculoComun(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="ObtenerConfiguracionInstitucional"/> en un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaServicioInstitucion<ConfiguracionInstitucionalDto>> ObtenerConfiguracionInstitucionalParaServicio(
        CancellationToken ct = default) =>
        AplanarRespuesta(await ObtenerConfiguracionInstitucional(ct).ConfigureAwait(false));

    /// <summary>
    /// Registra la única caja, su única oficina y su vínculo común inicial
    /// (<c>ServicioConfigurarInstitucionYOficinas.configurarInstitucion</c>; CA-1, CA-4..CA-9).
    /// </summary>
    public async Task<Resultado<ConfiguracionCreadaDto>> ConfigurarInstitucion(
        ConfigurarInstitucionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } falloPrecondicion)
        {
            return falloPrecondicion.Error;
        }

        if (comando.Institucion is null || comando.Oficina is null || comando.VinculoComun is null)
        {
            return Error.Funcional(
                "E-REG-DATOS-INCOMPLETOS",
                "Debe proporcionar los datos de institución, oficina única y vínculo común.");
        }

        var institucionId = Guid.CreateVersion7();
        var creacion = ConstruirConfiguracionInicial(institucionId, comando);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var (institucion, oficina, vinculo) = creacion.Valor;
        var actorId = _sesion.UsuarioId!.Value;

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var previo = await tx.YaProcesado(comando.ComandoId, OperacionConfigurar, TablaInstitucion, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                var recuperado = existente.Como<ConfiguracionCreadaDto>();
                return string.Equals(recuperado.Institucion.Ruc, institucion.Ruc, StringComparison.Ordinal)
                    ? recuperado
                    : Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue utilizado para configurar otra institución.");
            }

            if (await _instituciones.ObtenerUnica(tx, ct).ConfigureAwait(false) is not null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    CodigosError.Reg001,
                    "Esta instalación ya tiene una caja registrada. Solo se permite una institución.");
            }

            if (!await _oficinas.ParroquiaExiste(tx, oficina.ParroquiaId, ct).ConfigureAwait(false))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-REG-PARROQUIA-INEXISTENTE",
                    "La parroquia indicada para la oficina no existe en el catálogo territorial.");
            }

            await _instituciones.Insertar(tx, institucion, ct).ConfigureAwait(false);
            await _oficinas.Insertar(tx, oficina, ct).ConfigureAwait(false);
            await _vinculos.Insertar(tx, vinculo, ct).ConfigureAwait(false);

            var dto = new ConfiguracionCreadaDto(
                MapearInstitucion(institucion),
                MapearOficina(oficina),
                MapearVinculo(vinculo));

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionConfigurar,
                TablaInstitucion,
                institucion.InstitucionId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Actualiza dirección, referencia y opcionalmente parroquia o exhibición de autorización de
    /// la única oficina (<c>ServicioConfigurarInstitucionYOficinas.actualizarOficina</c>; Flujo 1a CA-2).
    /// </summary>
    public async Task<Resultado<OficinaDto>> ActualizarOficina(
        ActualizarOficinaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } falloPrecondicion)
        {
            return falloPrecondicion.Error;
        }

        if (comando.OficinaId == Guid.Empty)
        {
            return Error.Funcional("E-REG-OFICINA-ID", "El identificador de la oficina es obligatorio.");
        }

        var actorId = _sesion.UsuarioId!.Value;
        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var previo = await tx.YaProcesado(comando.ComandoId, OperacionActualizarOficina, TablaOficina, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                var recuperado = existente.Como<OficinaDto>();
                return recuperado.OficinaId == comando.OficinaId
                    ? recuperado
                    : Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue utilizado para actualizar otra oficina.");
            }

            var oficina = await _oficinas.ObtenerPorId(tx, comando.OficinaId, ct).ConfigureAwait(false);
            if (oficina is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-REG-OFICINA-NO-ENCONTRADA", "La oficina indicada no existe.");
            }

            if (comando.ParroquiaId is { } nuevaParroquia
                && !string.IsNullOrWhiteSpace(nuevaParroquia)
                && !await _oficinas.ParroquiaExiste(tx, nuevaParroquia.Trim(), ct).ConfigureAwait(false))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-REG-PARROQUIA-INEXISTENTE",
                    "La parroquia indicada para la oficina no existe en el catálogo territorial.");
            }

            var actualizacion = oficina.ActualizarDireccion(
                comando.Direccion,
                comando.Referencia,
                comando.ParroquiaId,
                comando.ExhibeAutorizacion);
            if (actualizacion.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return actualizacion.Error;
            }

            await _oficinas.Actualizar(tx, oficina, ct).ConfigureAwait(false);
            var dto = MapearOficina(oficina);

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionActualizarOficina,
                TablaOficina,
                oficina.OficinaId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Cierra la vigencia del vínculo común anterior y registra uno nuevo compatible con el tipo
    /// de entidad de la institución (Flujo 1b CA-3, CA-4).
    /// </summary>
    public async Task<Resultado<CambioVinculoComunDto>> CambiarVinculoComun(
        CambiarVinculoComunComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } falloPrecondicion)
        {
            return falloPrecondicion.Error;
        }

        if (comando.InstitucionId == Guid.Empty)
        {
            return Error.Funcional("E-REG-INSTITUCION-ID", "El identificador de la institución es obligatorio.");
        }

        if (comando.FechaCierreAnterior == default)
        {
            return Error.Funcional("E-REG-VIGENCIA-INVALIDA", "La fecha de cierre del vínculo anterior es obligatoria.");
        }

        if (comando.NuevoVinculo is null)
        {
            return Error.Funcional("E-REG-DATOS-INCOMPLETOS", "Debe indicar los datos del nuevo vínculo común.");
        }

        var tipoNuevo = VinculoComun.ParsearTipo(comando.NuevoVinculo.Tipo);
        if (tipoNuevo.EsFallo)
        {
            return tipoNuevo.Error;
        }

        if (comando.NuevoVinculo.VigenteDesde < comando.FechaCierreAnterior)
        {
            return Error.Funcional(
                "E-REG-VIGENCIA-INVALIDA",
                "La vigencia del nuevo vínculo común no puede iniciar antes del cierre del vínculo anterior.");
        }

        var actorId = _sesion.UsuarioId!.Value;
        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var previo = await tx.YaProcesado(comando.ComandoId, OperacionCambiarVinculo, TablaVinculo, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                var recuperado = existente.Como<CambioVinculoComunDto>();
                return recuperado.VinculoVigente.InstitucionId == comando.InstitucionId
                    ? recuperado
                    : Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue utilizado para cambiar otro vínculo común.");
            }

            var institucion = await _instituciones.ObtenerUnica(tx, ct).ConfigureAwait(false);
            if (institucion is null || institucion.InstitucionId != comando.InstitucionId)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-REG-INSTITUCION-NO-ENCONTRADA", "La institución indicada no se encuentra registrada.");
            }

            var vigente = await _vinculos.ObtenerVigentePorInstitucion(tx, institucion.InstitucionId, ct).ConfigureAwait(false);
            if (vigente is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-REG-VINCULO-NO-VIGENTE", "No existe un vínculo común vigente para cerrar.");
            }

            var nuevoVinculo = VinculoComun.Crear(
                Guid.CreateVersion7(),
                institucion.InstitucionId,
                institucion.TipoEntidad,
                tipoNuevo.Valor,
                comando.NuevoVinculo.EntidadReferencia,
                comando.NuevoVinculo.DocumentoLegal,
                comando.NuevoVinculo.VigenteDesde,
                comando.NuevoVinculo.VigenteHasta);
            if (nuevoVinculo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return nuevoVinculo.Error;
            }

            var cierre = vigente.CerrarVigencia(comando.FechaCierreAnterior);
            if (cierre.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return cierre.Error;
            }

            await _vinculos.ActualizarVigencia(tx, vigente, ct).ConfigureAwait(false);
            await _vinculos.Insertar(tx, nuevoVinculo.Valor, ct).ConfigureAwait(false);

            var dto = new CambioVinculoComunDto(
                MapearVinculo(vigente),
                MapearVinculo(nuevoVinculo.Valor));

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionCambiarVinculo,
                TablaVinculo,
                nuevoVinculo.Valor.VinculoId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Consulta la configuración institucional vigente, oficina única e historial de vínculos.</summary>
    public async Task<Resultado<ConfiguracionInstitucionalDto>> ObtenerConfiguracionInstitucional(
        CancellationToken ct = default)
    {
        if (!_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada para consultar la configuración institucional.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var institucion = await _instituciones.ObtenerUnica(tx, ct).ConfigureAwait(false);
            if (institucion is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return new ConfiguracionInstitucionalDto(false, null, null, null, []);
            }

            var oficina = await _oficinas.ObtenerPorInstitucion(tx, institucion.InstitucionId, ct).ConfigureAwait(false);
            var historial = await _vinculos.ListarPorInstitucion(tx, institucion.InstitucionId, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            var historialDto = historial.Select(MapearVinculo).ToArray();
            var vigenteDto = historialDto.LastOrDefault(static v => v.VigenteHasta is null);

            return new ConfiguracionInstitucionalDto(
                true,
                MapearInstitucion(institucion),
                oficina is null ? null : MapearOficina(oficina),
                vigenteDto,
                historialDto);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    private Resultado ValidarComandoYSesion(Guid comandoId)
    {
        if (comandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        if (!_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada de administrador para configurar la institución.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado> VerificarAutorizacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var esAdministrador = rolesYPermisos.Roles.Contains(Rol.NombreAdministradorSistema, StringComparer.Ordinal);
        var tienePermiso = rolesYPermisos.Permisos.Contains(PermisoConfigurarInstitucion, StringComparer.Ordinal);
        var esSoloAuditor = !esAdministrador && rolesYPermisos.Roles.Contains(Rol.NombreAuditor, StringComparer.Ordinal);

        if (!esAdministrador && (!tienePermiso || esSoloAuditor))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un administrador autorizado puede configurar la institución y sus oficinas.");
        }

        return Resultado.Exito();
    }

    private static Resultado<(Institucion Institucion, Oficina Oficina, VinculoComun Vinculo)> ConstruirConfiguracionInicial(
        Guid institucionId,
        ConfigurarInstitucionComando comando)
    {
        var reqInst = comando.Institucion;
        var tipoEntidad = Institucion.ParsearTipoEntidad(reqInst.TipoEntidad);
        if (tipoEntidad.EsFallo)
        {
            return tipoEntidad.Error;
        }

        var estadoJuridico = Institucion.ParsearEstadoJuridico(reqInst.EstadoJuridico);
        if (estadoJuridico.EsFallo)
        {
            return estadoJuridico.Error;
        }

        var estadoRegularizacion = Institucion.ParsearEstadoRegularizacion(reqInst.EstadoRegularizacion);
        if (estadoRegularizacion.EsFallo)
        {
            return estadoRegularizacion.Error;
        }

        var reglaGarante = Institucion.ParsearReglaSocioGarante(reqInst.ReglaSocioGarante);
        if (reglaGarante.EsFallo)
        {
            return reglaGarante.Error;
        }

        var tipoVinculo = VinculoComun.ParsearTipo(comando.VinculoComun.Tipo);
        if (tipoVinculo.EsFallo)
        {
            return tipoVinculo.Error;
        }

        var institucion = Institucion.Crear(
            institucionId,
            reqInst.Ruc,
            reqInst.Denominacion,
            tipoEntidad.Valor,
            reqInst.ResolucionSeps,
            reqInst.FechaResolucion,
            reqInst.CodigoCatastro,
            reqInst.CodigoUafe,
            reqInst.FechaUltimaActualizacionUafe,
            estadoJuridico.Valor,
            estadoRegularizacion.Valor,
            reqInst.FechaLimiteRegularizacion,
            reqInst.SeguroDepositos,
            reqInst.Telefono,
            reqInst.CorreoElectronico,
            reglaGarante.Valor,
            reqInst.ExigeAprobacionAsiento,
            reqInst.ExigeTestigoArqueo);
        if (institucion.EsFallo)
        {
            return institucion.Error;
        }

        var reqOf = comando.Oficina;
        var oficina = Oficina.Crear(
            Guid.CreateVersion7(),
            institucionId,
            reqOf.ParroquiaId,
            reqOf.CodigoSeps,
            reqOf.Direccion,
            reqOf.Referencia,
            reqOf.ExhibeAutorizacion);
        if (oficina.EsFallo)
        {
            return oficina.Error;
        }

        var reqVin = comando.VinculoComun;
        var vinculo = VinculoComun.Crear(
            Guid.CreateVersion7(),
            institucionId,
            institucion.Valor.TipoEntidad,
            tipoVinculo.Valor,
            reqVin.EntidadReferencia,
            reqVin.DocumentoLegal,
            reqVin.VigenteDesde,
            reqVin.VigenteHasta);
        if (vinculo.EsFallo)
        {
            return vinculo.Error;
        }

        return (institucion.Valor, oficina.Valor, vinculo.Valor);
    }

    private static InstitucionDto MapearInstitucion(Institucion i) => new(
        i.InstitucionId,
        i.Ruc,
        i.Denominacion,
        i.TipoEntidadComoTexto(),
        i.ResolucionSeps,
        i.FechaResolucion,
        i.CodigoCatastro,
        i.CodigoUafe,
        i.FechaUltimaActualizacionUafe,
        i.EstadoJuridicoComoTexto(),
        i.EstadoRegularizacionComoTexto(),
        i.FechaLimiteRegularizacion,
        i.SeguroDepositos,
        i.Telefono,
        i.CorreoElectronico,
        i.ReglaSocioGaranteComoTexto(),
        i.ExigeAprobacionAsiento,
        i.ExigeTestigoArqueo);

    private static OficinaDto MapearOficina(Oficina o) => new(
        o.OficinaId,
        o.InstitucionId,
        o.ParroquiaId,
        o.CodigoSeps,
        o.Direccion,
        o.Referencia,
        o.ExhibeAutorizacion);

    private static VinculoComunDto MapearVinculo(VinculoComun v) => new(
        v.VinculoId,
        v.InstitucionId,
        v.TipoComoTexto(),
        v.EntidadReferencia,
        v.DocumentoLegal,
        v.VigenteDesde,
        v.VigenteHasta);

    private static RespuestaServicioInstitucion<T> AplanarRespuesta<T>(Resultado<T> resultado) =>
        resultado.EsExito
            ? new RespuestaServicioInstitucion<T>(true, resultado.Valor, null, null, false)
            : new RespuestaServicioInstitucion<T>(
                false,
                default,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
}
