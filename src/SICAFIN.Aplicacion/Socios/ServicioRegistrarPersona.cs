using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Identidad;


namespace SICAFIN.Aplicacion.Socios;

/// <summary>Datos de entrada para una dirección asociada a la persona (<c>per_persona_direccion</c>).</summary>
public sealed record DatosDireccionPersona(
    string ParroquiaId,
    string Tipo,
    string Direccion,
    string? Referencia,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null);

/// <summary>Datos de entrada para un medio de contacto (<c>per_persona_contacto</c>). Si <paramref name="ContactoId"/> tiene valor, corrige el contacto existente; si es <c>null</c>, asigna uno nuevo.</summary>
public sealed record DatosContactoPersona(
    string Tipo,
    string Valor,
    bool Principal,
    Guid? ContactoId = null);

/// <summary>Datos de entrada para una relación de vinculación (<c>per_persona_relacion</c>).</summary>
public sealed record DatosRelacionPersona(
    Guid PersonaDestinoId,
    Guid TipoRelacionId,
    int? Grado,
    long? PorcentajeMillonesimas,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null);

/// <summary>Consentimiento inicial opcional recopilado en el alta de la persona.</summary>
public sealed record DatosConsentimientoInicial(
    string Finalidad,
    DatosArchivoRespaldo? Respaldo);

/// <summary>Comando transaccional para registrar una persona única con dirección, contactos, relaciones y consentimiento.</summary>
public sealed record RegistrarPersonaComando(
    Guid ComandoId,
    string TipoPersona,
    string TipoIdentificacion,
    string Identificacion,
    string Nombres,
    string? Apellidos,
    string? RazonSocial,
    DateOnly FechaNacimiento,
    string Genero,
    string EstadoCivil,
    string Nacionalidad,
    string PaisNacimiento,
    string NivelInstruccion,
    string ActividadSujeto,
    string ActividadEconomica,
    long IngresoMensualCentavos,
    string? OrigenFondos,
    string? RucPersonaNatural,
    bool EnRegistroEmprendimiento,
    bool? EsPep,
    IReadOnlyList<DatosDireccionPersona> Direcciones,
    IReadOnlyList<DatosContactoPersona> Contactos,
    IReadOnlyList<DatosRelacionPersona> Relaciones,
    DatosConsentimientoInicial? ConsentimientoInicial = null);

/// <summary>Comando idempotente para agregar contactos a una persona existente (Flujo 2a).</summary>
public sealed record ActualizarContactosPersonaComando(
    Guid ComandoId,
    Guid PersonaId,
    IReadOnlyList<DatosContactoPersona> Contactos);

/// <summary>Proyección DTO de una dirección de persona.</summary>
public sealed record DireccionPersonaDto(
    Guid DireccionId,
    string ParroquiaId,
    string Tipo,
    string Direccion,
    string? Referencia,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Proyección DTO de un contacto de persona.</summary>
public sealed record ContactoPersonaDto(
    Guid ContactoId,
    string Tipo,
    string Valor,
    bool Principal);

/// <summary>Proyección DTO de una relación de vinculación.</summary>
public sealed record RelacionPersonaDto(
    Guid RelacionId,
    Guid PersonaOrigenId,
    Guid PersonaDestinoId,
    Guid TipoRelacionId,
    int? Grado,
    long? PorcentajeMillonesimas,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Proyección DTO completa de la persona registrada.</summary>
public sealed record PersonaRegistradaDto(
    Guid PersonaId,
    string TipoPersona,
    string TipoIdentificacion,
    string Identificacion,
    string Nombres,
    string? Apellidos,
    string? RazonSocial,
    DateOnly FechaNacimiento,
    string Genero,
    string EstadoCivil,
    string Nacionalidad,
    string PaisNacimiento,
    string NivelInstruccion,
    string ActividadSujeto,
    string ActividadEconomica,
    long IngresoMensualCentavos,
    string? OrigenFondos,
    string? RucPersonaNatural,
    bool EnRegistroEmprendimiento,
    bool? EsPep,
    DateTimeOffset RegistradoEnUtc,
    IReadOnlyList<DireccionPersonaDto> Direcciones,
    IReadOnlyList<ContactoPersonaDto> Contactos,
    IReadOnlyList<RelacionPersonaDto> Relaciones,
    Guid? SocioId = null,
    string? NumeroSocio = null,
    string? EstadoSocio = null);

/// <summary>Resultado combinado de registrar una persona y su consentimiento inicial opcional.</summary>
public sealed record ResultadoRegistroPersonaDto(
    PersonaRegistradaDto Persona,
    ConsentimientoRegistrado? ConsentimientoInicial);

/// <summary>Resultado de buscar una persona por identificación (<c>buscarPersona</c>).</summary>
public sealed record ResultadoBusquedaPersonaDto(
    bool Encontrada,
    PersonaRegistradaDto? Persona,
    IReadOnlyList<ConsentimientoConsultado> Consentimientos);

/// <summary>Respuesta libre de tipos de dominio para el endpoint gRPC de registro de persona.</summary>
public sealed record RespuestaRegistrarPersona(
    bool Exito,
    ResultadoRegistroPersonaDto? Resultado,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>Respuesta libre de tipos de dominio para búsqueda por identificación.</summary>
public sealed record RespuestaBuscarPersona(
    bool Exito,
    ResultadoBusquedaPersonaDto? Resultado,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>Respuesta libre de tipos de dominio para actualización de contactos.</summary>
public sealed record RespuestaActualizarContactosPersona(
    bool Exito,
    Guid PersonaId,
    IReadOnlyList<ContactoPersonaDto> Contactos,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>
/// Caso de uso Registrar persona:
/// busca por identificación, valida cédula/RUC, registra una sola vez a la persona con direcciones,
/// contactos, relaciones y consentimiento inicial opcional dentro de una transacción <c>BEGIN IMMEDIATE</c>.
/// </summary>
public sealed partial class ServicioRegistrarPersona
{
    /// <summary>Permiso funcional requerido para buscar y registrar personas.</summary>
    public const string PermisoRegistrarPersona = "d3.registrar_persona";

    private const string RolSecretario = "SECRETARIO";
    private const string OperacionRegistrarPersona = "D3.RegistrarPersona";
    private const string OperacionActualizarContactos = "D3.ActualizarContactosPersona";
    private const string TablaPersona = "per_persona";
    private const string TablaContacto = "per_persona_contacto";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IPersonaRepositorio _personas;
    private readonly IArchivoDigitalRepositorio _archivos;
    private readonly IConsentimientoDatosRepositorio _consentimientos;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ISesion _sesion;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;
    private readonly IAlmacenArchivoDigital? _almacen;
    private readonly ISocioRepositorio? _socios;
    private readonly IPadronSociosRepositorio? _padronSocios;

    /// <summary>Inicializa el servicio transaccional de registro único de personas.</summary>
    public ServicioRegistrarPersona(
        IUnidadDeTrabajo unidadDeTrabajo,
        IPersonaRepositorio personas,
        IArchivoDigitalRepositorio archivos,
        IConsentimientoDatosRepositorio consentimientos,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        ITraductorErrores traductorErrores,
        TimeProvider reloj,
        IAlmacenArchivoDigital? almacen = null,
        ISocioRepositorio? socios = null,
        IPadronSociosRepositorio? padronSocios = null)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(personas);
        ArgumentNullException.ThrowIfNull(archivos);
        ArgumentNullException.ThrowIfNull(consentimientos);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(traductorErrores);
        ArgumentNullException.ThrowIfNull(reloj);

        _unidadDeTrabajo = unidadDeTrabajo;
        _personas = personas;
        _archivos = archivos;
        _consentimientos = consentimientos;
        _sesiones = sesiones;
        _sesion = sesion;
        _traductorErrores = traductorErrores;
        _reloj = reloj;
        _almacen = almacen;
        _socios = socios;
        _padronSocios = padronSocios;
    }

    /// <summary>Ejecuta <see cref="BuscarPersona"/> devolviendo DTO desacoplado de dominio.</summary>
    public async Task<RespuestaBuscarPersona> BuscarPersonaParaServicio(
        string identificacion,
        string? tipoIdentificacion = null,
        CancellationToken ct = default)
    {
        var resultado = await BuscarPersona(identificacion, tipoIdentificacion, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaBuscarPersona(true, resultado.Valor, null, null, false)
            : new RespuestaBuscarPersona(
                false,
                null,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    /// <summary>Ejecuta <see cref="RegistrarPersona"/> devolviendo DTO desacoplado de dominio.</summary>
    public async Task<RespuestaRegistrarPersona> RegistrarPersonaParaServicio(
        RegistrarPersonaComando comando,
        CancellationToken ct = default)
    {
        var resultado = await RegistrarPersona(comando, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaRegistrarPersona(true, resultado.Valor, null, null, false)
            : new RespuestaRegistrarPersona(
                false,
                null,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    /// <summary>Ejecuta <see cref="ActualizarContactosPersona"/> devolviendo DTO desacoplado de dominio.</summary>
    public async Task<RespuestaActualizarContactosPersona> ActualizarContactosPersonaParaServicio(
        ActualizarContactosPersonaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var resultado = await ActualizarContactosPersona(comando, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaActualizarContactosPersona(true, comando.PersonaId, resultado.Valor, null, null, false)
            : new RespuestaActualizarContactosPersona(
                false,
                comando.PersonaId,
                [],
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    /// <summary>
    /// Busca una persona existente por su identificación para editar sus contactos (<c>buscarPersona</c>).
    /// </summary>
    public async Task<Resultado<ResultadoBusquedaPersonaDto>> BuscarPersona(
        string identificacion,
        string? tipoIdentificacion = null,
        CancellationToken ct = default)
    {
        var sesionActiva = ValidarSesionActiva();
        if (sesionActiva.EsFallo)
        {
            return sesionActiva.Error;
        }

        if (string.IsNullOrWhiteSpace(identificacion))
        {
            return Error.Funcional("E-PER-IDENTIFICACION-INVALIDA", "Cédula inválida — verifique el número");
        }

        var idNormalizada = identificacion.Trim();
        if (!string.IsNullOrWhiteSpace(tipoIdentificacion))
        {
            var idValida = Persona.ValidarIdentificacion(tipoIdentificacion, idNormalizada);
            if (idValida.EsFallo)
            {
                return idValida.Error;
            }

            idNormalizada = idValida.Valor;
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var permiso = await ValidarPermisoBusquedaEnTransaccionAsync(tx, sesionActiva.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }

            var persona = await _personas.ObtenerPorIdentificacion(tx, idNormalizada, ct).ConfigureAwait(false);
            if (persona is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return new ResultadoBusquedaPersonaDto(false, null, []);
            }

            var consentimientos = await EnriquecerConsentimientosAsync(tx, persona, ct).ConfigureAwait(false);
            var socio = _socios is not null
                ? await _socios.ObtenerPorPersonaId(tx, persona.PersonaId, ct).ConfigureAwait(false)
                : null;
            await tx.Deshacer(ct).ConfigureAwait(false);

            return new ResultadoBusquedaPersonaDto(true, MapearPersona(persona, socio), consentimientos);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Registra una persona una sola vez con dirección vigente, contactos, relaciones y consentimiento inicial opcional
    /// (<c>registrarPersona</c>).
    /// </summary>
    public async Task<Resultado<ResultadoRegistroPersonaDto>> RegistrarPersona(
        RegistrarPersonaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        var sesionActiva = ValidarSesionActiva();
        if (sesionActiva.EsFallo)
        {
            return sesionActiva.Error;
        }

        var validacionColecciones = ValidarColeccionesEntrada(comando);
        if (validacionColecciones.EsFallo)
        {
            return validacionColecciones.Error;
        }

        var huellaSolicitud = CalcularHuellaRegistro(comando);
        Guid? archivoGuardadoId = null;

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var permiso = await ValidarPermisoEnTransaccionAsync(tx, sesionActiva.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }

            var previo = await tx.YaProcesado(comando.ComandoId, OperacionRegistrarPersona, TablaPersona, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ResolverIdempotenciaRegistro(existente, huellaSolicitud);
            }

            var ahoraUtc = _reloj.GetUtcNow();
            var creacion = Persona.Crear(
                Guid.CreateVersion7(),
                comando.TipoPersona,
                comando.TipoIdentificacion,
                comando.Identificacion,
                comando.Nombres,
                comando.Apellidos,
                comando.RazonSocial,
                comando.FechaNacimiento,
                comando.Genero,
                comando.EstadoCivil,
                comando.Nacionalidad,
                comando.PaisNacimiento,
                comando.NivelInstruccion,
                comando.ActividadSujeto,
                comando.ActividadEconomica,
                Dinero.DeCentavos(comando.IngresoMensualCentavos),
                comando.OrigenFondos,
                comando.RucPersonaNatural,
                comando.EnRegistroEmprendimiento,
                comando.EsPep,
                ahoraUtc);
            if (creacion.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return creacion.Error;
            }

            var persona = creacion.Valor;
            if (await _personas.ObtenerPorIdentificacion(tx, persona.Identificacion, ct).ConfigureAwait(false) is not null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-PER-IDENTIFICACION-DUPLICADA",
                    "Cédula ya registrada — verificar con el socio existente");
            }

            var detalle = await PoblarDetallePersonaAsync(tx, persona, comando, ct).ConfigureAwait(false);
            if (detalle.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return detalle.Error;
            }

            var fechaAlta = FechaInstitucional.DesdeUtc(ahoraUtc);
            if (!persona.Direcciones.Any(d => d.EstaVigenteEn(fechaAlta)))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-PER-DIRECCION-VIGENTE-REQUERIDA",
                    "Debe registrar al menos una dirección vigente a la fecha de alta.");
            }

            var respaldoPreparado = PrepararConsentimientoInicial(comando.ConsentimientoInicial, ahoraUtc, sesionActiva.Valor);
            if (respaldoPreparado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return respaldoPreparado.Error;
            }

            ConsentimientoDatos? consentimientoDominio = null;
            if (respaldoPreparado.Valor is { } consPrep)
            {
                var otorgamiento = persona.OtorgarConsentimiento(
                    Guid.CreateVersion7(),
                    consPrep.Finalidad,
                    ahoraUtc,
                    consPrep.Archivo.ArchivoId);
                if (otorgamiento.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return otorgamiento.Error;
                }

                consentimientoDominio = otorgamiento.Valor;
            }

            await _personas.Insertar(tx, persona, ct).ConfigureAwait(false);

            ConsentimientoRegistrado? consentimientoDto = null;
            if (respaldoPreparado.Valor is { } prepPersistir && consentimientoDominio is not null)
            {
                await _archivos.Insertar(tx, prepPersistir.Archivo, ct).ConfigureAwait(false);
                if (prepPersistir.Contenido is { } bytes)
                {
                    if (_almacen is null)
                    {
                        await tx.Deshacer(ct).ConfigureAwait(false);
                        return Error.Tecnico(
                            "E-CMP-ALMACEN-NO-CONFIGURADO",
                            "El almacén binario de archivos digitales no está configurado en el servicio.");
                    }

                    await _almacen.Guardar(prepPersistir.Archivo.ArchivoId, bytes, ct).ConfigureAwait(false);
                    archivoGuardadoId = prepPersistir.Archivo.ArchivoId;
                }

                await _consentimientos.Insertar(tx, consentimientoDominio, ct).ConfigureAwait(false);
                consentimientoDto = new ConsentimientoRegistrado(
                    consentimientoDominio.ConsentimientoId,
                    consentimientoDominio.PersonaId,
                    consentimientoDominio.Finalidad,
                    consentimientoDominio.Otorgado,
                    consentimientoDominio.FechaUtc,
                    consentimientoDominio.ArchivoId);
            }

            var salida = new ResultadoRegistroPersonaDto(MapearPersona(persona), consentimientoDto);
            var confirmacion = await tx.Confirmar(
                comando.ComandoId,
                OperacionRegistrarPersona,
                TablaPersona,
                persona.PersonaId.ToString("D"),
                new RegistroIdempotenciaPersona(huellaSolicitud, salida),
                ct).ConfigureAwait(false);

            if (confirmacion.EsFallo && archivoGuardadoId is { } idHuerfano && _almacen is not null)
            {
                await _almacen.EliminarSiExiste(idHuerfano, CancellationToken.None).ConfigureAwait(false);
            }

            return confirmacion.EsFallo ? confirmacion.Error : salida;
        }
        catch (DbException ex)
        {
            if (archivoGuardadoId is { } idHuerfano && _almacen is not null)
            {
                await _almacen.EliminarSiExiste(idHuerfano, CancellationToken.None).ConfigureAwait(false);
            }

            return _traductorErrores.Traducir(ex);
        }
        catch
        {
            if (archivoGuardadoId is { } idHuerfano && _almacen is not null)
            {
                await _almacen.EliminarSiExiste(idHuerfano, CancellationToken.None).ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>
    /// Corrige contactos existentes y/o agrega nuevos contactos a una persona ya registrada (Flujo 2a).
    /// </summary>
    public async Task<Resultado<IReadOnlyList<ContactoPersonaDto>>> ActualizarContactosPersona(
        ActualizarContactosPersonaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        if (comando.PersonaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-PERSONA-REQUERIDA", "El identificador de la persona es obligatorio.");
        }

        var sesionActiva = ValidarSesionActiva();
        if (sesionActiva.EsFallo)
        {
            return sesionActiva.Error;
        }

        if (comando.Contactos is null || comando.Contactos.Count == 0 || comando.Contactos.Any(static c => c is null))
        {
            return Error.Funcional("E-PER-CONTACTO-REQUERIDO", "Debe suministrar al menos un contacto válido para actualizar.");
        }

        if (comando.Contactos.Any(static c => c.ContactoId == Guid.Empty))
        {
            return Error.Funcional("E-PER-CONTACTO-INVALIDO", "El identificador del contacto a actualizar no puede ser vacío.");
        }

        var huellaSolicitud = CalcularHuellaContactos(comando);

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var permiso = await ValidarPermisoEnTransaccionAsync(tx, sesionActiva.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }

            var previo = await tx.YaProcesado(comando.ComandoId, OperacionActualizarContactos, TablaContacto, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ResolverIdempotenciaContactos(existente, huellaSolicitud);
            }

            var persona = await _personas.ObtenerPorId(tx, comando.PersonaId, ct).ConfigureAwait(false);
            if (persona is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-PER-NO-ENCONTRADA", "La persona indicada no existe en el registro institucional.");
            }

            var nuevosContactos = new List<ContactoPersona>();
            var contactosActualizados = new List<ContactoPersona>();
            var contactosProcesados = new List<ContactoPersona>(comando.Contactos.Count);
            var idsEnLote = new HashSet<Guid>();

            foreach (var entrada in comando.Contactos)
            {
                Resultado<ContactoPersona> resultadoContacto;
                if (entrada.ContactoId is { } contactoId)
                {
                    if (!idsEnLote.Add(contactoId))
                    {
                        await tx.Deshacer(ct).ConfigureAwait(false);
                        return Error.Funcional(
                            "E-PER-CONTACTO-DUPLICADO",
                            "No se puede corregir el mismo identificador de contacto dos veces en la misma solicitud.");
                    }

                    resultadoContacto = persona.ActualizarContacto(contactoId, entrada.Tipo, entrada.Valor, entrada.Principal);
                    if (resultadoContacto.EsFallo)
                    {
                        await tx.Deshacer(ct).ConfigureAwait(false);
                        return resultadoContacto.Error;
                    }

                    contactosActualizados.Add(resultadoContacto.Valor);
                }
                else
                {
                    resultadoContacto = persona.AgregarContacto(Guid.CreateVersion7(), entrada.Tipo, entrada.Valor, entrada.Principal);
                    if (resultadoContacto.EsFallo)
                    {
                        await tx.Deshacer(ct).ConfigureAwait(false);
                        return resultadoContacto.Error;
                    }

                    nuevosContactos.Add(resultadoContacto.Valor);
                }

                contactosProcesados.Add(resultadoContacto.Valor);
            }

            if (contactosActualizados.Count > 0)
            {
                await _personas.ActualizarContactos(tx, contactosActualizados, ct).ConfigureAwait(false);
            }

            if (nuevosContactos.Count > 0)
            {
                await _personas.InsertarContactos(tx, nuevosContactos, ct).ConfigureAwait(false);
            }

            var salida = contactosProcesados.Select(MapearContacto).ToArray();
            var confirmacion = await tx.Confirmar(
                comando.ComandoId,
                OperacionActualizarContactos,
                TablaContacto,
                persona.PersonaId.ToString("D"),
                new RegistroIdempotenciaContactos(huellaSolicitud, salida),
                ct).ConfigureAwait(false);

            return confirmacion.EsFallo
                ? confirmacion.Error
                : Resultado<IReadOnlyList<ContactoPersonaDto>>.Exito(salida);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    private async Task<Resultado> PoblarDetallePersonaAsync(
        ITransaccionUnidadDeTrabajo tx,
        Persona persona,
        RegistrarPersonaComando comando,
        CancellationToken ct)
    {
        foreach (var dir in comando.Direcciones)
        {
            var parroquiaNorm = dir.ParroquiaId?.Trim() ?? string.Empty;
            if (!await _personas.ParroquiaExiste(tx, parroquiaNorm, ct).ConfigureAwait(false))
            {
                return Error.Funcional("E-PER-PARROQUIA-NO-EXISTE", "La parroquia seleccionada no existe en el catálogo territorial.");
            }

            var dirRes = persona.AgregarDireccion(
                Guid.CreateVersion7(),
                parroquiaNorm,
                dir.Tipo,
                dir.Direccion,
                dir.Referencia,
                dir.VigenteDesde,
                dir.VigenteHasta);
            if (dirRes.EsFallo)
            {
                return dirRes.Error;
            }
        }

        foreach (var contacto in comando.Contactos)
        {
            var conRes = persona.AgregarContacto(
                Guid.CreateVersion7(),
                contacto.Tipo,
                contacto.Valor,
                contacto.Principal);
            if (conRes.EsFallo)
            {
                return conRes.Error;
            }
        }

        foreach (var rel in comando.Relaciones)
        {
            if (await _personas.ObtenerPorId(tx, rel.PersonaDestinoId, ct).ConfigureAwait(false) is null)
            {
                return Error.Funcional("E-PER-DESTINO-NO-EXISTE", "La persona vinculada indicada no existe en el registro institucional.");
            }

            var gradoMax = await _personas.ObtenerGradoMaximoTipoRelacion(tx, rel.TipoRelacionId, ct).ConfigureAwait(false);
            if (gradoMax is null)
            {
                return Error.Funcional("E-PER-TIPO-RELACION", "El tipo de relación de persona indicado no existe.");
            }

            if (rel.Grado is { } gradoSolicitado && gradoSolicitado > gradoMax.Value)
            {
                return Error.Funcional("E-PER-GRADO-SUPERA-MAXIMO", "El grado de parentesco supera el máximo permitido para este tipo de relación.");
            }

            var relRes = persona.RelacionarCon(
                Guid.CreateVersion7(),
                rel.PersonaDestinoId,
                rel.TipoRelacionId,
                rel.Grado,
                rel.PorcentajeMillonesimas,
                rel.VigenteDesde,
                rel.VigenteHasta);
            if (relRes.EsFallo)
            {
                return relRes.Error;
            }
        }

        return Resultado.Exito();
    }

    private Resultado<ConsentimientoPreparado?> PrepararConsentimientoInicial(
        DatosConsentimientoInicial? entrada,
        DateTimeOffset ahoraUtc,
        Guid actorId)
    {
        if (entrada is null)
        {
            return Resultado<ConsentimientoPreparado?>.Exito(null);
        }

        if (entrada.Respaldo is not { } respaldo)
        {
            return Error.Funcional(
                "E-CMP-RESPALDO-REQUERIDO",
                "Debe adjuntar el respaldo digital firmado del consentimiento inicial.");
        }

        if (_almacen is null)
        {
            return Error.Tecnico(
                "E-CMP-ALMACEN-NO-CONFIGURADO",
                "El almacén binario de archivos digitales no está configurado en el servicio.");
        }

        var bytes = respaldo.Contenido ?? ReadOnlyMemory<byte>.Empty;
        var archivo = ArchivoDigital.CrearValidandoContenido(
            Guid.CreateVersion7(),
            respaldo.Nombre,
            respaldo.TipoDocumental,
            respaldo.Clasificacion,
            respaldo.Huella,
            respaldo.TamanoBytes,
            bytes.Span,
            ahoraUtc,
            actorId,
            respaldo.PoliticaRetencionId,
            respaldo.ConservarHasta);
        if (archivo.EsFallo)
        {
            return archivo.Error;
        }

        return Resultado<ConsentimientoPreparado?>.Exito(
            new ConsentimientoPreparado(entrada.Finalidad, archivo.Valor, bytes));
    }

    private async Task<IReadOnlyList<ConsentimientoConsultado>> EnriquecerConsentimientosAsync(
        ITransaccionUnidadDeTrabajo tx,
        Persona persona,
        CancellationToken ct)
    {
        var archivosPorId = new Dictionary<Guid, ArchivoDigital?>();
        var lista = new List<ConsentimientoConsultado>(persona.Consentimientos.Count);
        foreach (var c in persona.Consentimientos)
        {
            ArchivoDigital? archivo = null;
            if (c.ArchivoId is { } archivoId && !archivosPorId.TryGetValue(archivoId, out archivo))
            {
                archivo = await _archivos.ObtenerPorId(tx, archivoId, ct).ConfigureAwait(false);
                archivosPorId[archivoId] = archivo;
            }

            lista.Add(new ConsentimientoConsultado(
                c.ConsentimientoId,
                c.PersonaId,
                c.Finalidad,
                c.Otorgado,
                c.FechaUtc,
                c.ArchivoId,
                archivo?.Nombre,
                archivo?.Huella,
                archivo?.TamanoBytes));
        }

        return lista;
    }

    private Resultado<Guid> ValidarSesionActiva() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada de secretario para buscar o registrar personas.")
            : actorId;

    private async Task<Resultado> ValidarPermisoEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoRegistrarPersona,
                "Se requiere el permiso vigente para buscar o registrar personas.")
            .Evaluar(rolesYPermisos);
    }

    private async Task<Resultado> ValidarPermisoBusquedaEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains("AUDITOR", StringComparer.Ordinal)
            || rolesYPermisos.Roles.Contains("ADMINISTRADOR_SISTEMA", StringComparer.Ordinal)
            || rolesYPermisos.Permisos.Any(static p =>
                p == PermisoRegistrarPersona
                || p.StartsWith("d3.", StringComparison.Ordinal)
                || p.StartsWith("d5.", StringComparison.Ordinal)
                || p.StartsWith("d8.", StringComparison.Ordinal)
                || p.StartsWith("d9.", StringComparison.Ordinal)
                || p.StartsWith("d10.", StringComparison.Ordinal)
                || p.StartsWith("d11.", StringComparison.Ordinal)
                || p.StartsWith("d13.", StringComparison.Ordinal)
                || p.StartsWith("d14.", StringComparison.Ordinal)
                || p.StartsWith("socios.", StringComparison.Ordinal)
                || p.StartsWith("credito.", StringComparison.Ordinal)
                || p.StartsWith("contabilidad.", StringComparison.Ordinal)
                || p.StartsWith("reportes.", StringComparison.Ordinal)
                || p.StartsWith("seguridad.", StringComparison.Ordinal)
                || p.StartsWith("auditoria.", StringComparison.Ordinal)))
        {
            return Resultado.Exito();
        }

        return Error.Funcional(
            "E-SEG-PERMISO-DENEGADO",
            "Se requiere permiso vigente para consultar personas registradas.");
    }

    private static Resultado ValidarColeccionesEntrada(RegistrarPersonaComando comando)
    {
        if (comando.Direcciones is null || comando.Contactos is null || comando.Relaciones is null)
        {
            return Error.Funcional("E-PER-ENTRADA-INVALIDA", "Las listas de direcciones, contactos y relaciones son obligatorias.");
        }

        if (comando.Direcciones.Any(static d => d is null)
            || comando.Contactos.Any(static c => c is null)
            || comando.Relaciones.Any(static r => r is null))
        {
            return Error.Funcional("E-PER-ENTRADA-INVALIDA", "Las listas de detalle no pueden contener elementos nulos.");
        }

        return Resultado.Exito();
    }

    private static string CalcularHuellaRegistro(RegistrarPersonaComando comando)
    {
        var consentimientoCanonico = comando.ConsentimientoInicial is null
            ? null
            : new
            {
                Finalidad = comando.ConsentimientoInicial.Finalidad?.Trim() ?? string.Empty,
                Respaldo = comando.ConsentimientoInicial.Respaldo is null
                    ? null
                    : new
                    {
                        Nombre = comando.ConsentimientoInicial.Respaldo.Nombre?.Trim() ?? string.Empty,
                        TipoDocumental = comando.ConsentimientoInicial.Respaldo.TipoDocumental?.Trim() ?? string.Empty,
                        Clasificacion = comando.ConsentimientoInicial.Respaldo.Clasificacion?.Trim() ?? string.Empty,
                        Huella = comando.ConsentimientoInicial.Respaldo.Huella?.Trim() ?? string.Empty,
                        comando.ConsentimientoInicial.Respaldo.TamanoBytes,
                        comando.ConsentimientoInicial.Respaldo.PoliticaRetencionId,
                        ConservarHasta = comando.ConsentimientoInicial.Respaldo.ConservarHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                        HuellaBytes = comando.ConsentimientoInicial.Respaldo.Contenido is { } b
                            ? Convert.ToHexStringLower(SHA256.HashData(b.Span))
                            : string.Empty,
                    },
            };

        var canonico = new
        {
            TipoPersona = comando.TipoPersona?.Trim().ToUpperInvariant() ?? string.Empty,
            TipoIdentificacion = comando.TipoIdentificacion?.Trim().ToUpperInvariant() ?? string.Empty,
            Identificacion = comando.Identificacion?.Trim() ?? string.Empty,
            Nombres = comando.Nombres?.Trim() ?? string.Empty,
            Apellidos = comando.Apellidos?.Trim() ?? string.Empty,
            RazonSocial = comando.RazonSocial?.Trim() ?? string.Empty,
            FechaNacimiento = comando.FechaNacimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Genero = comando.Genero?.Trim() ?? string.Empty,
            EstadoCivil = comando.EstadoCivil?.Trim().ToUpperInvariant() ?? string.Empty,
            Nacionalidad = comando.Nacionalidad?.Trim() ?? string.Empty,
            PaisNacimiento = comando.PaisNacimiento?.Trim() ?? string.Empty,
            NivelInstruccion = comando.NivelInstruccion?.Trim() ?? string.Empty,
            ActividadSujeto = comando.ActividadSujeto?.Trim() ?? string.Empty,
            ActividadEconomica = comando.ActividadEconomica?.Trim() ?? string.Empty,
            comando.IngresoMensualCentavos,
            OrigenFondos = comando.OrigenFondos?.Trim() ?? string.Empty,
            RucPersonaNatural = comando.RucPersonaNatural?.Trim() ?? string.Empty,
            comando.EnRegistroEmprendimiento,
            comando.EsPep,
            Direcciones = comando.Direcciones.Select(d => new
            {
                ParroquiaId = d.ParroquiaId?.Trim() ?? string.Empty,
                Tipo = d.Tipo?.Trim().ToUpperInvariant() ?? string.Empty,
                Direccion = d.Direccion?.Trim() ?? string.Empty,
                Referencia = d.Referencia?.Trim() ?? string.Empty,
                VigenteDesde = d.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                VigenteHasta = d.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            }),
            Contactos = comando.Contactos.Select(c => new
            {
                Tipo = c.Tipo?.Trim().ToUpperInvariant() ?? string.Empty,
                Valor = c.Valor?.Trim() ?? string.Empty,
                c.Principal,
            }),
            Relaciones = comando.Relaciones.Select(r => new
            {
                r.PersonaDestinoId,
                r.TipoRelacionId,
                r.Grado,
                r.PorcentajeMillonesimas,
                VigenteDesde = r.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                VigenteHasta = r.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            }),
            ConsentimientoInicial = consentimientoCanonico,
        };

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(canonico))));
    }

    private static string CalcularHuellaContactos(ActualizarContactosPersonaComando comando)
    {
        var canonico = new
        {
            comando.PersonaId,
            Contactos = comando.Contactos.Select(c => new
            {
                ContactoId = c.ContactoId?.ToString("D") ?? string.Empty,
                Tipo = c.Tipo?.Trim().ToUpperInvariant() ?? string.Empty,
                Valor = c.Valor?.Trim() ?? string.Empty,
                c.Principal,
            }),
        };

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(canonico))));
    }

    private static Resultado<ResultadoRegistroPersonaDto> ResolverIdempotenciaRegistro(
        ComandoProcesado existente,
        string huellaSolicitud)
    {
        var registro = existente.Como<RegistroIdempotenciaPersona>();
        if (!string.Equals(registro.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con datos distintos de registro de persona.");
        }

        return registro.Respuesta;
    }

    private static Resultado<IReadOnlyList<ContactoPersonaDto>> ResolverIdempotenciaContactos(
        ComandoProcesado existente,
        string huellaSolicitud)
    {
        var registro = existente.Como<RegistroIdempotenciaContactos>();
        if (!string.Equals(registro.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con contactos o persona distinta.");
        }

        return Resultado<IReadOnlyList<ContactoPersonaDto>>.Exito(registro.Contactos);
    }

    private static PersonaRegistradaDto MapearPersona(Persona persona, SICAFIN.Dominio.Socios.Socio? socio = null) =>
        new(
            persona.PersonaId,
            persona.TipoPersona,
            persona.TipoIdentificacion,
            persona.Identificacion,
            persona.Nombres,
            persona.Apellidos,
            persona.RazonSocial,
            persona.FechaNacimiento,
            persona.Genero,
            persona.EstadoCivil,
            persona.Nacionalidad,
            persona.PaisNacimiento,
            persona.NivelInstruccion,
            persona.ActividadSujeto,
            persona.ActividadEconomica,
            persona.IngresoMensual.Centavos,
            persona.OrigenFondos,
            persona.RucPersonaNatural,
            persona.EnRegistroEmprendimiento,
            persona.EsPep,
            persona.RegistradoEnUtc,
            persona.Direcciones.Select(d => new DireccionPersonaDto(
                d.DireccionId,
                d.ParroquiaId,
                d.Tipo,
                d.Direccion,
                d.Referencia,
                d.VigenteDesde,
                d.VigenteHasta)).ToArray(),
            persona.Contactos.Select(MapearContacto).ToArray(),
            persona.Relaciones.Select(r => new RelacionPersonaDto(
                r.RelacionId,
                r.PersonaOrigenId,
                r.PersonaDestinoId,
                r.TipoRelacionId,
                r.Grado,
                r.PorcentajeMillonesimas,
                r.VigenteDesde,
                r.VigenteHasta)).ToArray(),
            socio?.SocioId,
            socio?.NumeroSocio,
            socio?.Estado.ToString());

    private static ContactoPersonaDto MapearContacto(ContactoPersona contacto) =>
        new(contacto.ContactoId, contacto.Tipo, contacto.Valor, contacto.Principal);

    private sealed record ConsentimientoPreparado(
        string Finalidad,
        ArchivoDigital Archivo,
        ReadOnlyMemory<byte> Contenido);

    private sealed record RegistroIdempotenciaPersona(
        string HuellaSolicitud,
        ResultadoRegistroPersonaDto Respuesta);

    private sealed record RegistroIdempotenciaContactos(
        string HuellaSolicitud,
        IReadOnlyList<ContactoPersonaDto> Contactos);
}
