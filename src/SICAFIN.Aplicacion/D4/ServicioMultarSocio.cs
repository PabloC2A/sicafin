using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Gobierno;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.D4;

/// <summary>
/// Comando de aplicación para multar a uno o más socios a partir de una sesión registrada y un
/// concepto de cargo vigente aprobado (<c>SCRUM-108 / CU-D4.4</c>).
/// </summary>
public sealed record MultarSocioComando(
    Guid ComandoId,
    Guid SesionId,
    Guid ConceptoId,
    IReadOnlyList<Guid> SociosIds,
    string? Causal = null,
    long? MontoBaseCentavos = null,
    string? Observacion = null);

/// <summary>Proyección de un cargo pendiente generado al multar a un socio (<c>per_cargo_socio</c>).</summary>
public sealed record CargoMultaGeneradoDto(
    Guid CargoSocioId,
    Guid SocioId,
    Guid ConceptoId,
    Guid SesionId,
    DateOnly Fecha,
    long ValorCentavos,
    long PagadoCentavos,
    string Estado);

/// <summary>Resultado persistido de la imposición de multas estatutarias por sesión (<c>CU-D4.4</c>).</summary>
public sealed record MultarSocioDto(
    Guid SesionId,
    Guid ConceptoId,
    string CodigoConcepto,
    DateOnly Fecha,
    string Causal,
    long TotalCargosCentavos,
    IReadOnlyList<CargoMultaGeneradoDto> Cargos,
    string? Observacion,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D4.4 Multar socio</c> (<c>SCRUM-108</c>):
/// valida la sesión registrada, el concepto de multa vigente y aprobado, el estado activo de cada
/// socio, el tope normativo opcional en <see cref="IParametrosVigentes"/> y crea de forma atómica e
/// idempotente un cargo pendiente en <c>per_cargo_socio</c> por cada socio multado.
/// </summary>
public sealed class ServicioMultarSocio
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D4.4</c>.</summary>
    public const string PermisoMultarSocio = "d4.multar_socio";

    /// <summary>Código de parámetro normativo opcional para limitar el valor unitario de multa.</summary>
    public const string CodigoTopeMultaSocio = "TOPE_MULTA_SOCIO";

    /// <summary>Longitud máxima permitida para la observación opcional de la multa.</summary>
    public const int LongitudMaximaObservacion = 500;

    private const string OperacionMultarSocio = "D4.MultarSocio";
    private const string TablaCargoSocio = "per_cargo_socio";
    private const string RolSecretario = "SECRETARIO";
    private const string RolAuditor = "AUDITOR";
    private const string UnidadDinero = "USD_CENTAVOS";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly ISesionRepositorio _sesiones;
    private readonly IMultaSocioRepositorio _multas;
    private readonly ISocioRepositorio _socios;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ISesionUsuarioRepositorio _sesionesUsuario;
    private readonly ISesion _sesion;

    /// <summary>Inicializa el servicio de aplicación para multar socios (<c>SCRUM-108</c>).</summary>
    public ServicioMultarSocio(
        EjecutorComandoIdempotente ejecutor,
        ISesionRepositorio sesiones,
        IMultaSocioRepositorio multas,
        ISocioRepositorio socios,
        IParametrosVigentes parametrosVigentes,
        IUsuarioAccesoRepositorio usuarios,
        ISesionUsuarioRepositorio sesionesUsuario,
        ISesion sesion)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(multas);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(sesionesUsuario);
        ArgumentNullException.ThrowIfNull(sesion);

        _ejecutor = ejecutor;
        _sesiones = sesiones;
        _multas = multas;
        _socios = socios;
        _parametrosVigentes = parametrosVigentes;
        _usuarios = usuarios;
        _sesionesUsuario = sesionesUsuario;
        _sesion = sesion;
    }

    /// <summary>Aplica multas estatutarias por sesión devolviendo <see cref="RespuestaAplicacion{T}"/>.</summary>
    public Task<RespuestaAplicacion<MultarSocioDto>> MultarParaServicio(
        MultarSocioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<MultarSocioDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico));
        }

        var huella = CalcularHuellaSolicitud(comando);
        var estrategia = new EstrategiaMultarSocio(this, comando, actor.Valor, huella);
        return _ejecutor.EjecutarParaServicio(estrategia, ct);
    }

    /// <summary>Aplica multas estatutarias por sesión devolviendo <see cref="Resultado{T}"/>.</summary>
    public async Task<Resultado<MultarSocioDto>> Multar(
        MultarSocioComando comando,
        CancellationToken ct = default) =>
        ConvertirAResultado(await MultarParaServicio(comando, ct).ConfigureAwait(false));

    private Resultado<Guid> ValidarSesionActiva() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            ? Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión con un usuario válido para registrar multas a socios.")
            : actorId;

    private async Task<Resultado> AutorizarActorEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para registrar multas a socios.");
        }

        var rolesYPermisos = await _sesionesUsuario.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal)
            && !rolesYPermisos.Roles.Contains(RolSecretario, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede registrar multas a socios.");
        }

        if (!rolesYPermisos.Roles.Contains(RolSecretario, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoMultarSocio, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Secretario vigente con el permiso d4.multar_socio puede ejecutar esta acción.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<MultarSocioDto>>> PersistirMultasAsync(
        ITransaccionUnidadDeTrabajo tx,
        MultarSocioComando comando,
        string huellaSolicitud,
        CancellationToken ct)
    {
        var validacion = PrevalidarEntrada(comando);
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        var (causal, observacionNormalizada, montoBase) = validacion.Valor;

        var fechaOperativa = await _multas.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                "E-OP-FECHA-NO-ABIERTA",
                "No existe una fecha operativa abierta para registrar multas a socios.");
        }

        var sesion = await _sesiones.ObtenerSesionPorId(tx, comando.SesionId, ct).ConfigureAwait(false);
        if (sesion is null)
        {
            return Error.Funcional("E-GOB-SESION-NO-ENCONTRADA", "La sesión de órgano indicada no existe.");
        }

        var concepto = await _multas.ObtenerConceptoCargoPorId(tx, comando.ConceptoId, ct).ConfigureAwait(false);
        if (concepto is null)
        {
            return Error.Funcional("E-GOB-CONCEPTO-NO-ENCONTRADO", "El concepto de multa indicado no existe.");
        }

        var topeRes = await ObtenerTopeMultaVigenteAsync(fechaOperativa.Value, ct).ConfigureAwait(false);
        if (topeRes.EsFallo)
        {
            return topeRes.Error;
        }

        var topeCentavos = topeRes.Valor;
        var cargosGenerados = new List<CargoSocio>(comando.SociosIds.Count);
        var totalCentavos = 0L;

        foreach (var socioId in comando.SociosIds)
        {
            var socio = await _socios.ObtenerPorId(tx, socioId, ct).ConfigureAwait(false);
            if (socio is null)
            {
                return Error.Funcional("E-GOB-SOCIO-NO-ENCONTRADO", "Uno de los socios indicados no existe.");
            }

            if (await _multas.ExisteCargoEnSesion(tx, sesion.SesionId, socio.SocioId, concepto.ConceptoId, ct)
                .ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-GOB-MULTA-DUPLICADA",
                    "Uno de los socios ya registra una multa pendiente o pagada por este concepto en la sesión indicada.");
            }

            var cargoRes = sesion.Multar(
                socio,
                concepto,
                fechaOperativa.Value,
                causal,
                montoBase);
            if (cargoRes.EsFallo)
            {
                return cargoRes.Error;
            }

            var cargo = cargoRes.Valor;
            if (topeCentavos.HasValue && cargo.Valor > topeCentavos.Value)
            {
                return Error.Funcional(
                    "E-GOB-MULTA-EXCEDE-TOPE",
                    "El valor calculado de la multa supera el tope normativo vigente configurado para la caja.");
            }

            totalCentavos = checked(totalCentavos + cargo.Valor);
            cargosGenerados.Add(cargo);
        }

        await _multas.InsertarCargos(tx, cargosGenerados, ct).ConfigureAwait(false);

        var cargosDto = cargosGenerados
            .Select(c => new CargoMultaGeneradoDto(
                c.CargoSocioId,
                c.SocioId!.Value,
                c.ConceptoId,
                c.SesionId!.Value,
                c.Fecha,
                c.Valor,
                c.Pagado,
                c.EstadoComoTexto()))
            .ToArray();

        var dto = new MultarSocioDto(
            sesion.SesionId,
            concepto.ConceptoId,
            concepto.Codigo,
            fechaOperativa.Value,
            CargoSocio.CausalComoTexto(causal),
            totalCentavos,
            cargosDto,
            observacionNormalizada,
            huellaSolicitud);

        return new SalidaComando<MultarSocioDto>(cargosGenerados[0].CargoSocioId.ToString("D"), dto);
    }

    private static Resultado<(CausalMultaSocio Causal, string? Observacion, Dinero? MontoBase)> PrevalidarEntrada(
        MultarSocioComando comando)
    {
        if (comando.SesionId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-SESION-ID", "El identificador de la sesión es obligatorio.");
        }

        if (comando.ConceptoId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-CONCEPTO-ID", "El identificador del concepto de multa es obligatorio.");
        }

        if (comando.SociosIds is null || comando.SociosIds.Count == 0)
        {
            return Error.Funcional("E-GOB-SOCIOS-REQUERIDOS", "Debe seleccionar al menos un socio para aplicar la multa.");
        }

        var vistos = new HashSet<Guid>();
        foreach (var socioId in comando.SociosIds)
        {
            if (socioId == Guid.Empty)
            {
                return Error.Funcional("E-GOB-SOCIO-REQUERIDO", "Todos los identificadores de socios deben ser válidos.");
            }

            if (!vistos.Add(socioId))
            {
                return Error.Funcional(
                    "E-GOB-SOCIO-DUPLICADO",
                    "No se puede incluir el mismo socio más de una vez en la misma solicitud de multa.");
            }
        }

        CausalMultaSocio causal;
        if (string.IsNullOrWhiteSpace(comando.Causal))
        {
            causal = CausalMultaSocio.Inasistencia;
        }
        else
        {
            var causalRes = CargoSocio.ParsearCausalMulta(comando.Causal);
            if (causalRes.EsFallo)
            {
                return causalRes.Error;
            }

            causal = causalRes.Valor;
        }

        var observacion = string.IsNullOrWhiteSpace(comando.Observacion) ? null : comando.Observacion.Trim();
        if (observacion is not null && observacion.Length > LongitudMaximaObservacion)
        {
            return Error.Funcional(
                "E-GOB-OBSERVACION-EXCEDIDA",
                "La observación de la multa no debe superar 500 caracteres.");
        }

        Dinero? montoBase = null;
        if (comando.MontoBaseCentavos is { } baseCentavos)
        {
            if (baseCentavos <= 0 || baseCentavos > ConceptoCargo.ValorMaximoCentavos)
            {
                return Error.Funcional(
                    "E-GOB-MONTO-BASE-INVALIDO",
                    "El monto base de cálculo debe ser mayor a cero centavos.");
            }

            montoBase = Dinero.DeCentavos(baseCentavos);
        }

        return (causal, observacion, montoBase);
    }

    private async Task<Resultado<long?>> ObtenerTopeMultaVigenteAsync(DateOnly fecha, CancellationToken ct)
    {
        var parametro = await _parametrosVigentes.ObtenerVigente(CodigoTopeMultaSocio, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Resultado<long?>.Exito(null);
        }

        if (!string.Equals(parametro.Unidad, UnidadDinero, StringComparison.Ordinal))
        {
            return Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"El parámetro normativo «{CodigoTopeMultaSocio}» registra la unidad «{parametro.Unidad}», incompatible con ({UnidadDinero}).");
        }

        if (parametro.Valor <= 0 || parametro.Valor > ConceptoCargo.ValorMaximoCentavos)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-INVALIDO",
                $"El parámetro normativo «{CodigoTopeMultaSocio}» registra un valor fuera de rango.");
        }

        return Resultado<long?>.Exito(parametro.Valor);
    }

    private static string CalcularHuellaSolicitud(MultarSocioComando comando)
    {
        var causalNormalizada = string.IsNullOrWhiteSpace(comando.Causal)
            ? "INASISTENCIA"
            : comando.Causal.Trim().ToUpperInvariant();
        var socios = comando.SociosIds is null
            ? string.Empty
            : string.Join(',', comando.SociosIds.Select(id => id.ToString("D")));

        var texto = string.Join(
            '|',
            comando.SesionId.ToString("D"),
            comando.ConceptoId.ToString("D"),
            causalNormalizada,
            comando.MontoBaseCentavos?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            comando.Observacion?.Trim() ?? string.Empty,
            socios);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }

    private static Resultado<T> ConvertirAResultado<T>(RespuestaAplicacion<T> respuesta)
    {
        if (respuesta.Exito)
        {
            return respuesta.Datos!;
        }

        return respuesta.Error.EsTecnico
            ? Error.Tecnico(respuesta.Error.Codigo, respuesta.Error.Mensaje)
            : Error.Funcional(respuesta.Error.Codigo, respuesta.Error.Mensaje);
    }

    private sealed class EstrategiaMultarSocio(
        ServicioMultarSocio servicio,
        MultarSocioComando comando,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<MultarSocioDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionMultarSocio;

        public string EntidadTabla => TablaCargoSocio;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<MultarSocioDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirMultasAsync(transaccion, comando, huellaSolicitud, ct);

        public Resultado<MultarSocioDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<MultarSocioDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros de multa distintos.");
        }
    }
}
