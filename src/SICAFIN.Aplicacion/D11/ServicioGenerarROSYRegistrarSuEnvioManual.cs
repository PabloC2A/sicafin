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
/// Comando idempotente para generar un ROS a partir de una alerta cerrada con decisión <c>REPORTAR</c>
/// o de forma manual sobre un patrón que no disparó alerta automática (<c>CU-D11.3</c>, <c>SCRUM-91</c>).
/// </summary>
public sealed record ReportarRosComando(
    Guid ComandoId,
    Guid? AlertaLavadoId = null,
    DateOnly? FechaConocimiento = null,
    Guid? SesionComiteId = null,
    Guid? ReporteEmitidoId = null,
    Guid? ContraparteId = null,
    Guid? SenalId = null,
    long MontoCentavos = 0,
    string? MotivoManual = null,
    string? AnalisisManual = null);

/// <summary>
/// Comando idempotente para registrar la constancia de subida manual de un ROS al portal de la UAFE
/// (<c>CU-D11.3</c>, <c>SCRUM-91</c>, <c>DEC-43</c>).
/// </summary>
public sealed record RegistrarEnvioRosComando(
    Guid ComandoId,
    Guid RosId,
    DateOnly FechaEnvio,
    string? NumeroUafe,
    Guid? SesionComiteId = null);

/// <summary>Consulta de solo lectura para listar reportes ROS bajo reserva legal (<c>CU-D11.3</c>, <c>DEC-103</c>).</summary>
public sealed record ConsultarReportesRosConsulta(
    bool? SoloPendientesEnvio = null,
    int Limite = 200);

/// <summary>Resultado confirmado de generar un ROS o registrar su envío manual (<c>SCRUM-91</c>).</summary>
public sealed record ReporteRosDto(
    Guid RosId,
    Guid AlertaLavadoId,
    Guid OficialId,
    DateOnly FechaConocimiento,
    DateOnly FechaLimiteEnvio,
    int PlazoRosDiasTermino,
    DateOnly? FechaEnvio,
    string? NumeroUafe,
    Guid? SesionComiteId,
    Guid? ReporteEmitidoId,
    bool Enviado,
    bool? DentroDePlazo,
    string ModoEnvio,
    string NombreArchivoSugerido,
    string Sha256Archivo,
    string ContenidoExpediente,
    string Huella);

/// <summary>Resumen de solo lectura de un ROS para el oficial de cumplimiento o el auditor (<c>DEC-103</c>).</summary>
public sealed record ReporteRosResumenDto(
    Guid RosId,
    Guid AlertaLavadoId,
    Guid OficialId,
    DateOnly FechaConocimiento,
    DateOnly? FechaEnvio,
    string? NumeroUafe,
    Guid? SesionComiteId,
    Guid? ReporteEmitidoId,
    bool Enviado,
    string ModoEnvio);

/// <summary>
/// Caso de uso <c>CU-D11.3 Generar ROS y registrar su envío manual</c> (<c>SD-D11.3</c>, <c>SCRUM-91</c>):
/// genera el expediente local del ROS con el plazo normativo vigente (<c>PLAZO_ROS</c>) y registra la
/// constancia de subida manual al portal de la UAFE sin conexión automática (<c>DEC-43</c>, <c>DEC-103</c>, <c>N-09</c>).
/// </summary>
public sealed class ServicioGenerarROSYRegistrarSuEnvioManual(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IAlertaLavadoRepositorio alertas,
    IReporteRosRepositorio reportesRos,
    IParametrosVigentes parametrosVigentes,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores)
{
    public const string RolOficialCumplimiento = "OFICIAL_CUMPLIMIENTO";
    public const string RolAuditor = "AUDITOR";
    public const string PermisoGenerarRos = "d11.generar_ros_y_registrar_su_envio_manual";

    public const string OperacionReportarRos = "D11.ReportarRos";
    public const string OperacionRegistrarEnvioRos = "D11.RegistrarEnvioRos";

    public const string CodigoErrorAuditorSoloLectura = "E-SEG-AUDITOR-SOLO-LECTURA";
    public const string CodigoErrorPermiso = "E-SEG-PERMISO";
    public const string CodigoErrorSesion = "E-SEG-SESION";
    public const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    public const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    public const string CodigoErrorAlertaNoEncontrada = "E-PLA-ALERTA-NO-ENCONTRADA";
    public const string CodigoErrorRosNoEncontrado = "E-PLA-ROS-NO-ENCONTRADO";
    public const string CodigoErrorRosDuplicado = "E-PLA-ROS-DUPLICADO";
    public const string CodigoErrorOficialNoVigente = "E-PLA-OFICIAL-NO-VIGENTE";
    public const string CodigoErrorSenalNoEncontrada = "E-PLA-SENAL-NO-ENCONTRADA";

    private const string TablaReporteRos = "pla_reporte_ros";

    /// <summary>Genera el ROS desde una alerta cerrada con decisión REPORTAR o de forma manual (CA-1, CA-4).</summary>
    public Task<Resultado<ReporteRosDto>> ReportarRos(
        ReportarRosComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaReportar(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<ReporteRosDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<ReporteRosDto>> ReportarRosParaServicio(
        ReportarRosComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaReportar(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<ReporteRosDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Registra la fecha de subida y número de recepción manual ante el portal de la UAFE.</summary>
    public Task<Resultado<ReporteRosDto>> RegistrarEnvioRos(
        RegistrarEnvioRosComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRegistrarEnvio(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<ReporteRosDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<ReporteRosDto>> RegistrarEnvioRosParaServicio(
        RegistrarEnvioRosComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRegistrarEnvio(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<ReporteRosDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>
    /// Consulta de solo lectura de reportes ROS para el oficial de cumplimiento y el auditor bajo estricta
    /// reserva legal (<c>CA-9</c>, <c>DEC-103</c>).
    /// </summary>
    public async Task<Resultado<IReadOnlyList<ReporteRosResumenDto>>> ConsultarReportesRos(
        ConsultarReportesRosConsulta? consulta = null,
        CancellationToken ct = default)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        var filtro = consulta ?? new ConsultarReportesRosConsulta();

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarLectura(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var lista = await reportesRos.Listar(tx, filtro.SoloPendientesEnvio, filtro.Limite, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            IReadOnlyList<ReporteRosResumenDto> resultado = lista.Select(static r => new ReporteRosResumenDto(
                r.RosId,
                r.AlertaLavadoId,
                r.OficialId,
                r.FechaConocimiento,
                r.FechaEnvio,
                r.NumeroUafe,
                r.SesionComiteId,
                r.ReporteEmitidoId,
                r.Enviado,
                ReporteRos.ModoEnvioManual)).ToArray();

            return Resultado<IReadOnlyList<ReporteRosResumenDto>>.Exito(resultado);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<ReporteRosResumenDto>>> ConsultarReportesRosParaServicio(
        ConsultarReportesRosConsulta? consulta = null,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ConsultarReportesRos(consulta, ct).ConfigureAwait(false));

    private Resultado<EstrategiaReportarRos> PrepararEstrategiaReportar(ReportarRosComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.AlertaLavadoId == Guid.Empty)
        {
            return Error.Funcional(ReporteRos.CodigoErrorDatos, "El identificador de la alerta de lavado no puede ser vacío.");
        }

        if (comando.AlertaLavadoId is null && string.IsNullOrWhiteSpace(comando.MotivoManual))
        {
            return Error.Funcional(
                ReporteRos.CodigoErrorDatos,
                "Debe indicar una alerta cerrada con decisión REPORTAR o el motivo de un ROS manual.");
        }

        var huella = CalcularHuella(new
        {
            comando.AlertaLavadoId,
            comando.FechaConocimiento,
            comando.SesionComiteId,
            comando.ReporteEmitidoId,
            comando.ContraparteId,
            comando.SenalId,
            comando.MontoCentavos,
            MotivoManual = comando.MotivoManual?.Trim(),
            AnalisisManual = comando.AnalisisManual?.Trim(),
        });

        return new EstrategiaReportarRos(this, comando, actor.Valor, huella);
    }

    private Resultado<EstrategiaRegistrarEnvioRos> PrepararEstrategiaRegistrarEnvio(RegistrarEnvioRosComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.RosId == Guid.Empty)
        {
            return Error.Funcional(ReporteRos.CodigoErrorDatos, "El identificador del ROS es obligatorio.");
        }

        var huella = CalcularHuella(new
        {
            comando.RosId,
            comando.FechaEnvio,
            NumeroUafe = comando.NumeroUafe?.Trim(),
            comando.SesionComiteId,
        });

        return new EstrategiaRegistrarEnvioRos(this, comando, actor.Valor, huella);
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
                "El rol Auditor tiene acceso exclusivo de solo lectura evaluadora bajo reserva legal y no puede generar ni registrar el envío de un ROS.");
        }

        return actor.Roles.Contains(RolOficialCumplimiento, StringComparer.Ordinal)
            && actor.Permisos.Contains(PermisoGenerarRos, StringComparer.Ordinal)
                ? Resultado.Exito()
                : Error.Funcional(
                    CodigoErrorPermiso,
                    "Se requieren el rol Oficial de cumplimiento y el permiso d11.generar_ros_y_registrar_su_envio_manual.");
    }

    private async Task<Resultado> AutorizarLectura(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var actor = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var rolHabilitado = actor.Roles.Contains(RolOficialCumplimiento, StringComparer.Ordinal)
            || actor.Roles.Contains(RolAuditor, StringComparer.Ordinal);

        return rolHabilitado && actor.Permisos.Contains(PermisoGenerarRos, StringComparer.Ordinal)
            ? Resultado.Exito()
            : Error.Funcional(
                CodigoErrorPermiso,
                "Se requiere el rol Oficial de cumplimiento o Auditor con permiso d11.generar_ros_y_registrar_su_envio_manual bajo reserva legal.");
    }

    private async Task<Resultado<SalidaComando<ReporteRosDto>>> EjecutarReportarRos(
        ITransaccionUnidadDeTrabajo tx,
        ReportarRosComando comando,
        string huella,
        CancellationToken ct)
    {
        var fechaOperativa = await alertas.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para generar el ROS.");
        }

        var fechaConocimiento = comando.FechaConocimiento ?? fechaOperativa.Value;
        var plazoRos = await ObtenerPlazoRosVigente(fechaConocimiento, ct).ConfigureAwait(false);
        if (plazoRos.EsFallo)
        {
            return plazoRos.Error;
        }

        var requiereComite = await RequiereAprobacionComite(fechaConocimiento, ct).ConfigureAwait(false);
        if (comando.SesionComiteId.HasValue)
        {
            if (comando.SesionComiteId.Value == Guid.Empty)
            {
                return Error.Funcional(ReporteRos.CodigoErrorDatos, "El identificador de la sesión del comité no puede ser vacío.");
            }

            var existeSesion = await reportesRos.ExisteSesionComiteCumplimiento(tx, comando.SesionComiteId.Value, ct)
                .ConfigureAwait(false);
            if (!existeSesion)
            {
                return Error.Funcional(
                    ReporteRos.CodigoErrorComite,
                    "La sesión del Comité de Cumplimiento indicada no existe o no cuenta con quórum válido.");
            }
        }

        AlertaLavado alerta;
        if (comando.AlertaLavadoId.HasValue)
        {
            var encontrada = await alertas.ObtenerPorId(tx, comando.AlertaLavadoId.Value, ct).ConfigureAwait(false);
            if (encontrada is null)
            {
                return Error.Funcional(CodigoErrorAlertaNoEncontrada, "La alerta de lavado indicada no existe.");
            }

            var rosExistente = await reportesRos.ObtenerPorAlertaId(tx, encontrada.AlertaLavadoId, ct).ConfigureAwait(false);
            if (rosExistente is not null)
            {
                return Error.Funcional(CodigoErrorRosDuplicado, "La alerta de lavado indicada ya tiene un ROS generado.");
            }

            alerta = encontrada;
        }
        else
        {
            var oficialVigenteId = await alertas.ObtenerOficialCumplimientoVigente(tx, fechaOperativa.Value, ct)
                .ConfigureAwait(false);
            if (oficialVigenteId is null)
            {
                return Error.Funcional(
                    CodigoErrorOficialNoVigente,
                    "No existe un oficial de cumplimiento vigente para registrar el ROS manual.");
            }

            Guid senalId;
            if (comando.SenalId.HasValue)
            {
                if (comando.SenalId.Value == Guid.Empty
                    || !await reportesRos.ExisteSenalAlerta(tx, comando.SenalId.Value, ct).ConfigureAwait(false))
                {
                    return Error.Funcional(CodigoErrorSenalNoEncontrada, "La señal de alerta indicada no existe.");
                }

                senalId = comando.SenalId.Value;
            }
            else
            {
                var primeraSenal = await reportesRos.ObtenerPrimeraSenalAlerta(tx, ct).ConfigureAwait(false);
                if (primeraSenal is null)
                {
                    return Error.Funcional(CodigoErrorSenalNoEncontrada, "No existe ninguna señal de alerta configurada para el ROS manual.");
                }

                senalId = primeraSenal.Value;
            }

            var alertaManual = AlertaLavado.CrearManualCerradaParaReportar(
                Guid.CreateVersion7(),
                comando.ContraparteId,
                senalId,
                transaccionId: null,
                fechaOperativa.Value,
                Dinero.DeCentavos(comando.MontoCentavos),
                comando.MotivoManual,
                comando.AnalisisManual,
                oficialVigenteId.Value);
            if (alertaManual.EsFallo)
            {
                return alertaManual.Error;
            }

            await alertas.Insertar(tx, alertaManual.Valor, ct).ConfigureAwait(false);
            alerta = alertaManual.Valor;
        }

        var rangoFeriadosHasta = fechaConocimiento.AddDays(Math.Max(30, plazoRos.Valor * 4));
        var feriadosVigentes = await reportesRos
            .ListarFeriadosVigentes(tx, fechaConocimiento, rangoFeriadosHasta, ct)
            .ConfigureAwait(false);

        var ros = alerta.Reportar(
            Guid.CreateVersion7(),
            fechaConocimiento,
            plazoRos.Valor,
            comando.SesionComiteId,
            comando.ReporteEmitidoId,
            requiereComite,
            feriadosVigentes);
        if (ros.EsFallo)
        {
            return ros.Error;
        }

        var fechaLimite = ReporteRos.CalcularFechaLimiteEnvio(ros.Valor.FechaConocimiento, plazoRos.Valor, feriadosVigentes);
        if (fechaLimite.EsFallo)
        {
            return fechaLimite.Error;
        }

        await reportesRos.Insertar(tx, ros.Valor, ct).ConfigureAwait(false);

        var dto = ConstruirDto(ros.Valor, alerta, plazoRos.Valor, fechaLimite.Valor, huella);
        return new SalidaComando<ReporteRosDto>(ros.Valor.RosId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<ReporteRosDto>>> EjecutarRegistrarEnvioRos(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarEnvioRosComando comando,
        string huella,
        CancellationToken ct)
    {
        var existente = await reportesRos.ObtenerPorId(tx, comando.RosId, ct).ConfigureAwait(false);
        if (existente is null)
        {
            return Error.Funcional(CodigoErrorRosNoEncontrado, "El reporte ROS indicado no existe.");
        }

        var plazoRos = await ObtenerPlazoRosVigente(existente.FechaConocimiento, ct).ConfigureAwait(false);
        if (plazoRos.EsFallo)
        {
            return plazoRos.Error;
        }

        var requiereComite = await RequiereAprobacionComite(existente.FechaConocimiento, ct).ConfigureAwait(false);
        if (comando.SesionComiteId.HasValue)
        {
            if (comando.SesionComiteId.Value == Guid.Empty)
            {
                return Error.Funcional(ReporteRos.CodigoErrorDatos, "El identificador de la sesión del comité no puede ser vacío.");
            }

            var existeSesion = await reportesRos.ExisteSesionComiteCumplimiento(tx, comando.SesionComiteId.Value, ct)
                .ConfigureAwait(false);
            if (!existeSesion)
            {
                return Error.Funcional(
                    ReporteRos.CodigoErrorComite,
                    "La sesión del Comité de Cumplimiento indicada no existe o no cuenta con quórum válido.");
            }
        }

        var enviado = existente.RegistrarEnvio(
            comando.FechaEnvio,
            comando.NumeroUafe,
            comando.SesionComiteId,
            requiereComite);
        if (enviado.EsFallo)
        {
            return enviado.Error;
        }

        var rangoFeriadosHasta = enviado.Valor.FechaConocimiento.AddDays(Math.Max(30, plazoRos.Valor * 4));
        var feriadosVigentes = await reportesRos
            .ListarFeriadosVigentes(tx, enviado.Valor.FechaConocimiento, rangoFeriadosHasta, ct)
            .ConfigureAwait(false);

        var fechaLimite = ReporteRos.CalcularFechaLimiteEnvio(enviado.Valor.FechaConocimiento, plazoRos.Valor, feriadosVigentes);
        if (fechaLimite.EsFallo)
        {
            return fechaLimite.Error;
        }

        var actualizado = await reportesRos.RegistrarEnvioManual(tx, enviado.Valor, ct).ConfigureAwait(false);
        if (!actualizado)
        {
            return Error.Funcional(CodigoErrorRosNoEncontrado, "El reporte ROS indicado no existe.");
        }

        var alerta = await alertas.ObtenerPorId(tx, enviado.Valor.AlertaLavadoId, ct).ConfigureAwait(false);
        var dto = ConstruirDto(enviado.Valor, alerta, plazoRos.Valor, fechaLimite.Valor, huella);
        return new SalidaComando<ReporteRosDto>(enviado.Valor.RosId.ToString("D"), dto);
    }

    private async Task<Resultado<int>> ObtenerPlazoRosVigente(DateOnly fecha, CancellationToken ct)
    {
        var parametro = await parametrosVigentes
            .ObtenerVigente(ReporteRos.CodigoParametroPlazoRos, fecha, ct)
            .ConfigureAwait(false);
        if (parametro is null || parametro.Valor <= 0)
        {
            return Error.Funcional(
                ReporteRos.CodigoErrorPlazo,
                "No existe un parámetro normativo PLAZO_ROS vigente y positivo en reg_parametro_normativo.");
        }

        return checked((int)parametro.Valor);
    }

    private async Task<bool> RequiereAprobacionComite(DateOnly fecha, CancellationToken ct)
    {
        var parametro = await parametrosVigentes
            .ObtenerVigente(ReporteRos.CodigoParametroRequiereComite, fecha, ct)
            .ConfigureAwait(false);
        return parametro is not null && parametro.Valor != 0;
    }

    private static ReporteRosDto ConstruirDto(
        ReporteRos reporte,
        AlertaLavado? alerta,
        int plazoRosDiasTermino,
        DateOnly fechaLimiteEnvio,
        string huella)
    {
        var expediente = JsonSerializer.Serialize(new
        {
            ros_id = reporte.RosId.ToString("D"),
            alerta_lavado_id = reporte.AlertaLavadoId.ToString("D"),
            oficial_id = reporte.OficialId.ToString("D"),
            fecha_conocimiento = reporte.FechaConocimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            fecha_limite_envio = fechaLimiteEnvio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            plazo_ros_dias_termino = plazoRosDiasTermino,
            modo_envio = ReporteRos.ModoEnvioManual,
            conexion_uafe = false,
            monto_centavos = alerta?.Monto.Centavos ?? 0,
            motivo = alerta?.Motivo ?? string.Empty,
            analisis = alerta?.Analisis ?? string.Empty,
            fecha_envio = reporte.FechaEnvio?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            numero_uafe = reporte.NumeroUafe,
            sesion_comite_id = reporte.SesionComiteId?.ToString("D"),
        });

        var sha256Archivo = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(expediente)));
        var nombreArchivo = $"ROS_{reporte.FechaConocimiento:yyyyMMdd}_{reporte.RosId:N}.json";
        bool? dentroDePlazo = reporte.FechaEnvio.HasValue
            ? reporte.FechaEnvio.Value <= fechaLimiteEnvio
            : null;

        return new ReporteRosDto(
            reporte.RosId,
            reporte.AlertaLavadoId,
            reporte.OficialId,
            reporte.FechaConocimiento,
            fechaLimiteEnvio,
            plazoRosDiasTermino,
            reporte.FechaEnvio,
            reporte.NumeroUafe,
            reporte.SesionComiteId,
            reporte.ReporteEmitidoId,
            reporte.Enviado,
            dentroDePlazo,
            ReporteRos.ModoEnvioManual,
            nombreArchivo,
            sha256Archivo,
            expediente,
            huella);
    }

    private static string CalcularHuella<T>(T valor) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(valor)));

    private sealed class EstrategiaReportarRos(
        ServicioGenerarROSYRegistrarSuEnvioManual servicio,
        ReportarRosComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<ReporteRosDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionReportarRos;

        public string EntidadTabla => TablaReporteRos;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarEscritura(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ReporteRosDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarReportarRos(transaccion, comando, huella, ct);

        public Resultado<ReporteRosDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<ReporteRosDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }

    private sealed class EstrategiaRegistrarEnvioRos(
        ServicioGenerarROSYRegistrarSuEnvioManual servicio,
        RegistrarEnvioRosComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<ReporteRosDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarEnvioRos;

        public string EntidadTabla => TablaReporteRos;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarEscritura(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ReporteRosDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRegistrarEnvioRos(transaccion, comando, huella, ct);

        public Resultado<ReporteRosDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<ReporteRosDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }
}
