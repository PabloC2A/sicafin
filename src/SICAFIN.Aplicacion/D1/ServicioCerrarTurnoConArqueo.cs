using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.D1;

/// <summary>Conteo de piezas por denominación monetaria en centavos (<c>CU-D1.7</c>).</summary>
public sealed record DetalleConteoEntrada(long DenominacionCentavos, int Cantidad);

/// <summary>Acta firmada digitalizada que respalda el cierre de arqueo (<c>cmp_archivo_digital</c>).</summary>
public sealed record ActaArqueoEntrada(
    string NombreArchivo,
    string Clasificacion,
    ReadOnlyMemory<byte> Contenido,
    Guid PoliticaRetencionId,
    string? HuellaSha256Esperada = null,
    long? TamanoBytesDeclarado = null,
    DateOnly? ConservarHasta = null);

/// <summary>Consulta de previsualización de arqueo sobre el turno abierto del cajero (<c>CU-D1.7</c> pasos 1-3).</summary>
public sealed record ArquearTurnoConsulta(
    Guid? TurnoId,
    IReadOnlyList<DetalleConteoEntrada> Detalles);

/// <summary>Desglose consolidado por denominación monetaria.</summary>
public sealed record DetalleConteoDto(long DenominacionCentavos, int Cantidad);

/// <summary>Resultado calculado del conteo físico frente al saldo del sistema.</summary>
public sealed record ArqueoCalculadoDto(
    Guid TurnoId,
    Guid CajaId,
    Guid CajeroId,
    DateOnly Fecha,
    long TotalSistemaCentavos,
    long TotalFisicoCentavos,
    long DiferenciaCentavos,
    string Resultado,
    bool ExigeTestigo,
    bool RequiereJustificacion,
    IReadOnlyList<DetalleConteoDto> Detalles);

/// <summary>Comando idempotente para cerrar el arqueo con acta y cerrar el turno (<c>CU-D1.7</c> pasos 4-6).</summary>
public sealed record CerrarTurnoConArqueoComando(
    Guid ComandoId,
    Guid? TurnoId,
    IReadOnlyList<DetalleConteoEntrada> Detalles,
    Guid? TestigoId,
    string? Justificacion,
    ActaArqueoEntrada? Acta);

/// <summary>Proyección persistida para devolver el mismo resultado ante reintentos idempotentes.</summary>
public sealed record TurnoCerradoConArqueoDto(
    Guid TurnoId,
    Guid CajaId,
    Guid CajeroId,
    DateOnly Fecha,
    string EstadoTurno,
    Guid ArqueoId,
    string TipoArqueo,
    DateTimeOffset FechaHoraUtc,
    long TotalSistemaCentavos,
    long TotalFisicoCentavos,
    long DiferenciaCentavos,
    string Resultado,
    Guid RealizadoPor,
    Guid? TestigoId,
    Guid ArchivoId,
    string HuellaActaSha256,
    long TamanoActaBytes,
    string? Justificacion,
    bool ExcepcionSinTestigoRegistrada,
    bool PendienteRegularizar,
    IReadOnlyList<DetalleConteoDto> Detalles);

/// <summary>
/// Calcula el arqueo de cierre y cierra el turno de caja con acta firmada e idempotencia
/// (<c>SCRUM-48</c> / <c>CU-D1.7</c>).
/// </summary>
public sealed class ServicioCerrarTurnoConArqueo(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ITraductorErrores traductorErrores,
    ITurnoCajaRepositorio turnos,
    IArqueoCajaRepositorio arqueos,
    IArchivoDigitalRepositorio archivos,
    IInstitucionRepositorio instituciones,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesiones,
    IParametrosVigentes parametros,
    ISesion sesion,
    TimeProvider reloj,
    IAlmacenArchivoDigital? almacen = null)
{
    /// <summary>Permiso requerido para arquear y cerrar el turno de caja.</summary>
    public const string PermisoCerrarTurnoConArqueo = "d1.cerrar_turno_con_arqueo";

    private const string CodigoParametroExigeTestigo = "EXIGE_TESTIGO_ARQUEO";

    /// <summary>
    /// Calcula el conteo físico por denominación frente al saldo del sistema y determina si la caja
    /// exige testigo y si la diferencia requiere justificación (<c>CU-D1.7</c> pasos 1-3).
    /// </summary>
    public async Task<RespuestaAplicacion<ArqueoCalculadoDto>> Arquear(
        ArquearTurnoConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        if (ObtenerCajeroAutenticado() is not { } cajeroId)
        {
            return RespuestaAplicacion.Fallo<ArqueoCalculadoDto>(
                "E-SEG-SESION", "Debe iniciar sesión para arquear un turno de caja.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            try
            {
                var autorizacion = await AutorizarCajero(tx, cajeroId, ct).ConfigureAwait(false);
                if (autorizacion.EsFallo)
                {
                    return FalloDesde<ArqueoCalculadoDto>(autorizacion.Error);
                }

                var turnoResultado = await ResolverTurnoAbierto(tx, cajeroId, consulta.TurnoId, ct).ConfigureAwait(false);
                if (turnoResultado.EsFallo)
                {
                    return FalloDesde<ArqueoCalculadoDto>(turnoResultado.Error);
                }

                var turno = turnoResultado.Valor;
                var arqueoResultado = ConstruirYContarArqueo(turno, cajeroId, consulta.Detalles);
                if (arqueoResultado.EsFallo)
                {
                    return FalloDesde<ArqueoCalculadoDto>(arqueoResultado.Error);
                }

                var exigeTestigo = await ResolverExigeTestigo(tx, turno.Fecha, ct).ConfigureAwait(false);
                var arqueo = arqueoResultado.Valor;
                return RespuestaAplicacion.Exito(new ArqueoCalculadoDto(
                    turno.TurnoId,
                    turno.CajaId,
                    turno.CajeroId,
                    turno.Fecha,
                    arqueo.TotalSistema.Centavos,
                    arqueo.TotalFisico.Centavos,
                    arqueo.Diferencia.Centavos,
                    arqueo.ResultadoComoTexto(),
                    exigeTestigo,
                    arqueo.Resultado != ResultadoArqueo.Cuadra,
                    arqueo.Detalles.Select(d => new DetalleConteoDto(d.Denominacion.Centavos, d.Cantidad)).ToArray()));
            }
            finally
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
            }
        }
        catch (DbException ex)
        {
            return FalloDesde<ArqueoCalculadoDto>(traductorErrores.Traducir(ex));
        }
    }

    private static RespuestaAplicacion<T> FalloDesde<T>(Error error) =>
        RespuestaAplicacion.Fallo<T>(error.Codigo, error.Mensaje, error.Tipo == TipoError.Tecnico);

    /// <summary>
    /// Cierra el arqueo con testigo (o registra excepción <c>R-05</c> en bitácora), adjunta el acta
    /// firmada y cierra el turno de forma atómica e idempotente (<c>CU-D1.7</c> pasos 4-6).
    /// </summary>
    public Task<RespuestaAplicacion<TurnoCerradoConArqueoDto>> CerrarArqueo(
        CerrarTurnoConArqueoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ObtenerCajeroAutenticado() is not { } cajeroId)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<TurnoCerradoConArqueoDto>(
                "E-SEG-SESION", "Debe iniciar sesión para cerrar un turno con arqueo."));
        }

        return ejecutor.EjecutarParaServicio(new CierreTurnoEstrategia(this, comando, cajeroId), ct);
    }

    private Guid? ObtenerCajeroAutenticado() =>
        sesion.Autenticada && !sesion.EsSistema &&
        sesion.UsuarioId is { } usuarioId && usuarioId != Guid.Empty &&
        sesion.SesionId is { } sesionId && sesionId != Guid.Empty
            ? usuarioId
            : null;

    private async Task<Resultado<Usuario>> AutorizarCajero(
        ITransaccionUnidadDeTrabajo tx,
        Guid cajeroId,
        CancellationToken ct)
    {
        var cajero = await usuarios.ObtenerPorId(tx, cajeroId, ct).ConfigureAwait(false);
        var permisos = await sesiones.ObtenerRolesYPermisos(tx, cajeroId, ct).ConfigureAwait(false);
        if (cajero is null || cajero.Estado != EstadoUsuario.Activo ||
            !permisos.Permisos.Contains(PermisoCerrarTurnoConArqueo, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Su usuario no tiene permiso para cerrar un turno de ventanilla con arqueo.");
        }

        return cajero;
    }

    private async Task<Resultado<TurnoCaja>> ResolverTurnoAbierto(
        ITransaccionUnidadDeTrabajo tx,
        Guid cajeroId,
        Guid? turnoIdSolicitado,
        CancellationToken ct)
    {
        var turnoAbierto = await turnos.ObtenerTurnoAbiertoPorCajero(tx, cajeroId, ct).ConfigureAwait(false);
        if (turnoAbierto is null)
        {
            if (turnoIdSolicitado is { } tid && tid != Guid.Empty)
            {
                var existente = await turnos.ObtenerPorId(tx, tid, ct).ConfigureAwait(false);
                if (existente is { Estado: EstadoTurno.Cerrado })
                {
                    return Error.Funcional(
                        CodigosError.Tes001,
                        "El turno está cerrado. Consulte sus movimientos y el cierre registrado.");
                }
            }

            return Error.Funcional(
                "E-TES-SIN-TURNO-ABIERTO",
                "No existe un turno abierto del cajero para realizar el arqueo y cierre.");
        }

        if (turnoIdSolicitado is { } solicitado && solicitado != Guid.Empty && solicitado != turnoAbierto.TurnoId)
        {
            var existente = await turnos.ObtenerPorId(tx, solicitado, ct).ConfigureAwait(false);
            if (existente is { Estado: EstadoTurno.Cerrado })
            {
                return Error.Funcional(
                    CodigosError.Tes001,
                    "El turno está cerrado. Consulte sus movimientos y el cierre registrado.");
            }

            return Error.Funcional(
                "E-TES-TURNO-NO-PERTENECE-CAJERO",
                "El turno indicado no corresponde al turno abierto del cajero.");
        }

        return turnoAbierto;
    }

    private async Task<bool> ResolverExigeTestigo(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var institucion = await instituciones.ObtenerUnica(tx, ct).ConfigureAwait(false);
        if (institucion is not null)
        {
            return institucion.ExigeTestigoArqueo;
        }

        var parametro = await parametros.ObtenerVigente(CodigoParametroExigeTestigo, fechaOperativa, ct).ConfigureAwait(false);
        return parametro is null || parametro.Valor != 0;
    }

    private Resultado<ArqueoCaja> ConstruirYContarArqueo(
        TurnoCaja turno,
        Guid cajeroId,
        IReadOnlyList<DetalleConteoEntrada>? detalles)
    {
        if (detalles is null || detalles.Count == 0)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-SIN-DETALLE",
                "Debe registrar al menos una denominación en el conteo del arqueo.");
        }

        var ahoraUtc = reloj.GetUtcNow().ToUniversalTime();
        var creacion = ArqueoCaja.Crear(TipoArqueo.CierreDiario, turno, ahoraUtc, cajeroId);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var arqueo = creacion.Valor;
        foreach (var detalle in detalles)
        {
            var conteo = arqueo.Contar(Dinero.DeCentavos(detalle.DenominacionCentavos), detalle.Cantidad);
            if (conteo.EsFallo)
            {
                return conteo.Error;
            }
        }

        return arqueo;
    }

    private async Task<Resultado<SalidaComando<TurnoCerradoConArqueoDto>>> PersistirCierre(
        ITransaccionUnidadDeTrabajo tx,
        CerrarTurnoConArqueoComando comando,
        Usuario cajero,
        CancellationToken ct)
    {
        var turnoResultado = await ResolverTurnoAbierto(tx, cajero.UsuarioId, comando.TurnoId, ct).ConfigureAwait(false);
        if (turnoResultado.EsFallo)
        {
            return turnoResultado.Error;
        }

        var turno = turnoResultado.Valor;
        var arqueoResultado = ConstruirYContarArqueo(turno, cajero.UsuarioId, comando.Detalles);
        if (arqueoResultado.EsFallo)
        {
            return arqueoResultado.Error;
        }

        var arqueo = arqueoResultado.Valor;
        var exigeTestigo = await ResolverExigeTestigo(tx, turno.Fecha, ct).ConfigureAwait(false);

        if (comando.TestigoId is { } testigoId && testigoId != Guid.Empty && testigoId != cajero.UsuarioId)
        {
            var testigo = await usuarios.ObtenerPorId(tx, testigoId, ct).ConfigureAwait(false);
            if (testigo is null || testigo.Estado != EstadoUsuario.Activo)
            {
                return Error.Funcional(
                    "E-TES-TESTIGO-NO-ENCONTRADO",
                    "El testigo indicado no existe o no se encuentra activo.");
            }
        }

        var cierreArqueo = arqueo.Cerrar(comando.TestigoId, comando.Justificacion, exigeTestigo);
        if (cierreArqueo.EsFallo)
        {
            return cierreArqueo.Error;
        }

        if (comando.Acta is not { } actaEntrada)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-ACTA-REQUERIDA",
                "Debe adjuntar el acta firmada del arqueo para cerrar el turno.");
        }

        var clasificacion = ArchivoDigital.ParsearClasificacion(actaEntrada.Clasificacion);
        if (clasificacion.EsFallo)
        {
            return clasificacion.Error;
        }

        if (almacen is null)
        {
            return Error.Tecnico(
                "E-CMP-ALMACEN-NO-CONFIGURADO",
                "El almacén binario de archivos digitales no está configurado en el servicio.");
        }

        if (!await arqueos.PoliticaRetencionExiste(tx, actaEntrada.PoliticaRetencionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CMP-POLITICA-NO-ENCONTRADA",
                "La política de retención documental indicada no existe.");
        }

        var actaResultado = ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(),
            actaEntrada.NombreArchivo,
            clasificacion.Valor,
            actaEntrada.Contenido.Span,
            arqueo.FechaHoraUtc,
            cajero.UsuarioId,
            actaEntrada.PoliticaRetencionId,
            actaEntrada.ConservarHasta,
            actaEntrada.HuellaSha256Esperada,
            actaEntrada.TamanoBytesDeclarado);
        if (actaResultado.EsFallo)
        {
            return actaResultado.Error;
        }

        var acta = actaResultado.Valor;
        var adjunto = arqueo.AdjuntarActa(acta);
        if (adjunto.EsFallo)
        {
            return adjunto.Error;
        }

        var cierreTurno = turno.Cerrar(arqueo);
        if (cierreTurno.EsFallo)
        {
            return cierreTurno.Error;
        }

        await almacen.Guardar(acta.ArchivoId, actaEntrada.Contenido, ct).ConfigureAwait(false);
        try
        {
            await archivos.Insertar(tx, acta, ct).ConfigureAwait(false);
            await arqueos.Insertar(tx, arqueo, ct).ConfigureAwait(false);

            if (arqueo.ExcepcionSinTestigo)
            {
                await arqueos.RegistrarExcepcionSinTestigoEnBitacora(
                    tx,
                    arqueo.ArqueoId,
                    cajero.UsuarioId,
                    turno.Fecha,
                    arqueo.FechaHoraUtc,
                    arqueo.JustificacionExcepcionSinTestigo!,
                    ct).ConfigureAwait(false);
            }

            await turnos.Cerrar(tx, turno, ct).ConfigureAwait(false);
        }
        catch
        {
            await almacen.EliminarSiExiste(acta.ArchivoId, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        var dto = new TurnoCerradoConArqueoDto(
            turno.TurnoId,
            turno.CajaId,
            turno.CajeroId,
            turno.Fecha,
            turno.EstadoComoTexto(),
            arqueo.ArqueoId,
            arqueo.TipoComoTexto(),
            arqueo.FechaHoraUtc,
            arqueo.TotalSistema.Centavos,
            arqueo.TotalFisico.Centavos,
            arqueo.Diferencia.Centavos,
            arqueo.ResultadoComoTexto(),
            arqueo.RealizadoPor,
            arqueo.TestigoId,
            acta.ArchivoId,
            acta.Huella,
            acta.TamanoBytes,
            arqueo.Justificacion,
            arqueo.ExcepcionSinTestigo,
            arqueo.PendienteRegularizar,
            arqueo.Detalles.Select(d => new DetalleConteoDto(d.Denominacion.Centavos, d.Cantidad)).ToArray());

        return new SalidaComando<TurnoCerradoConArqueoDto>(arqueo.ArqueoId.ToString("D"), dto);
    }

    private sealed class CierreTurnoEstrategia(
        ServicioCerrarTurnoConArqueo servicio,
        CerrarTurnoConArqueoComando comando,
        Guid cajeroId) : IEstrategiaComandoIdempotente<TurnoCerradoConArqueoDto>
    {
        private Usuario? _cajero;

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D1.CerrarTurnoConArqueo";

        public string EntidadTabla => "tes_arqueo_caja";

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar => AutorizarAsync;

        public Task<Resultado<SalidaComando<TurnoCerradoConArqueoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            _cajero is { } cajero
                ? servicio.PersistirCierre(transaccion, comando, cajero, ct)
                : Task.FromResult<Resultado<SalidaComando<TurnoCerradoConArqueoDto>>>(
                    Error.Funcional("E-SEG-PERMISO-DENEGADO", "El cajero no está autorizado para cerrar el turno."));

        private async Task<Resultado> AutorizarAsync(ITransaccionUnidadDeTrabajo tx, CancellationToken ct)
        {
            var autorizacion = await servicio.AutorizarCajero(tx, cajeroId, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return autorizacion.Error;
            }

            _cajero = autorizacion.Valor;
            return Resultado.Exito();
        }
    }
}
