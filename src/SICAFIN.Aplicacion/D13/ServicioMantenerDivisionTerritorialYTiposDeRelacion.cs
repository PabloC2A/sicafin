using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.D13;

/// <summary>
/// Elemento mantenido por el administrador del sistema en <c>CU-D13.6</c>:
/// provincia, cantón, parroquia o tipo de relación entre personas (<c>SCRUM-33</c>).
/// </summary>
public abstract record ElementoTerritorioORelacion
{
    private protected ElementoTerritorioORelacion()
    {
    }
}

/// <summary>Datos de entrada libres de dominio para registrar o actualizar una provincia en <c>reg_provincia</c>.</summary>
public sealed record ProvinciaEntrada(string? ProvinciaId, string? Nombre) : ElementoTerritorioORelacion;

/// <summary>Datos de entrada libres de dominio para registrar o actualizar un cantón en <c>reg_canton</c>.</summary>
public sealed record CantonEntrada(string? CantonId, string? ProvinciaId, string? Nombre) : ElementoTerritorioORelacion;

/// <summary>Datos de entrada libres de dominio para registrar o actualizar una parroquia en <c>reg_parroquia</c>.</summary>
public sealed record ParroquiaEntrada(
    string? ParroquiaId,
    string? CantonId,
    string? Nombre,
    string? Tipo) : ElementoTerritorioORelacion;

/// <summary>
/// Datos de entrada libres de dominio para registrar o actualizar un tipo de relación en <c>per_tipo_relacion</c>.
/// Si <see cref="TipoRelacionId"/> es nulo o vacío se crea un nuevo registro; si contiene un UUID se actualiza el existente.
/// </summary>
public sealed record TipoRelacionEntrada(
    Guid? TipoRelacionId,
    string? Codigo,
    int GradoMaximo) : ElementoTerritorioORelacion;

/// <summary>Comando idempotente para <c>CU-D13.6 Mantener división territorial y tipos de relación</c>.</summary>
public sealed record MantenerTerritorioComando(
    Guid ComandoId,
    ElementoTerritorioORelacion? Elemento);

/// <summary>Proyección libre de dominio de <see cref="Provincia"/>.</summary>
public sealed record ProvinciaDto(string ProvinciaId, string Nombre);

/// <summary>Proyección libre de dominio de <see cref="Canton"/>.</summary>
public sealed record CantonDto(string CantonId, string ProvinciaId, string Nombre);

/// <summary>Proyección libre de dominio de <see cref="Parroquia"/>.</summary>
public sealed record ParroquiaDto(string ParroquiaId, string CantonId, string Nombre, string Tipo);

/// <summary>Proyección libre de dominio de <see cref="TipoRelacion"/>.</summary>
public sealed record TipoRelacionDto(Guid TipoRelacionId, string Codigo, int GradoMaximo);

/// <summary>Resultado libre de dominio del mantenimiento de división territorial o tipo de relación (<c>ADR-034</c>).</summary>
public sealed record ElementoCatalogoRegistradoDto(
    string Tabla,
    string RegistroId,
    ProvinciaDto? Provincia,
    CantonDto? Canton,
    ParroquiaDto? Parroquia,
    TipoRelacionDto? TipoRelacion,
    string Huella);

/// <summary>Listado consolidado de división territorial y tipos de relación registrados.</summary>
public sealed record DivisionTerritorialYTiposDto(
    IReadOnlyList<ProvinciaDto> Provincias,
    IReadOnlyList<CantonDto> Cantones,
    IReadOnlyList<ParroquiaDto> Parroquias,
    IReadOnlyList<TipoRelacionDto> TiposRelacion);

/// <summary>
/// Caso de uso <c>CU-D13.6 Mantener división territorial y tipos de relación</c> (<c>SD-D13.6</c>, <c>SCRUM-33</c>):
/// registra y actualiza provincias, cantones, parroquias y tipos de relación entre personas dentro de una
/// transacción <c>BEGIN IMMEDIATE</c> con idempotencia estricta y bitácora encadenada.
/// </summary>
public sealed class ServicioMantenerDivisionTerritorialYTiposDeRelacion(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IProvinciaRepositorio provincias,
    ICantonRepositorio cantones,
    IParroquiaRepositorio parroquias,
    ITipoRelacionRepositorio tiposRelacion,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores)
{
    /// <summary>Código del permiso funcional asignado al caso de uso en <c>SCRUM-33</c>.</summary>
    public const string PermisoMantenerDivisionTerritorialYTiposDeRelacion =
        "d13.mantener_division_territorial_y_tipos_de_relacion";

    public const string TablaProvincia = "reg_provincia";
    public const string TablaCanton = "reg_canton";
    public const string TablaParroquia = "reg_parroquia";
    public const string TablaTipoRelacion = "per_tipo_relacion";

    private const string OperacionMantener = "D13.MantenerDivisionTerritorialYTiposDeRelacion";

    /// <summary>
    /// Registra o actualiza una provincia, cantón, parroquia o tipo de relación de forma atómica e idempotente
    /// (<c>ServicioMantenerDivisionTerritorialYTiposDeRelacion.mantenerTerritorio</c>; <c>CA-1</c>, <c>CA-2</c>, <c>CA-3</c>).
    /// </summary>
    public Task<RespuestaAplicacion<ElementoCatalogoRegistradoDto>> MantenerTerritorioParaServicio(
        MantenerTerritorioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!ValidarSesionActiva(out var actorId, out var errorSesion))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ElementoCatalogoRegistradoDto>(errorSesion!));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ElementoCatalogoRegistradoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7 válido."));
        }

        if (comando.Elemento is not { } elemento)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ElementoCatalogoRegistradoDto>(
                "E-REG-CATALOGO-ELEMENTO",
                "Debe indicar la provincia, cantón, parroquia o tipo de relación que registra."));
        }

        var (tabla, ejecutarElemento) = Planificar(elemento);
        var huella = CalcularHuella(elemento);

        return ejecutor.EjecutarParaServicio(
            new EstrategiaMantenerTerritorio(
                this,
                comando.ComandoId,
                actorId,
                tabla,
                huella,
                ejecutarElemento),
            ct);
    }

    /// <summary>Consulta las provincias, cantones, parroquias y tipos de relación vigentes.</summary>
    public async Task<RespuestaAplicacion<DivisionTerritorialYTiposDto>> ConsultarDivisionTerritorialYTiposParaServicio(
        string? provinciaId = null,
        string? cantonId = null,
        CancellationToken ct = default)
    {
        if (!ValidarSesionActiva(out var actorId, out var errorSesion))
        {
            return RespuestaAplicacion.Fallo<DivisionTerritorialYTiposDto>(errorSesion!);
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarActorAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<DivisionTerritorialYTiposDto>(
                    autorizado.Error.Codigo,
                    autorizado.Error.Mensaje,
                    autorizado.Error.Tipo == TipoError.Tecnico);
            }

            var listaProvincias = await provincias.Listar(tx, ct).ConfigureAwait(false);
            var listaCantones = await cantones.Listar(tx, provinciaId, ct).ConfigureAwait(false);
            var listaParroquias = await parroquias.Listar(tx, cantonId, ct).ConfigureAwait(false);
            var listaTipos = await tiposRelacion.Listar(tx, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            return RespuestaAplicacion.Exito(new DivisionTerritorialYTiposDto(
                [.. listaProvincias.Select(MapearProvincia)],
                [.. listaCantones.Select(MapearCanton)],
                [.. listaParroquias.Select(MapearParroquia)],
                [.. listaTipos.Select(MapearTipoRelacion)]));
        }
        catch (DbException ex)
        {
            var error = traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<DivisionTerritorialYTiposDto>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    private (string Tabla, Func<ITransaccionUnidadDeTrabajo, string, CancellationToken, Task<Resultado<SalidaComando<ElementoCatalogoRegistradoDto>>>> Ejecutar)
        Planificar(ElementoTerritorioORelacion elemento) => elemento switch
        {
            ProvinciaEntrada provincia => (TablaProvincia, (tx, huella, ct) => PersistirProvinciaAsync(tx, provincia, huella, ct)),
            CantonEntrada canton => (TablaCanton, (tx, huella, ct) => PersistirCantonAsync(tx, canton, huella, ct)),
            ParroquiaEntrada parroquia => (TablaParroquia, (tx, huella, ct) => PersistirParroquiaAsync(tx, parroquia, huella, ct)),
            TipoRelacionEntrada tipoRelacion => (TablaTipoRelacion, (tx, huella, ct) => PersistirTipoRelacionAsync(tx, tipoRelacion, huella, ct)),
            _ => throw new InvalidOperationException($"Elemento de catálogo no soportado: {elemento.GetType().Name}."),
        };

    private async Task<Resultado<SalidaComando<ElementoCatalogoRegistradoDto>>> PersistirProvinciaAsync(
        ITransaccionUnidadDeTrabajo tx,
        ProvinciaEntrada entrada,
        string huella,
        CancellationToken ct)
    {
        var creacion = Provincia.Crear(entrada.ProvinciaId, entrada.Nombre);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var entidad = creacion.Valor;
        var existente = await provincias.ObtenerPorId(tx, entidad.ProvinciaId, ct).ConfigureAwait(false);
        if (existente is null)
        {
            await provincias.Insertar(tx, entidad, ct).ConfigureAwait(false);
        }
        else
        {
            var actualizacion = existente.Actualizar(entidad.Nombre);
            if (actualizacion.EsFallo)
            {
                return actualizacion.Error;
            }

            await provincias.Actualizar(tx, existente, ct).ConfigureAwait(false);
            entidad = existente;
        }

        var dto = new ElementoCatalogoRegistradoDto(
            TablaProvincia,
            entidad.ProvinciaId,
            MapearProvincia(entidad),
            null,
            null,
            null,
            huella);
        return new SalidaComando<ElementoCatalogoRegistradoDto>(entidad.ProvinciaId, dto);
    }

    private async Task<Resultado<SalidaComando<ElementoCatalogoRegistradoDto>>> PersistirCantonAsync(
        ITransaccionUnidadDeTrabajo tx,
        CantonEntrada entrada,
        string huella,
        CancellationToken ct)
    {
        var creacion = Canton.Crear(entrada.CantonId, entrada.ProvinciaId, entrada.Nombre);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var entidad = creacion.Valor;
        if (await provincias.ObtenerPorId(tx, entidad.ProvinciaId, ct).ConfigureAwait(false) is null)
        {
            return Error.Funcional(
                "E-REG-PROVINCIA-NO-ENCONTRADA",
                "La provincia indicada para el cantón no existe.");
        }

        var existente = await cantones.ObtenerPorId(tx, entidad.CantonId, ct).ConfigureAwait(false);
        if (existente is null)
        {
            await cantones.Insertar(tx, entidad, ct).ConfigureAwait(false);
        }
        else
        {
            var actualizacion = existente.Actualizar(entidad.ProvinciaId, entidad.Nombre);
            if (actualizacion.EsFallo)
            {
                return actualizacion.Error;
            }

            await cantones.Actualizar(tx, existente, ct).ConfigureAwait(false);
            entidad = existente;
        }

        var dto = new ElementoCatalogoRegistradoDto(
            TablaCanton,
            entidad.CantonId,
            null,
            MapearCanton(entidad),
            null,
            null,
            huella);
        return new SalidaComando<ElementoCatalogoRegistradoDto>(entidad.CantonId, dto);
    }

    private async Task<Resultado<SalidaComando<ElementoCatalogoRegistradoDto>>> PersistirParroquiaAsync(
        ITransaccionUnidadDeTrabajo tx,
        ParroquiaEntrada entrada,
        string huella,
        CancellationToken ct)
    {
        var tipoParroquia = Parroquia.ParsearTipo(entrada.Tipo);
        if (tipoParroquia.EsFallo)
        {
            return tipoParroquia.Error;
        }

        var creacion = Parroquia.Crear(entrada.ParroquiaId, entrada.CantonId, entrada.Nombre, tipoParroquia.Valor);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var entidad = creacion.Valor;
        if (await cantones.ObtenerPorId(tx, entidad.CantonId, ct).ConfigureAwait(false) is null)
        {
            return Error.Funcional(
                "E-REG-CANTON-NO-ENCONTRADO",
                "El cantón indicado para la parroquia no existe.");
        }

        var existente = await parroquias.ObtenerPorId(tx, entidad.ParroquiaId, ct).ConfigureAwait(false);
        if (existente is null)
        {
            await parroquias.Insertar(tx, entidad, ct).ConfigureAwait(false);
        }
        else
        {
            var actualizacion = existente.Actualizar(entidad.CantonId, entidad.Nombre, entidad.Tipo);
            if (actualizacion.EsFallo)
            {
                return actualizacion.Error;
            }

            await parroquias.Actualizar(tx, existente, ct).ConfigureAwait(false);
            entidad = existente;
        }

        var dto = new ElementoCatalogoRegistradoDto(
            TablaParroquia,
            entidad.ParroquiaId,
            null,
            null,
            MapearParroquia(entidad),
            null,
            huella);
        return new SalidaComando<ElementoCatalogoRegistradoDto>(entidad.ParroquiaId, dto);
    }

    private async Task<Resultado<SalidaComando<ElementoCatalogoRegistradoDto>>> PersistirTipoRelacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        TipoRelacionEntrada entrada,
        string huella,
        CancellationToken ct)
    {
        var codigoNormalizado = (entrada.Codigo ?? string.Empty).Trim().ToUpperInvariant();
        TipoRelacion entidad;

        if (entrada.TipoRelacionId is { } tipoRelacionId && tipoRelacionId != Guid.Empty)
        {
            var existente = await tiposRelacion.ObtenerPorId(tx, tipoRelacionId, ct).ConfigureAwait(false);
            if (existente is null)
            {
                return Error.Funcional(
                    "E-PER-TIPO-RELACION-NO-ENCONTRADO",
                    "El tipo de relación indicado para actualización no existe.");
            }

            var actualizacion = existente.Actualizar(codigoNormalizado, entrada.GradoMaximo);
            if (actualizacion.EsFallo)
            {
                return actualizacion.Error;
            }

            var duplicado = await tiposRelacion.ObtenerPorCodigo(tx, existente.Codigo, ct).ConfigureAwait(false);
            if (duplicado is not null && duplicado.TipoRelacionId != existente.TipoRelacionId)
            {
                return Error.Funcional(
                    "E-PER-TIPO-RELACION-DUPLICADO",
                    $"Ya existe un tipo de relación registrado con el código '{existente.Codigo}'.");
            }

            await tiposRelacion.Actualizar(tx, existente, ct).ConfigureAwait(false);
            entidad = existente;
        }
        else
        {
            var creacion = TipoRelacion.Crear(Guid.CreateVersion7(), codigoNormalizado, entrada.GradoMaximo);
            if (creacion.EsFallo)
            {
                return creacion.Error;
            }

            entidad = creacion.Valor;
            if (await tiposRelacion.ObtenerPorCodigo(tx, entidad.Codigo, ct).ConfigureAwait(false) is not null)
            {
                return Error.Funcional(
                    "E-PER-TIPO-RELACION-DUPLICADO",
                    $"Ya existe un tipo de relación registrado con el código '{entidad.Codigo}'.");
            }

            await tiposRelacion.Insertar(tx, entidad, ct).ConfigureAwait(false);
        }

        var registroId = entidad.TipoRelacionId.ToString("D");
        var dto = new ElementoCatalogoRegistradoDto(
            TablaTipoRelacion,
            registroId,
            null,
            null,
            null,
            MapearTipoRelacion(entidad),
            huella);
        return new SalidaComando<ElementoCatalogoRegistradoDto>(registroId, dto);
    }

    private bool ValidarSesionActiva(out Guid actorId, out ErrorAplicacion? error)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            actorId = Guid.Empty;
            error = ErrorAplicacion.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión humana autenticada de administrador para mantener la división territorial y tipos de relación.");
            return false;
        }

        actorId = usuarioId;
        error = null;
        return true;
    }

    private async Task<Resultado> AutorizarActorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var esAdministrador = rolesYPermisos.Roles.Contains(Rol.NombreAdministradorSistema, StringComparer.Ordinal);
        var esAuditor = rolesYPermisos.Roles.Contains(Rol.NombreAuditor, StringComparer.Ordinal);
        var tienePermiso = rolesYPermisos.Permisos.Contains(
            PermisoMantenerDivisionTerritorialYTiposDeRelacion,
            StringComparer.Ordinal);

        if (!esAdministrador || esAuditor || !tienePermiso)
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un administrador del sistema autorizado con el permiso d13.mantener_division_territorial_y_tipos_de_relacion puede mantener estos catálogos.");
        }

        return Resultado.Exito();
    }

    private static string CalcularHuella(ElementoTerritorioORelacion elemento)
    {
        object canonico = elemento switch
        {
            ProvinciaEntrada p => new
            {
                Tipo = "PROVINCIA",
                ProvinciaId = (p.ProvinciaId ?? string.Empty).Trim(),
                Nombre = (p.Nombre ?? string.Empty).Trim(),
            },
            CantonEntrada c => new
            {
                Tipo = "CANTON",
                CantonId = (c.CantonId ?? string.Empty).Trim(),
                ProvinciaId = (c.ProvinciaId ?? string.Empty).Trim(),
                Nombre = (c.Nombre ?? string.Empty).Trim(),
            },
            ParroquiaEntrada pr => new
            {
                Tipo = "PARROQUIA",
                ParroquiaId = (pr.ParroquiaId ?? string.Empty).Trim(),
                CantonId = (pr.CantonId ?? string.Empty).Trim(),
                Nombre = (pr.Nombre ?? string.Empty).Trim(),
                TipoParroquia = (pr.Tipo ?? string.Empty).Trim().ToUpperInvariant(),
            },
            TipoRelacionEntrada tr => new
            {
                Tipo = "TIPO_RELACION",
                TipoRelacionId = tr.TipoRelacionId is { } id && id != Guid.Empty ? id.ToString("D") : string.Empty,
                Codigo = (tr.Codigo ?? string.Empty).Trim().ToUpperInvariant(),
                tr.GradoMaximo,
            },
            _ => throw new InvalidOperationException($"Elemento de catálogo no soportado: {elemento.GetType().Name}."),
        };

        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonico)));
    }

    private static ProvinciaDto MapearProvincia(Provincia p) => new(p.ProvinciaId, p.Nombre);

    private static CantonDto MapearCanton(Canton c) => new(c.CantonId, c.ProvinciaId, c.Nombre);

    private static ParroquiaDto MapearParroquia(Parroquia pr) =>
        new(pr.ParroquiaId, pr.CantonId, pr.Nombre, pr.TipoComoTexto());

    private static TipoRelacionDto MapearTipoRelacion(TipoRelacion tr) =>
        new(tr.TipoRelacionId, tr.Codigo, tr.GradoMaximo);

    private sealed class EstrategiaMantenerTerritorio(
        ServicioMantenerDivisionTerritorialYTiposDeRelacion servicio,
        Guid comandoId,
        Guid actorId,
        string entidadTabla,
        string huella,
        Func<ITransaccionUnidadDeTrabajo, string, CancellationToken, Task<Resultado<SalidaComando<ElementoCatalogoRegistradoDto>>>> ejecutarElemento)
        : IEstrategiaComandoIdempotente<ElementoCatalogoRegistradoDto>
    {
        public Guid ComandoId => comandoId;

        public string Operacion => OperacionMantener;

        public string EntidadTabla => entidadTabla;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ElementoCatalogoRegistradoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            ejecutarElemento(transaccion, huella, ct);

        public Resultado<ElementoCatalogoRegistradoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<ElementoCatalogoRegistradoDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
        }
    }
}
