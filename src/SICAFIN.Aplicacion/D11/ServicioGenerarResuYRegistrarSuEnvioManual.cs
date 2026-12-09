using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;


namespace SICAFIN.Aplicacion.D11;

/// <summary>
/// Comando idempotente para generar la emisión mensual del RESU o constancia <c>NO RESU</c>,
/// o reemplazar una emisión anterior (<c>CU-D11.4</c>, <c>SCRUM-79</c>).
/// </summary>
public sealed record GenerarResuComando(
    Guid ComandoId,
    Guid PeriodoContableId,
    Guid? ReemplazaEmisionId = null);

/// <summary>
/// Comando idempotente para registrar la subida manual del RESU / constancia <c>NO RESU</c>
/// al portal de la UAFE y su acuse de recibo o rechazo (<c>CU-D11.4</c>, <c>SCRUM-79</c>, <c>DEC-43</c>).
/// </summary>
public sealed record RegistrarEnvioResuComando(
    Guid ComandoId,
    Guid ReporteEmitidoId,
    DateOnly FechaEnvio,
    string? AcuseRecibo = null,
    bool Rechazado = false,
    Guid? AcuseArchivoId = null);

/// <summary>Consulta de solo lectura para listar emisiones RESU / NO RESU bajo reserva legal (<c>CA-11</c>, <c>DEC-103</c>).</summary>
public sealed record ConsultarReportesResuConsulta(
    string? Estado = null,
    int Limite = 200);

/// <summary>Renglón de operación incluido en un reporte RESU (solo primitivos; <c>long</c> centavos).</summary>
public sealed record LineaResuDto(
    int Linea,
    Guid TransaccionId,
    Guid SocioId,
    long ValorCentavos,
    long UmbralAplicadoCentavos);

/// <summary>Resultado confirmado de generar un RESU/NO RESU o registrar su envío manual (<c>SCRUM-79</c>).</summary>
public sealed record ReporteResuDto(
    Guid ReporteEmitidoId,
    Guid PeriodoContableId,
    int Anio,
    int Mes,
    DateOnly FechaCorte,
    int Version,
    Guid? ReemplazaEmisionId,
    bool EsNoResu,
    string Estado,
    int Registros,
    long TotalReportadoCentavos,
    long UmbralResuCentavos,
    int DiasAcumuladoUmbral,
    DateOnly FechaLimitePresentacion,
    DateOnly? FechaLimiteCorreccion,
    DateOnly? FechaLimiteReemplazo,
    DateTimeOffset? EnviadoUtc,
    string? AcuseRecibo,
    bool? DentroDePlazo,
    string ModoEnvio,
    string NombreArchivoSugerido,
    string Sha256Archivo,
    string ContenidoArchivo,
    IReadOnlyList<LineaResuDto> Lineas,
    string Huella);

/// <summary>Resumen de solo lectura de una emisión RESU / NO RESU para el oficial o auditor (<c>CA-11</c>).</summary>
public sealed record ReporteResuResumenDto(
    Guid ReporteEmitidoId,
    Guid PeriodoContableId,
    DateOnly FechaCorte,
    int Version,
    Guid? ReemplazaEmisionId,
    bool EsNoResu,
    string Estado,
    int Registros,
    DateTimeOffset? EnviadoUtc,
    string? AcuseRecibo,
    string ModoEnvio);

/// <summary>
/// Caso de uso <c>CU-D11.4 Generar RESU y registrar su envío manual</c> (<c>SD-D11.4</c>, <c>SCRUM-79</c>):
/// acumula operaciones vigentes por socio en <c>DIAS_ACUMULADO_UMBRAL</c> frente a <c>UMBRAL_RESU</c>,
/// genera la emisión RESU o la constancia <c>NO RESU</c>, calcula plazos parametrizados con días hábiles
/// y registra el envío manual y acuse/rechazo sin conexión a la UAFE (<c>DEC-43</c>, <c>DEC-92</c>, <c>DEC-103</c>).
/// </summary>
public sealed class ServicioGenerarResuYRegistrarSuEnvioManual(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IReporteResuRepositorio reportesResu,
    IParametrosVigentes parametrosVigentes,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores,
    TimeProvider? reloj = null)
{
    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;
    public const string RolOficialCumplimiento = "OFICIAL_CUMPLIMIENTO";
    public const string RolAuditor = "AUDITOR";
    public const string PermisoGenerarResu = "d11.generar_resu_y_registrar_su_envio_manual";

    public const string OperacionGenerarResu = "D11.GenerarResu";
    public const string OperacionRegistrarEnvioResu = "D11.RegistrarEnvioResu";

    public const string CodigoErrorAuditorSoloLectura = "E-SEG-AUDITOR-SOLO-LECTURA";
    public const string CodigoErrorPermiso = "E-SEG-PERMISO";
    public const string CodigoErrorSesion = "E-SEG-SESION";
    public const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    public const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    public const string CodigoErrorPeriodoNoEncontrado = "E-PLA-RESU-PERIODO-NO-ENCONTRADO";
    public const string CodigoErrorCatalogo = "E-PLA-RESU-CATALOGO";
    public const string CodigoErrorResuNoEncontrado = "E-PLA-RESU-NO-ENCONTRADO";
    public const string CodigoErrorResuDuplicado = "E-PLA-RESU-DUPLICADO";

    private const string TablaReporteEmitido = "rep_reporte_emitido";

    /// <summary>Genera el RESU o constancia NO RESU de un mes cerrado, o reemplaza una emisión anterior (CA-1..CA-5).</summary>
    public Task<Resultado<ReporteResuDto>> GenerarResu(
        GenerarResuComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaGenerar(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<ReporteResuDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<ReporteResuDto>> GenerarResuParaServicio(
        GenerarResuComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaGenerar(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<ReporteResuDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Registra la subida manual al portal UAFE y, si se provee, el acuse de recibo o rechazo (CA-1, CA-4, CA-6).</summary>
    public Task<Resultado<ReporteResuDto>> RegistrarEnvioResu(
        RegistrarEnvioResuComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRegistrarEnvio(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<ReporteResuDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<ReporteResuDto>> RegistrarEnvioResuParaServicio(
        RegistrarEnvioResuComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRegistrarEnvio(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<ReporteResuDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Consulta de solo lectura de emisiones RESU/NO RESU bajo reserva legal (CA-11, DEC-103).</summary>
    public async Task<Resultado<IReadOnlyList<ReporteResuResumenDto>>> ConsultarReportesResu(
        ConsultarReportesResuConsulta? consulta = null,
        CancellationToken ct = default)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        var filtro = consulta ?? new ConsultarReportesResuConsulta();

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarLectura(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var catalogo = await reportesResu.ObtenerCatalogoResu(tx, ct).ConfigureAwait(false);
            if (catalogo is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(CodigoErrorCatalogo, "No existe el catálogo normativo RESU/NO_RESU configurado.");
            }

            var estadoFiltro = string.IsNullOrWhiteSpace(filtro.Estado)
                ? null
                : filtro.Estado.Trim().ToUpperInvariant();
            var lista = await reportesResu.Listar(tx, catalogo.EstructuraResuId, estadoFiltro, filtro.Limite, ct)
                .ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            IReadOnlyList<ReporteResuResumenDto> resultado = lista.Select(static r => new ReporteResuResumenDto(
                r.ReporteEmitidoId,
                r.PeriodoContableId,
                r.FechaCorte,
                r.Version,
                r.ReemplazaEmisionId,
                r.EsNoResu,
                r.Estado,
                r.Registros,
                r.EnviadoUtc,
                r.AcuseRecibo,
                ReporteResu.ModoEnvioManual)).ToArray();

            return Resultado<IReadOnlyList<ReporteResuResumenDto>>.Exito(resultado);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<ReporteResuResumenDto>>> ConsultarReportesResuParaServicio(
        ConsultarReportesResuConsulta? consulta = null,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ConsultarReportesResu(consulta, ct).ConfigureAwait(false));

    private Resultado<EstrategiaGenerarResu> PrepararEstrategiaGenerar(GenerarResuComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.PeriodoContableId == Guid.Empty)
        {
            return Error.Funcional(ReporteResu.CodigoErrorDatos, "El identificador del período contable cerrado es obligatorio.");
        }

        if (comando.ReemplazaEmisionId == Guid.Empty)
        {
            return Error.Funcional(ReporteResu.CodigoErrorDatos, "El identificador de la emisión a reemplazar no puede ser vacío.");
        }

        var huella = CalcularHuella(new
        {
            comando.PeriodoContableId,
            comando.ReemplazaEmisionId,
        });

        return new EstrategiaGenerarResu(this, comando, actor.Valor, huella);
    }

    private Resultado<EstrategiaRegistrarEnvioResu> PrepararEstrategiaRegistrarEnvio(RegistrarEnvioResuComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.ReporteEmitidoId == Guid.Empty)
        {
            return Error.Funcional(ReporteResu.CodigoErrorDatos, "El identificador del reporte emitido es obligatorio.");
        }

        if (comando.FechaEnvio == default)
        {
            return Error.Funcional(ReporteResu.CodigoErrorEnvio, "La fecha de subida manual al portal UAFE es obligatoria.");
        }

        if (comando.Rechazado && string.IsNullOrWhiteSpace(comando.AcuseRecibo))
        {
            return Error.Funcional(
                ReporteResu.CodigoErrorAcuse,
                "Cuando el portal UAFE rechaza el archivo, debe registrar el detalle o código de errores de validación.");
        }

        var huella = CalcularHuella(new
        {
            comando.ReporteEmitidoId,
            comando.FechaEnvio,
            AcuseRecibo = comando.AcuseRecibo?.Trim(),
            comando.Rechazado,
            comando.AcuseArchivoId,
        });

        return new EstrategiaRegistrarEnvioResu(this, comando, actor.Valor, huella);
    }

    private Resultado<Guid> ValidarSesion()
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { Version: 7 } actorId)
        {
            return Error.Funcional(CodigoErrorSesion, "Se requiere una sesión de usuario autenticada.");
        }

        return actorId;
    }

    private Resultado<Guid> ValidarSesionYComando(Guid comandoId)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comandoId.Version != 7)
        {
            return Error.Funcional(CodigoErrorComandoId, "El identificador del comando debe ser un UUID versión 7.");
        }

        return actor.Valor;
    }

    private async Task<Resultado> AutorizarEscritura(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var actor = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (actor.Roles.Contains(RolAuditor, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorAuditorSoloLectura,
                "El rol Auditor tiene acceso exclusivo de solo lectura evaluadora bajo reserva legal y no puede generar, reemplazar ni registrar envíos de reportes RESU.");
        }

        return actor.Roles.Contains(RolOficialCumplimiento, StringComparer.Ordinal)
            && actor.Permisos.Contains(PermisoGenerarResu, StringComparer.Ordinal)
                ? Resultado.Exito()
                : Error.Funcional(
                    CodigoErrorPermiso,
                    "Se requieren el rol Oficial de cumplimiento y el permiso d11.generar_resu_y_registrar_su_envio_manual.");
    }

    private async Task<Resultado> AutorizarLectura(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var actor = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var rolHabilitado = actor.Roles.Contains(RolOficialCumplimiento, StringComparer.Ordinal)
            || actor.Roles.Contains(RolAuditor, StringComparer.Ordinal);

        return rolHabilitado && actor.Permisos.Contains(PermisoGenerarResu, StringComparer.Ordinal)
            ? Resultado.Exito()
            : Error.Funcional(
                CodigoErrorPermiso,
                "Se requiere el rol Oficial de cumplimiento o Auditor con permiso d11.generar_resu_y_registrar_su_envio_manual bajo reserva legal.");
    }

    private async Task<Resultado<SalidaComando<ReporteResuDto>>> EjecutarGenerarResu(
        ITransaccionUnidadDeTrabajo tx,
        GenerarResuComando comando,
        Guid actorId,
        string huella,
        CancellationToken ct)
    {
        var periodo = await reportesResu.ObtenerPeriodoContable(tx, comando.PeriodoContableId, ct).ConfigureAwait(false);
        if (periodo is null)
        {
            return Error.Funcional(CodigoErrorPeriodoNoEncontrado, "El período contable indicado no existe.");
        }

        if (!periodo.EstaCerrado)
        {
            return Error.Funcional(
                ReporteResu.CodigoErrorPrecondicion,
                "El RESU o constancia NO RESU solo puede generarse cuando el mes contable está cerrado.");
        }

        var catalogo = await reportesResu.ObtenerCatalogoResu(tx, ct).ConfigureAwait(false);
        if (catalogo is null)
        {
            return Error.Funcional(CodigoErrorCatalogo, "No existe el catálogo normativo RESU/NO_RESU configurado.");
        }

        var parametros = await LeerParametrosResu(periodo.FechaCorte, ct).ConfigureAwait(false);
        if (parametros.EsFallo)
        {
            return parametros.Error;
        }

        var fechaDesdeExclusiva = periodo.FechaCorte.AddDays(-parametros.Valor.DiasAcumuladoUmbral);
        var operaciones = await reportesResu.ListarOperacionesVentana(tx, fechaDesdeExclusiva, periodo.FechaCorte, ct)
            .ConfigureAwait(false);
        var acumulacion = MotorPla.AcumularResu(
            operaciones,
            parametros.Valor.UmbralResu,
            parametros.Valor.TopeInclusivo);
        if (acumulacion.EsFallo)
        {
            return acumulacion.Error;
        }

        var obligacionId = acumulacion.Valor.EsNoResu
            ? catalogo.ObligacionNoResuId
            : catalogo.ObligacionResuId;
        var ahoraUtc = _reloj.GetUtcNow();

        Resultado<ReporteResu> emision;
        if (comando.ReemplazaEmisionId.HasValue)
        {
            var anterior = await reportesResu.ObtenerPorId(tx, comando.ReemplazaEmisionId.Value, ct).ConfigureAwait(false);
            if (anterior is null)
            {
                return Error.Funcional(CodigoErrorResuNoEncontrado, "La emisión RESU a reemplazar no existe.");
            }

            if (anterior.PeriodoContableId != periodo.PeriodoContableId)
            {
                return Error.Funcional(
                    ReporteResu.CodigoErrorReemplazo,
                    "La emisión de reemplazo debe corresponder al mismo período contable cerrado.");
            }

            emision = anterior.Reemplazar(
                Guid.CreateVersion7(),
                obligacionId,
                ahoraUtc,
                actorId,
                acumulacion.Valor.Lineas,
                acumulacion.Valor.EsNoResu);
        }
        else
        {
            var vigente = await reportesResu.ObtenerVigentePorPeriodo(tx, periodo.PeriodoContableId, catalogo.EstructuraResuId, ct)
                .ConfigureAwait(false);
            if (vigente is not null)
            {
                return Error.Funcional(
                    CodigoErrorResuDuplicado,
                    "Ya existe una emisión RESU o NO RESU vigente para el período indicado; use reemplazo si requiere sustituirla.");
            }

            emision = ReporteResu.Generar(
                Guid.CreateVersion7(),
                catalogo.EstructuraResuId,
                obligacionId,
                periodo.PeriodoContableId,
                periodo.FechaCorte,
                ahoraUtc,
                actorId,
                acumulacion.Valor.Lineas,
                acumulacion.Valor.EsNoResu);
        }

        if (emision.EsFallo)
        {
            return emision.Error;
        }

        var validado = emision.Valor.Validar();
        if (validado.EsFallo)
        {
            return validado.Error;
        }

        var feriados = await reportesResu.ListarFeriadosVigentes(
            tx,
            periodo.FechaCorte,
            periodo.FechaCorte.AddDays(60),
            ct).ConfigureAwait(false);
        var fechaLimite = CalcularFechaLimitePresentacion(
            periodo.FechaCorte,
            validado.Valor.EsNoResu,
            parametros.Valor,
            feriados);
        if (fechaLimite.EsFallo)
        {
            return fechaLimite.Error;
        }

        await reportesResu.Insertar(tx, emision.Valor, ct).ConfigureAwait(false);
        await reportesResu.ActualizarEstadoValidado(tx, validado.Valor.ReporteEmitidoId, ct).ConfigureAwait(false);

        var dto = ConstruirDto(
            validado.Valor,
            periodo,
            parametros.Valor,
            fechaLimite.Valor,
            fechaLimiteCorreccion: null,
            fechaLimiteReemplazo: null,
            huella);
        return new SalidaComando<ReporteResuDto>(validado.Valor.ReporteEmitidoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<ReporteResuDto>>> EjecutarRegistrarEnvioResu(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarEnvioResuComando comando,
        string huella,
        CancellationToken ct)
    {
        var existente = await reportesResu.ObtenerPorId(tx, comando.ReporteEmitidoId, ct).ConfigureAwait(false);
        if (existente is null)
        {
            return Error.Funcional(CodigoErrorResuNoEncontrado, "La emisión RESU indicada no existe.");
        }

        var periodo = await reportesResu.ObtenerPeriodoContable(tx, existente.PeriodoContableId, ct).ConfigureAwait(false);
        if (periodo is null)
        {
            return Error.Funcional(CodigoErrorPeriodoNoEncontrado, "El período contable de la emisión no existe.");
        }

        var parametros = await LeerParametrosResu(periodo.FechaCorte, ct).ConfigureAwait(false);
        if (parametros.EsFallo)
        {
            return parametros.Error;
        }

        var feriados = await reportesResu.ListarFeriadosVigentes(
            tx,
            periodo.FechaCorte,
            comando.FechaEnvio > periodo.FechaCorte ? comando.FechaEnvio.AddDays(30) : periodo.FechaCorte.AddDays(60),
            ct).ConfigureAwait(false);

        var fechaLimite = CalcularFechaLimitePresentacion(
            periodo.FechaCorte,
            existente.EsNoResu,
            parametros.Valor,
            feriados);
        if (fechaLimite.EsFallo)
        {
            return fechaLimite.Error;
        }

        var actual = existente;
        var enviadoUtc = new DateTimeOffset(comando.FechaEnvio.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), TimeSpan.Zero);

        if (string.Equals(actual.Estado, ReporteResu.EstadoValidado, StringComparison.Ordinal))
        {
            var enviado = actual.RegistrarEnvio(enviadoUtc);
            if (enviado.EsFallo)
            {
                return enviado.Error;
            }

            var actualizadoEnvio = await reportesResu.RegistrarEnvio(tx, enviado.Valor.ReporteEmitidoId, enviado.Valor.EnviadoUtc!.Value, ct)
                .ConfigureAwait(false);
            if (!actualizadoEnvio)
            {
                return Error.Funcional(CodigoErrorResuNoEncontrado, "La emisión RESU indicada no existe.");
            }

            actual = enviado.Valor;
        }
        else if (!string.Equals(actual.Estado, ReporteResu.EstadoEnviado, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(comando.AcuseRecibo))
        {
            return Error.Funcional(
                ReporteResu.CodigoErrorEstado,
                "La emisión RESU no se encuentra en un estado válido para registrar envío o acuse manual.");
        }

        DateOnly? fechaLimiteCorreccion = null;
        DateOnly? fechaLimiteReemplazo = null;

        if (!string.IsNullOrWhiteSpace(comando.AcuseRecibo))
        {
            var conAcuse = actual.RegistrarAcuse(comando.AcuseRecibo, comando.Rechazado, comando.AcuseArchivoId);
            if (conAcuse.EsFallo)
            {
                return conAcuse.Error;
            }

            var actualizadoAcuse = await reportesResu.RegistrarAcuse(
                tx,
                conAcuse.Valor.ReporteEmitidoId,
                conAcuse.Valor.Estado,
                conAcuse.Valor.AcuseRecibo!,
                conAcuse.Valor.AcuseArchivoId,
                ct).ConfigureAwait(false);
            if (!actualizadoAcuse)
            {
                return Error.Funcional(CodigoErrorResuNoEncontrado, "La emisión RESU indicada no existe.");
            }

            actual = conAcuse.Valor;

            if (comando.Rechazado)
            {
                var plazoCorreccion = await LeerPlazoCorreccion(comando.FechaEnvio, ct).ConfigureAwait(false);
                if (plazoCorreccion.EsFallo)
                {
                    return plazoCorreccion.Error;
                }

                var limCorr = ReporteResu.CalcularFechaLimiteCorreccion(comando.FechaEnvio, plazoCorreccion.Valor, feriados);
                if (limCorr.EsFallo)
                {
                    return limCorr.Error;
                }

                fechaLimiteCorreccion = limCorr.Valor;
            }

            var limReemp = ReporteResu.CalcularFechaLimiteReemplazo(comando.FechaEnvio, feriados);
            if (limReemp.EsFallo)
            {
                return limReemp.Error;
            }

            fechaLimiteReemplazo = limReemp.Valor;
        }

        var dto = ConstruirDto(
            actual,
            periodo,
            parametros.Valor,
            fechaLimite.Valor,
            fechaLimiteCorreccion,
            fechaLimiteReemplazo,
            huella);
        return new SalidaComando<ReporteResuDto>(actual.ReporteEmitidoId.ToString("D"), dto);
    }

    private async Task<Resultado<ParametrosResuVigentes>> LeerParametrosResu(DateOnly fechaCorte, CancellationToken ct)
    {
        var umbral = await parametrosVigentes.UmbralResu(fechaCorte, ct).ConfigureAwait(false);
        if (umbral.EsFallo)
        {
            return umbral.Error;
        }

        if (umbral.Valor is null || umbral.Valor.Value.Centavos <= 0)
        {
            return Error.Funcional(
                ReporteResu.CodigoErrorParametro,
                "No existe un parámetro normativo UMBRAL_RESU vigente y positivo en reg_parametro_normativo.");
        }

        var diasVentana = await parametrosVigentes.DiasAcumuladoUmbral(fechaCorte, ct).ConfigureAwait(false);
        if (diasVentana.EsFallo)
        {
            return diasVentana.Error;
        }

        if (diasVentana.Valor is null or <= 0)
        {
            return Error.Funcional(
                ReporteResu.CodigoErrorParametro,
                "No existe un parámetro normativo DIAS_ACUMULADO_UMBRAL vigente y positivo en reg_parametro_normativo.");
        }

        var topeInclusivoRes = await parametrosVigentes.TopeResuInclusivo(fechaCorte, ct).ConfigureAwait(false);
        if (topeInclusivoRes.EsFallo)
        {
            return topeInclusivoRes.Error;
        }

        var diaLimiteResu = await parametrosVigentes
            .ObtenerVigente(ReporteResu.CodigoParametroDiaLimiteResu, fechaCorte, ct)
            .ConfigureAwait(false);
        if (diaLimiteResu is null || diaLimiteResu.Valor is < 1 or > 31)
        {
            return Error.Funcional(
                ReporteResu.CodigoErrorParametro,
                "No existe un parámetro normativo DIA_LIMITE_RESU vigente entre 1 y 31 en reg_parametro_normativo.");
        }

        var diaLimiteNoReporte = await parametrosVigentes
            .ObtenerVigente(ReporteResu.CodigoParametroDiaLimiteNoReporte, fechaCorte, ct)
            .ConfigureAwait(false);
        if (diaLimiteNoReporte is null || diaLimiteNoReporte.Valor <= 0)
        {
            return Error.Funcional(
                ReporteResu.CodigoErrorParametro,
                "No existe un parámetro normativo DIA_LIMITE_NO_REPORTE vigente y positivo en reg_parametro_normativo.");
        }

        return new ParametrosResuVigentes(
            umbral.Valor.Value,
            diasVentana.Valor.Value,
            topeInclusivoRes.Valor ?? true,
            checked((int)diaLimiteResu.Valor),
            checked((int)diaLimiteNoReporte.Valor));
    }

    private async Task<Resultado<int>> LeerPlazoCorreccion(DateOnly fecha, CancellationToken ct)
    {
        var parametro = await parametrosVigentes
            .ObtenerVigente(ReporteResu.CodigoParametroPlazoCorreccion, fecha, ct)
            .ConfigureAwait(false);
        if (parametro is null || parametro.Valor <= 0)
        {
            return Error.Funcional(
                ReporteResu.CodigoErrorParametro,
                "No existe un parámetro normativo PLAZO_CORRECCION_VALIDACION_UAFE vigente y positivo en reg_parametro_normativo.");
        }

        return checked((int)parametro.Valor);
    }

    private static Resultado<DateOnly> CalcularFechaLimitePresentacion(
        DateOnly fechaCorte,
        bool esNoResu,
        ParametrosResuVigentes parametros,
        IReadOnlySet<DateOnly> feriados) =>
        esNoResu
            ? ReporteResu.CalcularFechaLimiteNoResu(fechaCorte, parametros.DiaLimiteNoReporte, feriados)
            : ReporteResu.CalcularFechaLimiteResu(fechaCorte, parametros.DiaLimiteResu, feriados);

    private static ReporteResuDto ConstruirDto(
        ReporteResu reporte,
        PeriodoContableResuInfo periodo,
        ParametrosResuVigentes parametros,
        DateOnly fechaLimitePresentacion,
        DateOnly? fechaLimiteCorreccion,
        DateOnly? fechaLimiteReemplazo,
        string huella)
    {
        long totalCentavos = 0;
        var lineasDto = new LineaResuDto[reporte.Lineas.Count];
        for (var i = 0; i < reporte.Lineas.Count; i++)
        {
            var l = reporte.Lineas[i];
            totalCentavos = checked(totalCentavos + l.Valor.Centavos);
            lineasDto[i] = new LineaResuDto(
                l.Linea,
                l.TransaccionId,
                l.SocioId,
                l.Valor.Centavos,
                l.UmbralAplicado.Centavos);
        }

        var contenido = JsonSerializer.Serialize(new
        {
            reporte_emitido_id = reporte.ReporteEmitidoId.ToString("D"),
            tipo_emision = reporte.EsNoResu ? "NO_RESU" : "RESU",
            periodo = FormattableString.Invariant($"{periodo.Anio:0000}-{periodo.Mes:00}"),
            fecha_corte = reporte.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            version = reporte.Version,
            reemplaza_emision_id = reporte.ReemplazaEmisionId?.ToString("D"),
            estado = reporte.Estado,
            registros = reporte.Registros,
            total_reportado_centavos = totalCentavos,
            umbral_resu_centavos = parametros.UmbralResu.Centavos,
            dias_acumulado_umbral = parametros.DiasAcumuladoUmbral,
            fecha_limite_presentacion = fechaLimitePresentacion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            fecha_limite_correccion = fechaLimiteCorreccion?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            fecha_limite_reemplazo = fechaLimiteReemplazo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            modo_envio = ReporteResu.ModoEnvioManual,
            conexion_uafe = false,
            enviado_utc = reporte.EnviadoUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            acuse_recibo = reporte.AcuseRecibo,
            lineas = lineasDto.Select(static x => new
            {
                linea = x.Linea,
                transaccion_id = x.TransaccionId.ToString("D"),
                socio_id = x.SocioId.ToString("D"),
                valor_centavos = x.ValorCentavos,
                umbral_aplicado_centavos = x.UmbralAplicadoCentavos,
            }),
        });

        var sha256 = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(contenido)));
        var prefijo = reporte.EsNoResu ? "NO_RESU" : "RESU";
        var nombreArchivo = FormattableString.Invariant(
            $"{prefijo}_{periodo.Anio:0000}{periodo.Mes:00}_v{reporte.Version}.json");
        bool? dentroDePlazo = reporte.EnviadoUtc.HasValue
            ? DateOnly.FromDateTime(reporte.EnviadoUtc.Value.ToUniversalTime().UtcDateTime) <= fechaLimitePresentacion
            : null;

        return new ReporteResuDto(
            reporte.ReporteEmitidoId,
            reporte.PeriodoContableId,
            periodo.Anio,
            periodo.Mes,
            reporte.FechaCorte,
            reporte.Version,
            reporte.ReemplazaEmisionId,
            reporte.EsNoResu,
            reporte.Estado,
            reporte.Registros,
            totalCentavos,
            parametros.UmbralResu.Centavos,
            parametros.DiasAcumuladoUmbral,
            fechaLimitePresentacion,
            fechaLimiteCorreccion,
            fechaLimiteReemplazo,
            reporte.EnviadoUtc,
            reporte.AcuseRecibo,
            dentroDePlazo,
            ReporteResu.ModoEnvioManual,
            nombreArchivo,
            sha256,
            contenido,
            lineasDto,
            huella);
    }

    private static string CalcularHuella<T>(T valor) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(valor)));

    private sealed record ParametrosResuVigentes(
        Dinero UmbralResu,
        int DiasAcumuladoUmbral,
        bool TopeInclusivo,
        int DiaLimiteResu,
        int DiaLimiteNoReporte);

    private sealed class EstrategiaGenerarResu(
        ServicioGenerarResuYRegistrarSuEnvioManual servicio,
        GenerarResuComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<ReporteResuDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionGenerarResu;

        public string EntidadTabla => TablaReporteEmitido;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarEscritura(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ReporteResuDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarGenerarResu(transaccion, comando, actorId, huella, ct);

        public Resultado<ReporteResuDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<ReporteResuDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }

    private sealed class EstrategiaRegistrarEnvioResu(
        ServicioGenerarResuYRegistrarSuEnvioManual servicio,
        RegistrarEnvioResuComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<ReporteResuDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarEnvioResu;

        public string EntidadTabla => TablaReporteEmitido;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarEscritura(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ReporteResuDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRegistrarEnvioResu(transaccion, comando, huella, ct);

        public Resultado<ReporteResuDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<ReporteResuDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }
}
