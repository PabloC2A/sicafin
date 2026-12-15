using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;


namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>
/// Datos de entrada libres de dominio para crear o actualizar una caja operativa en <c>tes_caja</c>
/// . Si <see cref="CajaId"/> es nulo o vacío, se crea un nuevo registro.
/// </summary>
public sealed record CajaEntrada(
    Guid? CajaId,
    Guid OficinaId,
    string Tipo,
    long LimiteEfectivoCentavos);

/// <summary>
/// Datos de entrada libres de dominio para configurar un tipo de transacción del catálogo
/// (<c>tes_tipo_transaccion</c>). La elegibilidad normativa no es una entrada: la
/// resuelve el servidor desde el catálogo, que es cerrado (<c>Art. 316</c>); por ello un
/// <see cref="TipoId"/> nulo o vacío se rechaza.
/// </summary>
public sealed record TipoTransaccionEntrada(
    Guid? TipoId,
    string Codigo,
    string Modulo,
    string Naturaleza,
    bool AfectaEfectivo,
    bool RequiereDobleFirma,
    long MontoDobleFirmaCentavos);

/// <summary>Comando transaccional para configurar cajas, fondos y tipos de transacción vigentes.</summary>
public sealed record ConfigurarCajasYTiposComando(
    Guid ComandoId,
    IReadOnlyList<CajaEntrada> Cajas,
    IReadOnlyList<TipoTransaccionEntrada> TiposTransaccion);

/// <summary>Consulta de cajas y tipos de transacción vigentes, filtrable por oficina y habilitación normativa.</summary>
public sealed record ListarCajasYTiposConsulta(
    Guid? OficinaId = null,
    bool SoloPermitidosNorma = false);

/// <summary>Proyección libre de dominio de <see cref="Caja"/>.</summary>
public sealed record CajaDto(
    Guid CajaId,
    Guid OficinaId,
    string Tipo,
    long LimiteEfectivoCentavos);

/// <summary>Proyección libre de dominio de <see cref="TipoTransaccion"/>.</summary>
public sealed record TipoTransaccionDto(
    Guid TipoId,
    string Codigo,
    string Modulo,
    string Naturaleza,
    bool AfectaEfectivo,
    bool PermitidaNorma,
    bool RequiereDobleFirma,
    long MontoDobleFirmaCentavos);

/// <summary>Resultado consolidado de configuración o consulta de cajas y tipos de transacción.</summary>
public sealed record ConfiguracionCajasYTiposDto(
    IReadOnlyList<CajaDto> Cajas,
    IReadOnlyList<TipoTransaccionDto> TiposTransaccion);

/// <summary>Respuesta libre de dominio para adaptadores de transporte de cajas y tipos de transacción.</summary>
public sealed record RespuestaServicioCajasYTipos<T>(
    bool Exito,
    T? Datos,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>
/// Caso de uso Configurar cajas y tipos de transacción:
/// registra y actualiza cajas y fondos (<c>S-06</c>) y configura los tipos de transacción permitidos
/// del catálogo con sus reglas de doble firma (<c>R-03</c>), en una única transacción <c>BEGIN IMMEDIATE</c>.
/// </summary>
public sealed class ServicioConfigurarCajasYTiposDeTransaccion
{
    /// <summary>Código del permiso funcional asignado al caso de uso.</summary>
    public const string PermisoConfigurarCajasYTiposDeTransaccion = "d13.configurar_cajas_y_tipos_de_transaccion";

    private const string OperacionConfigurar = "D13.ConfigurarCajasYTiposTransaccion";
    private const string TablaCaja = "tes_caja";
    private const string TablaTipoTransaccion = "tes_tipo_transaccion";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ICajaRepositorio _cajas;
    private readonly ITipoTransaccionRepositorio _tiposTransaccion;
    private readonly IInstitucionRepositorio _instituciones;
    private readonly IOficinaRepositorio _oficinas;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ISesion _sesion;
    private readonly ITraductorErrores _traductorErrores;

    /// <summary>Inicializa el servicio de configuración de cajas y tipos de transacción.</summary>
    public ServicioConfigurarCajasYTiposDeTransaccion(
        IUnidadDeTrabajo unidadDeTrabajo,
        ICajaRepositorio cajas,
        ITipoTransaccionRepositorio tiposTransaccion,
        IInstitucionRepositorio instituciones,
        IOficinaRepositorio oficinas,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        ITraductorErrores traductorErrores)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(cajas);
        ArgumentNullException.ThrowIfNull(tiposTransaccion);
        ArgumentNullException.ThrowIfNull(instituciones);
        ArgumentNullException.ThrowIfNull(oficinas);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _unidadDeTrabajo = unidadDeTrabajo;
        _cajas = cajas;
        _tiposTransaccion = tiposTransaccion;
        _instituciones = instituciones;
        _oficinas = oficinas;
        _sesiones = sesiones;
        _sesion = sesion;
        _traductorErrores = traductorErrores;
    }

    /// <summary>Ejecuta <see cref="ConfigurarCajas"/> devolviendo un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaServicioCajasYTipos<ConfiguracionCajasYTiposDto>> ConfigurarCajasParaServicio(
        ConfigurarCajasYTiposComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await ConfigurarCajas(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="ListarCajasYTipos"/> devolviendo un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaServicioCajasYTipos<ConfiguracionCajasYTiposDto>> ListarCajasYTiposParaServicio(
        ListarCajasYTiposConsulta? consulta = null,
        CancellationToken ct = default) =>
        AplanarRespuesta(await ListarCajasYTipos(consulta, ct).ConfigureAwait(false));

    /// <summary>
    /// Registra y actualiza cajas y tipos de transacción en una sola unidad de trabajo idempotente
    /// (<c>ServicioConfigurarCajasYTiposDeTransaccion.configurarCajas</c>).
    /// </summary>
    public async Task<Resultado<ConfiguracionCajasYTiposDto>> ConfigurarCajas(
        ConfigurarCajasYTiposComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var entradaValidada = ValidarComandoYSesion(comando);
        if (entradaValidada.EsFallo)
        {
            return entradaValidada.Error;
        }

        var (actorId, cajasEntrada, tiposEntrada) = entradaValidada.Valor;
        var huella = CalcularHuella(cajasEntrada, tiposEntrada);

        try
        {
            return await EjecutarConfiguracionEnTransaccionAsync(
                comando.ComandoId,
                actorId,
                cajasEntrada,
                tiposEntrada,
                huella,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Lista cajas y tipos de transacción registrados aplicando los filtros opcionales.</summary>
    public async Task<Resultado<ConfiguracionCajasYTiposDto>> ListarCajasYTipos(
        ListarCajasYTiposConsulta? consulta = null,
        CancellationToken ct = default)
    {
        var sesionActiva = ValidarSesionActiva();
        if (sesionActiva.EsFallo)
        {
            return sesionActiva.Error;
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionLecturaCatalogoAsync(tx, sesionActiva.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var oficinaFiltro = consulta?.OficinaId is { } oid && oid != Guid.Empty ? oid : (Guid?)null;
            var soloPermitidos = consulta?.SoloPermitidosNorma ?? false;

            var cajas = await _cajas.Listar(tx, oficinaFiltro, ct).ConfigureAwait(false);
            var tipos = await _tiposTransaccion.Listar(tx, soloPermitidos, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            return new ConfiguracionCajasYTiposDto(
                cajas.Select(MapearCaja).ToArray(),
                tipos.Select(MapearTipo).ToArray());
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    private async Task<Resultado<ConfiguracionCajasYTiposDto>> EjecutarConfiguracionEnTransaccionAsync(
        Guid comandoId,
        Guid actorId,
        IReadOnlyList<CajaEntrada> cajasEntrada,
        IReadOnlyList<TipoTransaccionEntrada> tiposEntrada,
        string huella,
        CancellationToken ct)
    {
        await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

        var precondicion = await ValidarPrecondicionesTransaccionAsync(tx, comandoId, actorId, huella, ct).ConfigureAwait(false);
        if (precondicion.EsFallo)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return precondicion.Error;
        }

        if (precondicion.Valor is { } respuestaPrevia)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return respuestaPrevia;
        }

        return await PersistirLoteYConfirmarAsync(tx, comandoId, cajasEntrada, tiposEntrada, huella, ct)
            .ConfigureAwait(false);
    }

    private async Task<Resultado<ConfiguracionCajasYTiposDto?>> ValidarPrecondicionesTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid comandoId,
        Guid actorId,
        string huella,
        CancellationToken ct)
    {
        var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
        if (autorizado.EsFallo)
        {
            return autorizado.Error;
        }

        var previo = await tx.YaProcesado(comandoId, OperacionConfigurar, entidadTablaEsperada: null, ct).ConfigureAwait(false);
        if (previo.EsFallo)
        {
            return previo.Error;
        }

        if (previo.Valor is { } existente)
        {
            var resuelto = ResolverIdempotencia(existente, huella);
            return resuelto.EsFallo ? resuelto.Error : (ConfiguracionCajasYTiposDto?)resuelto.Valor;
        }

        if (await _instituciones.ObtenerUnica(tx, ct).ConfigureAwait(false) is null)
        {
            return Error.Funcional(
                "E-REG-INSTITUCION-NO-CONFIGURADA",
                "Debe configurar la institución y su oficina antes de configurar cajas y tipos de transacción.");
        }

        return (ConfiguracionCajasYTiposDto?)null;
    }

    private async Task<Resultado<ConfiguracionCajasYTiposDto>> PersistirLoteYConfirmarAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid comandoId,
        IReadOnlyList<CajaEntrada> cajasEntrada,
        IReadOnlyList<TipoTransaccionEntrada> tiposEntrada,
        string huella,
        CancellationToken ct)
    {
        var cajasProcesadas = await ProcesarCajasAsync(tx, cajasEntrada, ct).ConfigureAwait(false);
        if (cajasProcesadas.EsFallo)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return cajasProcesadas.Error;
        }

        var tiposProcesados = await ProcesarTiposAsync(tx, tiposEntrada, ct).ConfigureAwait(false);
        if (tiposProcesados.EsFallo)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return tiposProcesados.Error;
        }

        var dto = new ConfiguracionCajasYTiposDto(
            cajasProcesadas.Valor.Select(MapearCaja).ToArray(),
            tiposProcesados.Valor.Select(MapearTipo).ToArray());

        var entidadTabla = dto.Cajas.Count > 0 ? TablaCaja : TablaTipoTransaccion;
        var registroId = dto.Cajas.Count > 0 ? dto.Cajas[0].CajaId.ToString("D") : dto.TiposTransaccion[0].TipoId.ToString("D");

        var confirmado = await tx.Confirmar(
            comandoId, OperacionConfigurar, entidadTabla, registroId, new RegistroIdempotencia(huella, dto), ct)
            .ConfigureAwait(false);

        return confirmado.EsFallo ? confirmado.Error : dto;
    }

    private async Task<Resultado<IReadOnlyList<Caja>>> ProcesarCajasAsync(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<CajaEntrada> entradas,
        CancellationToken ct)
    {
        var resultado = new List<Caja>(entradas.Count);
        var oficinasValidadas = new HashSet<Guid>();

        foreach (var entrada in entradas)
        {
            var procesada = await ProcesarUnaCajaAsync(tx, entrada, oficinasValidadas, ct).ConfigureAwait(false);
            if (procesada.EsFallo)
            {
                return procesada.Error;
            }

            resultado.Add(procesada.Valor);
        }

        return resultado;
    }

    private async Task<Resultado<Caja>> ProcesarUnaCajaAsync(
        ITransaccionUnidadDeTrabajo tx,
        CajaEntrada entrada,
        HashSet<Guid> oficinasValidadas,
        CancellationToken ct)
    {
        if (entrada.OficinaId == Guid.Empty)
        {
            return Error.Funcional("E-TES-CAJA-OFICINA-INVALIDA", "La caja debe asociarse a una oficina válida.");
        }

        if (!oficinasValidadas.Contains(entrada.OficinaId))
        {
            if (await _oficinas.ObtenerPorId(tx, entrada.OficinaId, ct).ConfigureAwait(false) is null)
            {
                return Error.Funcional("E-REG-OFICINA-NO-ENCONTRADA", "La oficina indicada para la caja no existe.");
            }

            oficinasValidadas.Add(entrada.OficinaId);
        }

        var tipo = Caja.ParsearTipo(entrada.Tipo);
        if (tipo.EsFallo)
        {
            return tipo.Error;
        }

        var limite = Dinero.DeCentavos(entrada.LimiteEfectivoCentavos);
        return entrada.CajaId is { } cajaId && cajaId != Guid.Empty
            ? await ActualizarCajaAsync(tx, cajaId, entrada.OficinaId, tipo.Valor, limite, ct).ConfigureAwait(false)
            : await InsertarCajaAsync(tx, entrada.OficinaId, tipo.Valor, limite, ct).ConfigureAwait(false);
    }

    private async Task<Resultado<Caja>> InsertarCajaAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid oficinaId,
        TipoCaja tipo,
        Dinero limite,
        CancellationToken ct)
    {
        var creacion = Caja.Crear(Guid.CreateVersion7(), oficinaId, tipo, limite);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        await _cajas.Insertar(tx, creacion.Valor, ct).ConfigureAwait(false);
        return creacion.Valor;
    }

    private async Task<Resultado<Caja>> ActualizarCajaAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid cajaId,
        Guid oficinaId,
        TipoCaja tipo,
        Dinero limite,
        CancellationToken ct)
    {
        var existente = await _cajas.ObtenerPorId(tx, cajaId, ct).ConfigureAwait(false);
        if (existente is null)
        {
            return Error.Funcional("E-TES-CAJA-NO-ENCONTRADA", "La caja indicada para actualización no existe.");
        }

        var actualizacion = existente.Actualizar(oficinaId, tipo, limite);
        if (actualizacion.EsFallo)
        {
            return actualizacion.Error;
        }

        await _cajas.Actualizar(tx, existente, ct).ConfigureAwait(false);
        return existente;
    }

    private async Task<Resultado<IReadOnlyList<TipoTransaccion>>> ProcesarTiposAsync(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<TipoTransaccionEntrada> entradas,
        CancellationToken ct)
    {
        var resultado = new List<TipoTransaccion>(entradas.Count);

        foreach (var entrada in entradas)
        {
            var procesado = await ProcesarUnTipoAsync(tx, entrada, ct).ConfigureAwait(false);
            if (procesado.EsFallo)
            {
                return procesado.Error;
            }

            resultado.Add(procesado.Valor);
        }

        return resultado;
    }

    private async Task<Resultado<TipoTransaccion>> ProcesarUnTipoAsync(
        ITransaccionUnidadDeTrabajo tx,
        TipoTransaccionEntrada entrada,
        CancellationToken ct)
    {
        if (entrada.TipoId is not { } tipoId || tipoId == Guid.Empty)
        {
            return Error.Funcional(
                TipoTransaccion.CodigoNoPermitido,
                "El catálogo de tipos de transacción es cerrado según la normativa vigente: solo puede configurar un tipo permitido ya registrado.");
        }

        var modulo = TipoTransaccion.ParsearModulo(entrada.Modulo);
        if (modulo.EsFallo)
        {
            return modulo.Error;
        }

        var naturaleza = TipoTransaccion.ParsearNaturaleza(entrada.Naturaleza);
        if (naturaleza.EsFallo)
        {
            return naturaleza.Error;
        }

        var existente = await _tiposTransaccion.ObtenerPorId(tx, tipoId, ct).ConfigureAwait(false);
        if (existente is null)
        {
            return Error.Funcional("E-TES-TIPO-NO-ENCONTRADO", "El tipo de transacción indicado para actualización no existe.");
        }

        var actualizacion = existente.Actualizar(
            entrada.Codigo,
            modulo.Valor,
            naturaleza.Valor,
            entrada.AfectaEfectivo,
            entrada.RequiereDobleFirma,
            Dinero.DeCentavos(entrada.MontoDobleFirmaCentavos));
        if (actualizacion.EsFallo)
        {
            return actualizacion.Error;
        }

        await _tiposTransaccion.Actualizar(tx, existente, ct).ConfigureAwait(false);
        return existente;
    }

    private Resultado<(Guid ActorId, IReadOnlyList<CajaEntrada> Cajas, IReadOnlyList<TipoTransaccionEntrada> Tipos)> ValidarComandoYSesion(
        ConfigurarCajasYTiposComando comando)
    {
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        var sesionActiva = ValidarSesionActiva();
        if (sesionActiva.EsFallo)
        {
            return sesionActiva.Error;
        }

        var cajas = comando.Cajas ?? [];
        var tipos = comando.TiposTransaccion ?? [];
        if (cajas.Count == 0 && tipos.Count == 0)
        {
            return Error.Funcional("E-TES-CONFIGURACION-VACIA", "Debe incluir al menos una caja o un tipo de transacción en la solicitud.");
        }

        if (cajas.Any(static c => c is null) || tipos.Any(static t => t is null))
        {
            return Error.Funcional("E-TES-CONFIGURACION-INVALIDA", "Los elementos de cajas y tipos de transacción no pueden ser nulos.");
        }

        var validacionLote = ValidarDuplicadosEnLote(cajas, tipos);
        return validacionLote.EsFallo ? validacionLote.Error : (sesionActiva.Valor, cajas, tipos);
    }

    private static Resultado ValidarDuplicadosEnLote(
        IReadOnlyList<CajaEntrada> cajas,
        IReadOnlyList<TipoTransaccionEntrada> tipos)
    {
        var idsCaja = new HashSet<Guid>();
        foreach (var caja in cajas)
        {
            if (caja.CajaId is { } id && id != Guid.Empty && !idsCaja.Add(id))
            {
                return Error.Funcional("E-TES-CAJA-DUPLICADA", "No se permite repetir el mismo identificador de caja en el lote.");
            }
        }

        var idsTipo = new HashSet<Guid>();
        var codigosTipo = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tipo in tipos)
        {
            if (tipo.TipoId is { } id && id != Guid.Empty && !idsTipo.Add(id))
            {
                return Error.Funcional("E-TES-TIPO-DUPLICADO", "No se permite repetir el mismo identificador de tipo en el lote.");
            }

            var codigoNorm = (tipo.Codigo ?? string.Empty).Trim().ToUpperInvariant();
            if (codigoNorm.Length > 0 && !codigosTipo.Add(codigoNorm))
            {
                return Error.Funcional(
                    "E-TES-TIPO-CODIGO-DUPLICADO",
                    $"El código de tipo de transacción '{codigoNorm}' está duplicado en la solicitud.");
            }
        }

        return Resultado.Exito();
    }

    private Resultado<Guid> ValidarSesionActiva() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión humana autenticada de administrador para configurar cajas y tipos de transacción.")
            : actorId;

    private async Task<Resultado> VerificarAutorizacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var esAdministrador = rolesYPermisos.Roles.Contains(Rol.NombreAdministradorSistema, StringComparer.Ordinal);
        var esAuditor = rolesYPermisos.Roles.Contains(Rol.NombreAuditor, StringComparer.Ordinal);
        var tienePermiso = rolesYPermisos.Permisos.Contains(PermisoConfigurarCajasYTiposDeTransaccion, StringComparer.Ordinal);

        if (!esAdministrador || esAuditor || !tienePermiso)
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un administrador del sistema autorizado con el permiso d13.configurar_cajas_y_tipos_de_transaccion puede configurar cajas y tipos de transacción.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado> VerificarAutorizacionLecturaCatalogoAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var autorizado = rolesYPermisos.Roles.Contains(Rol.NombreAdministradorSistema, StringComparer.Ordinal)
            || rolesYPermisos.Roles.Contains(Rol.NombreAuditor, StringComparer.Ordinal)
            || rolesYPermisos.Permisos.Any(static p =>
                p.StartsWith("d1.", StringComparison.Ordinal)
                || p.StartsWith("d2.", StringComparison.Ordinal)
                || p.StartsWith("d9.", StringComparison.Ordinal)
                || p.StartsWith("d13.", StringComparison.Ordinal)
                || p.StartsWith("d14.", StringComparison.Ordinal)
                || p.StartsWith("caja.", StringComparison.Ordinal)
                || p.StartsWith("tesoreria.", StringComparison.Ordinal)
                || p.StartsWith("recaudacion.", StringComparison.Ordinal)
                || p.StartsWith("auditoria.", StringComparison.Ordinal)
                || p.StartsWith("seguridad.", StringComparison.Ordinal));

        return autorizado
            ? Resultado.Exito()
            : Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "No cuenta con permiso vigente para consultar el catálogo de cajas y tipos de transacción.");
    }

    private static Resultado<ConfiguracionCajasYTiposDto> ResolverIdempotencia(
        ComandoProcesado existente,
        string huellaSolicitud)
    {
        var registro = existente.Como<RegistroIdempotencia>();
        return string.Equals(registro.Huella, huellaSolicitud, StringComparison.Ordinal)
            ? registro.Respuesta
            : Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado para configurar cajas o tipos distintos.");
    }

    private static string CalcularHuella(
        IReadOnlyList<CajaEntrada> cajas,
        IReadOnlyList<TipoTransaccionEntrada> tipos)
    {
        var canonico = new
        {
            Cajas = cajas.Select(static c => new
            {
                CajaId = c.CajaId is { } cid && cid != Guid.Empty ? cid.ToString("D") : string.Empty,
                OficinaId = c.OficinaId.ToString("D"),
                Tipo = (c.Tipo ?? string.Empty).Trim().ToUpperInvariant(),
                c.LimiteEfectivoCentavos,
            }).ToArray(),
            Tipos = tipos.Select(static t => new
            {
                TipoId = t.TipoId is { } tid && tid != Guid.Empty ? tid.ToString("D") : string.Empty,
                Codigo = (t.Codigo ?? string.Empty).Trim().ToUpperInvariant(),
                Modulo = (t.Modulo ?? string.Empty).Trim().ToUpperInvariant(),
                Naturaleza = NormalizarNaturalezaHuella(t.Naturaleza),
                t.AfectaEfectivo,
                t.RequiereDobleFirma,
                t.MontoDobleFirmaCentavos,
            }).ToArray(),
        };

        var json = JsonSerializer.Serialize(canonico);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private static string NormalizarNaturalezaHuella(string? naturaleza) =>
        (naturaleza ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "INGRESO" => "I",
            "EGRESO" => "E",
            var otro => otro,
        };

    private static CajaDto MapearCaja(Caja caja) => new(
        caja.CajaId,
        caja.OficinaId,
        caja.TipoComoTexto(),
        caja.LimiteEfectivo.Centavos);

    private static TipoTransaccionDto MapearTipo(TipoTransaccion tipo) => new(
        tipo.TipoId,
        tipo.Codigo,
        tipo.ModuloComoTexto(),
        tipo.NaturalezaComoTexto(),
        tipo.AfectaEfectivo,
        tipo.PermitidaNorma,
        tipo.RequiereDobleFirma,
        tipo.MontoDobleFirma.Centavos);

    private static RespuestaServicioCajasYTipos<T> AplanarRespuesta<T>(Resultado<T> resultado) =>
        resultado.EsExito
            ? new RespuestaServicioCajasYTipos<T>(true, resultado.Valor, null, null, false)
            : new RespuestaServicioCajasYTipos<T>(
                false,
                default,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);

    private sealed record RegistroIdempotencia(string Huella, ConfiguracionCajasYTiposDto Respuesta);
}
