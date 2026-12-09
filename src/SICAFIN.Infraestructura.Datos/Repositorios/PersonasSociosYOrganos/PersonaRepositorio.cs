using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;

/// <summary>
/// Repositorio SQL directo con Dapper para la raíz de agregado <see cref="Persona"/> y sus
/// tablas dependientes (<c>per_persona</c>, <c>per_persona_direccion</c>, <c>per_persona_contacto</c>,
/// <c>per_persona_relacion</c>; SCRUM-39, SCRUM-40, ADR-035).
/// </summary>
public sealed class PersonaRepositorio : IPersonaRepositorio
{
    private const string ColumnasPersona = """
        SELECT persona_id AS PersonaId,
               tipo_persona AS TipoPersona,
               tipo_identificacion AS TipoIdentificacion,
               identificacion AS Identificacion,
               nombres AS Nombres,
               apellidos AS Apellidos,
               razon_social AS RazonSocial,
               fecha_nacimiento AS FechaNacimiento,
               genero AS Genero,
               estado_civil AS EstadoCivil,
               nacionalidad AS Nacionalidad,
               pais_nacimiento AS PaisNacimiento,
               nivel_instruccion AS NivelInstruccion,
               actividad_sujeto AS ActividadSujeto,
               actividad_economica AS ActividadEconomica,
               ingreso_mensual AS IngresoMensualCentavos,
               origen_fondos AS OrigenFondos,
               ruc_persona_natural AS RucPersonaNatural,
               en_registro_emprendimiento AS EnRegistroEmprendimiento,
               es_pep AS EsPep,
               registrado_en AS RegistradoEnUtc
        FROM per_persona
        """;

    private const string SqlObtenerPorId = $"{ColumnasPersona}\r\nWHERE persona_id = @personaId\r\nLIMIT 1;";
    private const string SqlObtenerPorIdentificacion = $"{ColumnasPersona}\r\nWHERE identificacion = @identificacion\r\nLIMIT 1;";

    private const string SqlListarDirecciones = """
        SELECT direccion_id AS DireccionId,
               persona_id AS PersonaId,
               parroquia_id AS ParroquiaId,
               tipo AS Tipo,
               direccion AS Direccion,
               referencia AS Referencia,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta
        FROM per_persona_direccion
        WHERE persona_id = @personaId
        ORDER BY vigente_desde ASC, direccion_id ASC;
        """;

    private const string SqlListarContactos = """
        SELECT contacto_id AS ContactoId,
               persona_id AS PersonaId,
               tipo AS Tipo,
               valor AS Valor,
               principal AS Principal
        FROM per_persona_contacto
        WHERE persona_id = @personaId
        ORDER BY principal DESC, contacto_id ASC;
        """;

    private const string SqlListarRelaciones = """
        SELECT relacion_id AS RelacionId,
               persona_origen_id AS PersonaOrigenId,
               persona_destino_id AS PersonaDestinoId,
               tipo_relacion_id AS TipoRelacionId,
               grado AS Grado,
               porcentaje AS PorcentajeMillonesimas,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta
        FROM per_persona_relacion
        WHERE persona_origen_id = @personaId
        ORDER BY vigente_desde ASC, relacion_id ASC;
        """;

    private const string SqlParroquiaExiste = """
        SELECT EXISTS (
            SELECT 1
            FROM reg_parroquia
            WHERE parroquia_id = @parroquiaId
        );
        """;

    private const string SqlGradoMaximoTipoRelacion = """
        SELECT grado_maximo
        FROM per_tipo_relacion
        WHERE tipo_relacion_id = @tipoRelacionId
        LIMIT 1;
        """;

    private const string SqlInsertarPersona = """
        INSERT INTO per_persona (
            persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
            fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
            actividad_sujeto, actividad_economica, ingreso_mensual, origen_fondos, ruc_persona_natural,
            en_registro_emprendimiento, es_pep, registrado_en
        ) VALUES (
            @personaId, @tipoPersona, @tipoIdentificacion, @identificacion, @nombres, @apellidos, @razonSocial,
            @fechaNacimiento, @genero, @estadoCivil, @nacionalidad, @paisNacimiento, @nivelInstruccion,
            @actividadSujeto, @actividadEconomica, @ingresoMensualCentavos, @origenFondos, @rucPersonaNatural,
            @enRegistroEmprendimiento, @esPep, @registradoEnUtc
        );
        """;

    private const string SqlInsertarDireccion = """
        INSERT INTO per_persona_direccion (
            direccion_id, persona_id, parroquia_id, tipo, direccion, referencia, vigente_desde, vigente_hasta
        ) VALUES (
            @direccionId, @personaId, @parroquiaId, @tipo, @direccion, @referencia, @vigenteDesde, @vigenteHasta
        );
        """;

    private const string SqlInsertarContacto = """
        INSERT INTO per_persona_contacto (
            contacto_id, persona_id, tipo, valor, principal
        ) VALUES (
            @contactoId, @personaId, @tipo, @valor, @principal
        );
        """;

    private const string SqlActualizarContacto = """
        UPDATE per_persona_contacto
        SET tipo = @tipo,
            valor = @valor,
            principal = @principal
        WHERE contacto_id = @contactoId
          AND persona_id = @personaId;
        """;

    private const string SqlInsertarRelacion = """
        INSERT INTO per_persona_relacion (
            relacion_id, persona_origen_id, persona_destino_id, tipo_relacion_id, grado, porcentaje, vigente_desde, vigente_hasta
        ) VALUES (
            @relacionId, @personaOrigenId, @personaDestinoId, @tipoRelacionId, @grado, @porcentajeMillonesimas, @vigenteDesde, @vigenteHasta
        );
        """;

    private readonly IConsentimientoDatosRepositorio _consentimientos;

    /// <summary>Inicializa el repositorio garantizando manejadores de tipo y lectura de consentimientos.</summary>
    public PersonaRepositorio(IConsentimientoDatosRepositorio consentimientos)
    {
        ArgumentNullException.ThrowIfNull(consentimientos);
        ManejadoresDeTipo.Registrar();
        _consentimientos = consentimientos;
    }

    /// <inheritdoc />
    public async Task<Persona?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaPersona>(
            transaccion,
            SqlObtenerPorId,
            new { personaId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : await CargarDetalleAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Persona?> ObtenerPorIdentificacion(
        ITransaccionUnidadDeTrabajo transaccion,
        string identificacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaPersona>(
            transaccion,
            SqlObtenerPorIdentificacion,
            new { identificacion },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : await CargarDetalleAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> ParroquiaExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        string parroquiaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlParroquiaExiste,
            new { parroquiaId },
            ct).ConfigureAwait(false);
        return existe != 0L;
    }

    /// <inheritdoc />
    public async Task<int?> ObtenerGradoMaximoTipoRelacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoRelacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        var grado = await ConsultaSql.ConsultarUnoEnTransaccion<long?>(
            transaccion,
            SqlGradoMaximoTipoRelacion,
            new { tipoRelacionId },
            ct).ConfigureAwait(false);
        return grado is { } valor ? checked((int)valor) : null;
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Persona persona,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(persona);

        await EjecutarEnTransaccionAsync(
            transaccion,
            SqlInsertarPersona,
            new
            {
                personaId = persona.PersonaId,
                tipoPersona = persona.TipoPersona,
                tipoIdentificacion = persona.TipoIdentificacion,
                identificacion = persona.Identificacion,
                nombres = persona.Nombres,
                apellidos = persona.Apellidos,
                razonSocial = persona.RazonSocial,
                fechaNacimiento = persona.FechaNacimiento,
                genero = persona.Genero,
                estadoCivil = persona.EstadoCivil,
                nacionalidad = persona.Nacionalidad,
                paisNacimiento = persona.PaisNacimiento,
                nivelInstruccion = persona.NivelInstruccion,
                actividadSujeto = persona.ActividadSujeto,
                actividadEconomica = persona.ActividadEconomica,
                ingresoMensualCentavos = persona.IngresoMensual.Centavos,
                origenFondos = persona.OrigenFondos,
                rucPersonaNatural = persona.RucPersonaNatural,
                enRegistroEmprendimiento = persona.EnRegistroEmprendimiento ? 1L : 0L,
                esPep = persona.EsPep switch { true => 1L, false => 0L, null => (long?)null },
                registradoEnUtc = persona.RegistradoEnUtc,
            },
            ct).ConfigureAwait(false);

        foreach (var d in persona.Direcciones)
        {
            await EjecutarEnTransaccionAsync(
                transaccion,
                SqlInsertarDireccion,
                new
                {
                    direccionId = d.DireccionId,
                    personaId = d.PersonaId,
                    parroquiaId = d.ParroquiaId,
                    tipo = d.Tipo,
                    direccion = d.Direccion,
                    referencia = d.Referencia,
                    vigenteDesde = d.VigenteDesde,
                    vigenteHasta = d.VigenteHasta,
                },
                ct).ConfigureAwait(false);
        }

        await InsertarContactos(transaccion, persona.Contactos, ct).ConfigureAwait(false);

        foreach (var r in persona.Relaciones)
        {
            await EjecutarEnTransaccionAsync(
                transaccion,
                SqlInsertarRelacion,
                new
                {
                    relacionId = r.RelacionId,
                    personaOrigenId = r.PersonaOrigenId,
                    personaDestinoId = r.PersonaDestinoId,
                    tipoRelacionId = r.TipoRelacionId,
                    grado = r.Grado is { } g ? (long?)g : null,
                    porcentajeMillonesimas = r.PorcentajeMillonesimas,
                    vigenteDesde = r.VigenteDesde,
                    vigenteHasta = r.VigenteHasta,
                },
                ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public Task InsertarContactos(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<ContactoPersona> contactos,
        CancellationToken ct = default) =>
        EjecutarSobreContactosAsync(transaccion, SqlInsertarContacto, contactos, ct);

    /// <inheritdoc />
    public Task ActualizarContactos(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<ContactoPersona> contactos,
        CancellationToken ct = default) =>
        EjecutarSobreContactosAsync(transaccion, SqlActualizarContacto, contactos, ct);

    private static async Task EjecutarSobreContactosAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        string sql,
        IReadOnlyList<ContactoPersona> contactos,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(contactos);

        foreach (var c in contactos)
        {
            await EjecutarEnTransaccionAsync(
                transaccion,
                sql,
                new
                {
                    contactoId = c.ContactoId,
                    personaId = c.PersonaId,
                    tipo = c.Tipo,
                    valor = c.Valor,
                    principal = c.Principal ? 1L : 0L,
                },
                ct).ConfigureAwait(false);
        }
    }

    private static Task<int> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        string sql,
        object parametros,
        CancellationToken ct) =>
        transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(sql, parametros, transaccion.Transaccion, cancellationToken: ct));

    private async Task<Persona> CargarDetalleAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        FilaPersona fila,
        CancellationToken ct)
    {
        var direcciones = await ConsultaSql.ConsultarEnTransaccion<FilaDireccion>(
            transaccion,
            SqlListarDirecciones,
            new { personaId = fila.PersonaId },
            ct).ConfigureAwait(false);
        var contactos = await ConsultaSql.ConsultarEnTransaccion<FilaContacto>(
            transaccion,
            SqlListarContactos,
            new { personaId = fila.PersonaId },
            ct).ConfigureAwait(false);
        var relaciones = await ConsultaSql.ConsultarEnTransaccion<FilaRelacion>(
            transaccion,
            SqlListarRelaciones,
            new { personaId = fila.PersonaId },
            ct).ConfigureAwait(false);
        var historial = await _consentimientos.ListarPorPersona(transaccion, fila.PersonaId, ct).ConfigureAwait(false);

        return Persona.Reconstruir(
            fila.PersonaId,
            fila.TipoPersona,
            fila.TipoIdentificacion,
            fila.Identificacion,
            fila.Nombres,
            fila.Apellidos,
            fila.RazonSocial,
            fila.FechaNacimiento,
            fila.Genero,
            fila.EstadoCivil,
            fila.Nacionalidad,
            fila.PaisNacimiento,
            fila.NivelInstruccion,
            fila.ActividadSujeto,
            fila.ActividadEconomica,
            Dinero.DeCentavos(fila.IngresoMensualCentavos),
            fila.OrigenFondos,
            fila.RucPersonaNatural,
            fila.EnRegistroEmprendimiento != 0L,
            fila.EsPep is { } ep ? ep != 0L : null,
            fila.RegistradoEnUtc,
            direcciones.Select(d => DireccionPersona.Reconstruir(
                d.DireccionId,
                d.PersonaId,
                d.ParroquiaId,
                d.Tipo,
                d.Direccion,
                d.Referencia,
                d.VigenteDesde,
                d.VigenteHasta)),
            contactos.Select(c => ContactoPersona.Reconstruir(
                c.ContactoId,
                c.PersonaId,
                c.Tipo,
                c.Valor,
                c.Principal != 0L)),
            relaciones.Select(r => RelacionPersona.Reconstruir(
                r.RelacionId,
                r.PersonaOrigenId,
                r.PersonaDestinoId,
                r.TipoRelacionId,
                r.Grado is { } g ? checked((int)g) : null,
                r.PorcentajeMillonesimas,
                r.VigenteDesde,
                r.VigenteHasta)),
            historial);
    }

    private sealed record FilaPersona(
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
        long EnRegistroEmprendimiento,
        long? EsPep,
        DateTimeOffset RegistradoEnUtc);

    private sealed record FilaDireccion(
        Guid DireccionId,
        Guid PersonaId,
        string ParroquiaId,
        string Tipo,
        string Direccion,
        string? Referencia,
        DateOnly VigenteDesde,
        DateOnly? VigenteHasta);

    private sealed record FilaContacto(
        Guid ContactoId,
        Guid PersonaId,
        string Tipo,
        string Valor,
        long Principal);

    private sealed record FilaRelacion(
        Guid RelacionId,
        Guid PersonaOrigenId,
        Guid PersonaDestinoId,
        Guid TipoRelacionId,
        long? Grado,
        long? PorcentajeMillonesimas,
        DateOnly VigenteDesde,
        DateOnly? VigenteHasta);
}
