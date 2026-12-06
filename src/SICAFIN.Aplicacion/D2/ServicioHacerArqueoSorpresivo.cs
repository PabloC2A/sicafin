using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D1;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.D2;

/// <summary>Consulta de previsualización de arqueo sorpresivo sobre una caja con turno abierto (<c>CU-D2.3</c> pasos 1-3).</summary>
public sealed record ArquearSorpresivoConsulta(
    Guid? CajaId,
    Guid? TurnoId,
    IReadOnlyList<DetalleConteoEntrada> Detalles);

/// <summary>Resultado calculado del conteo físico en un arqueo sorpresivo sin alterar el turno (<c>CU-D2.3</c>).</summary>
public sealed record ArqueoSorpresivoCalculadoDto(
    Guid TurnoId,
    Guid CajaId,
    Guid CajeroId,
    DateOnly Fecha,
    long TotalSistemaCentavos,
    long TotalFisicoCentavos,
    long DiferenciaCentavos,
    string Resultado,
    bool RequiereJustificacion,
    IReadOnlyList<DetalleConteoDto> Detalles);

/// <summary>Comando idempotente para cerrar un arqueo sorpresivo con acta sin cerrar el turno (<c>CU-D2.3</c>, <c>SCRUM-52</c>).</summary>
public sealed record CerrarArqueoSorpresivoComando(
    Guid ComandoId,
    Guid? CajaId,
    Guid? TurnoId,
    IReadOnlyList<DetalleConteoEntrada> Detalles,
    Guid? TestigoId,
    string? Justificacion,
    ActaArqueoEntrada? Acta);

/// <summary>Resultado persistido de un arqueo sorpresivo cerrado (<c>tes_arqueo_caja</c> con <c>tipo = 'SORPRESIVO'</c>).</summary>
public sealed record ArqueoSorpresivoCerradoDto(
    Guid ArqueoId,
    Guid TurnoId,
    Guid CajaId,
    Guid CajeroId,
    string EstadoTurno,
    string TipoArqueo,
    DateTimeOffset FechaHoraUtc,
    long TotalSistemaCentavos,
    long TotalFisicoCentavos,
    long DiferenciaCentavos,
    string Resultado,
    Guid RealizadoPor,
    Guid TestigoId,
    Guid ArchivoId,
    string HuellaActaSha256,
    long TamanoActaBytes,
    string? Justificacion,
    IReadOnlyList<DetalleConteoDto> Detalles);

/// <summary>
/// Caso de uso <c>CU-D2.3 Hacer arqueo sorpresivo</c> (<c>SD-D2.3</c>, <c>SCRUM-52</c>):
/// exige turno <c>ABIERTO</c> (<c>R-01</c>), exige supervisor autorizado distinto del cajero del turno
/// (<c>E-TES-007</c>/<c>E-TES-011</c>), exige justificación cuando existe diferencia (<c>CA-2</c>),
/// adjunta el acta digitalizada en <c>cmp_archivo_digital</c> y cierra el arqueo sorpresivo dejando
/// el turno en estado <c>ABIERTO</c>.
/// </summary>
public sealed class ServicioHacerArqueoSorpresivo
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para arqueo sorpresivo (<c>SCRUM-52</c>).</summary>
    public const string PermisoHacerArqueoSorpresivo = "d2.hacer_arqueo_sorpresivo";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c>.</summary>
    public const string OperacionHacerArqueoSorpresivo = "D2.HacerArqueoSorpresivo";

    private const string RolSupervisor = "SUPERVISOR";
    private const string TablaArqueoCaja = "tes_arqueo_caja";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IArqueoCajaRepositorio _arqueos;
    private readonly IArchivoDigitalRepositorio _archivos;
    private readonly IAlmacenArchivoDigital _almacen;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio de arqueo sorpresivo de supervisión de caja (<c>CU-D2.3</c>).</summary>
    public ServicioHacerArqueoSorpresivo(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ITurnoCajaRepositorio turnos,
        IArqueoCajaRepositorio arqueos,
        IArchivoDigitalRepositorio archivos,
        IAlmacenArchivoDigital almacen,
        ITraductorErrores traductorErrores,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(turnos);
        ArgumentNullException.ThrowIfNull(arqueos);
        ArgumentNullException.ThrowIfNull(archivos);
        ArgumentNullException.ThrowIfNull(almacen);
        ArgumentNullException.ThrowIfNull(traductorErrores);
        ArgumentNullException.ThrowIfNull(reloj);

        _ejecutor = ejecutor;
        _unidadDeTrabajo = unidadDeTrabajo;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _turnos = turnos;
        _arqueos = arqueos;
        _archivos = archivos;
        _almacen = almacen;
        _traductorErrores = traductorErrores;
        _reloj = reloj;
    }

    /// <summary>Calcula la diferencia del conteo físico frente al saldo del sistema de la caja con turno abierto (<c>CU-D2.3</c> pasos 1-3).</summary>
    public async Task<RespuestaAplicacion<ArqueoSorpresivoCalculadoDto>> ArquearSorpresivo(
        ArquearSorpresivoConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<ArqueoSorpresivoCalculadoDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (consulta.Detalles is null || consulta.Detalles.Count == 0)
        {
            return RespuestaAplicacion.Fallo<ArqueoSorpresivoCalculadoDto>(
                "E-TES-ARQUEO-SIN-DETALLE",
                "Debe registrar al menos una denominación en el conteo del arqueo sorpresivo.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarSupervisorAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<ArqueoSorpresivoCalculadoDto>(autorizado.Error.Codigo, autorizado.Error.Mensaje);
            }

            var turnoRes = await ResolverTurnoAbiertoAsync(tx, consulta.CajaId, consulta.TurnoId, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            if (turnoRes.EsFallo)
            {
                return RespuestaAplicacion.Fallo<ArqueoSorpresivoCalculadoDto>(turnoRes.Error.Codigo, turnoRes.Error.Mensaje);
            }

            var turno = turnoRes.Valor;
            var arqueoRes = ConstruirArqueoSorpresivo(turno, consulta.Detalles, actor.Valor);
            if (arqueoRes.EsFallo)
            {
                return RespuestaAplicacion.Fallo<ArqueoSorpresivoCalculadoDto>(arqueoRes.Error.Codigo, arqueoRes.Error.Mensaje);
            }

            var arqueo = arqueoRes.Valor;
            return RespuestaAplicacion.Exito(new ArqueoSorpresivoCalculadoDto(
                turno.TurnoId,
                turno.CajaId,
                turno.CajeroId,
                turno.Fecha,
                arqueo.TotalSistema.Centavos,
                arqueo.TotalFisico.Centavos,
                arqueo.Diferencia.Centavos,
                arqueo.ResultadoComoTexto(),
                arqueo.Resultado != ResultadoArqueo.Cuadra,
                arqueo.Detalles.Select(d => new DetalleConteoDto(d.Denominacion.Centavos, d.Cantidad)).ToArray()));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var error = _traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<ArqueoSorpresivoCalculadoDto>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    /// <summary>Cierra el arqueo sorpresivo con acta digitalizada y supervisor como testigo sin cerrar el turno (<c>CU-D2.3</c> pasos 4-5).</summary>
    public async Task<RespuestaAplicacion<ArqueoSorpresivoCerradoDto>> CerrarArqueo(
        CerrarArqueoSorpresivoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<ArqueoSorpresivoCerradoDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<ArqueoSorpresivoCerradoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        if (comando.Detalles is null || comando.Detalles.Count == 0)
        {
            return RespuestaAplicacion.Fallo<ArqueoSorpresivoCerradoDto>(
                "E-TES-ARQUEO-SIN-DETALLE",
                "Debe registrar al menos una denominación en el conteo del arqueo sorpresivo.");
        }

        if (comando.Acta is null)
        {
            return RespuestaAplicacion.Fallo<ArqueoSorpresivoCerradoDto>(
                "E-TES-ARQUEO-ACTA-REQUERIDA",
                "El arqueo sorpresivo requiere adjuntar el acta firmada.");
        }

        return await _ejecutor
            .EjecutarParaServicio(new EstrategiaCerrarArqueoSorpresivo(this, comando, actor.Valor), ct)
            .ConfigureAwait(false);
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de supervisor autenticada para realizar un arqueo sorpresivo.")
            : actorId;

    private async Task<Resultado> AutorizarSupervisorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para realizar arqueos sorpresivos.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolSupervisor, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoHacerArqueoSorpresivo, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un supervisor activo con el permiso d2.hacer_arqueo_sorpresivo puede ejecutar un arqueo sorpresivo.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<TurnoCaja>> ResolverTurnoAbiertoAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? cajaId,
        Guid? turnoId,
        CancellationToken ct)
    {
        if ((cajaId is null || cajaId == Guid.Empty) && (turnoId is null || turnoId == Guid.Empty))
        {
            return Error.Funcional(
                "E-TES-CAJA-O-TURNO-REQUERIDO",
                "Indique la caja o el turno abierto sobre el que se realiza el arqueo sorpresivo.");
        }

        TurnoCaja? turno = null;
        if (turnoId is { } tid && tid != Guid.Empty)
        {
            turno = await _turnos.ObtenerPorId(tx, tid, ct).ConfigureAwait(false);
        }
        else if (cajaId is { } cid && cid != Guid.Empty)
        {
            turno = await _turnos.ObtenerTurnoAbiertoPorCaja(tx, cid, ct).ConfigureAwait(false);
        }

        if (turno is null || turno.Estado != EstadoTurno.Abierto)
        {
            return Error.Funcional(
                CodigosError.Tes001,
                "La caja no tiene un turno abierto para realizar un arqueo sorpresivo.");
        }

        if (cajaId is { } c && c != Guid.Empty && turno.CajaId != c)
        {
            return Error.Funcional(
                "E-TES-TURNO-NO-CORRESPONDE-CAJA",
                "El turno indicado no pertenece a la caja seleccionada.");
        }

        return turno;
    }

    private Resultado<ArqueoCaja> ConstruirArqueoSorpresivo(
        TurnoCaja turno,
        IReadOnlyList<DetalleConteoEntrada> detalles,
        Guid supervisorId)
    {
        var creado = ArqueoCaja.Crear(
            TipoArqueo.Sorpresivo,
            turno,
            _reloj.GetUtcNow(),
            supervisorId);
        if (creado.EsFallo)
        {
            return creado.Error;
        }

        var arqueo = creado.Valor;
        foreach (var d in detalles)
        {
            var r = arqueo.Contar(Dinero.DeCentavos(d.DenominacionCentavos), d.Cantidad);
            if (r.EsFallo)
            {
                return r.Error;
            }
        }

        return arqueo;
    }

    private async Task<Resultado<SalidaComando<ArqueoSorpresivoCerradoDto>>> EjecutarCierreEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        CerrarArqueoSorpresivoComando comando,
        Guid supervisorId,
        CancellationToken ct)
    {
        var autorizado = await AutorizarSupervisorAsync(tx, supervisorId, ct).ConfigureAwait(false);
        if (autorizado.EsFallo)
        {
            return autorizado.Error;
        }

        var turnoRes = await ResolverTurnoAbiertoAsync(tx, comando.CajaId, comando.TurnoId, ct).ConfigureAwait(false);
        if (turnoRes.EsFallo)
        {
            return turnoRes.Error;
        }

        var turno = turnoRes.Valor;
        var arqueoRes = ConstruirArqueoSorpresivo(turno, comando.Detalles, supervisorId);
        if (arqueoRes.EsFallo)
        {
            return arqueoRes.Error;
        }

        var arqueo = arqueoRes.Valor;
        var testigoId = comando.TestigoId;
        var cierreRes = arqueo.Cerrar(testigoId, comando.Justificacion, exigeTestigo: true);
        if (cierreRes.EsFallo)
        {
            return cierreRes.Error;
        }

        var testigoEfectivo = testigoId!.Value;

        var actaEntrada = comando.Acta!;
        var clasificacion = ArchivoDigital.ParsearClasificacion(actaEntrada.Clasificacion);
        if (clasificacion.EsFallo)
        {
            return clasificacion.Error;
        }

        var politicaExiste = await _arqueos.PoliticaRetencionExiste(tx, actaEntrada.PoliticaRetencionId, ct).ConfigureAwait(false);
        if (!politicaExiste)
        {
            return Error.Funcional(
                "E-AUD-POLITICA-RETENCION-NO-EXISTE",
                "La política de retención documental indicada para el acta no existe.");
        }

        var archivoRes = ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(),
            actaEntrada.NombreArchivo,
            clasificacion.Valor,
            actaEntrada.Contenido.Span,
            arqueo.FechaHoraUtc,
            supervisorId,
            actaEntrada.PoliticaRetencionId,
            actaEntrada.ConservarHasta,
            actaEntrada.HuellaSha256Esperada,
            actaEntrada.TamanoBytesDeclarado);
        if (archivoRes.EsFallo)
        {
            return archivoRes.Error;
        }

        var acta = archivoRes.Valor;
        var adjuntarRes = arqueo.AdjuntarActa(acta);
        if (adjuntarRes.EsFallo)
        {
            return adjuntarRes.Error;
        }

        await _almacen.Guardar(acta.ArchivoId, actaEntrada.Contenido, ct).ConfigureAwait(false);
        try
        {
            await _archivos.Insertar(tx, acta, ct).ConfigureAwait(false);
            await _arqueos.Insertar(tx, arqueo, ct).ConfigureAwait(false);
        }
        catch
        {
            await _almacen.EliminarSiExiste(acta.ArchivoId, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        var dto = new ArqueoSorpresivoCerradoDto(
            arqueo.ArqueoId,
            turno.TurnoId,
            turno.CajaId,
            turno.CajeroId,
            turno.EstadoComoTexto(),
            arqueo.TipoComoTexto(),
            arqueo.FechaHoraUtc,
            arqueo.TotalSistema.Centavos,
            arqueo.TotalFisico.Centavos,
            arqueo.Diferencia.Centavos,
            arqueo.ResultadoComoTexto(),
            arqueo.RealizadoPor,
            testigoEfectivo,
            acta.ArchivoId,
            acta.Huella,
            acta.TamanoBytes,
            arqueo.Justificacion,
            arqueo.Detalles.Select(d => new DetalleConteoDto(d.Denominacion.Centavos, d.Cantidad)).ToArray());

        return new SalidaComando<ArqueoSorpresivoCerradoDto>(arqueo.ArqueoId.ToString("D"), dto);
    }

    private sealed class EstrategiaCerrarArqueoSorpresivo(
        ServicioHacerArqueoSorpresivo servicio,
        CerrarArqueoSorpresivoComando comando,
        Guid supervisorId)
        : IEstrategiaComandoIdempotente<ArqueoSorpresivoCerradoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionHacerArqueoSorpresivo;
        public string EntidadTabla => TablaArqueoCaja;

        public Task<Resultado<SalidaComando<ArqueoSorpresivoCerradoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct) =>
            servicio.EjecutarCierreEnTransaccionAsync(transaccion, comando, supervisorId, ct);
    }
}
