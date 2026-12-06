using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.D12;

/// <summary>
/// Comando idempotente para asignar responsable y registrar la acción correctiva de una alerta
/// de cumplimiento (<c>CU-D12.8</c>, <c>SCRUM-145</c>).
/// </summary>
public sealed record GestionarAlertaCumplimientoComando(
    Guid ComandoId,
    Guid AlertaCumplimientoId,
    Guid ResponsableId,
    string AccionCorrectiva,
    Guid? EvidenciaArchivoId = null);

/// <summary>
/// Comando idempotente para cerrar una alerta de cumplimiento con justificación cuando el
/// incumplimiento ha sido subsanado (<c>CU-D12.8</c>, <c>SCRUM-145</c>).
/// </summary>
public sealed record CerrarAlertaCumplimientoComando(
    Guid ComandoId,
    Guid AlertaCumplimientoId,
    string JustificacionCierre,
    Guid? EvidenciaArchivoId = null);

/// <summary>Filtros opcionales para consultar alertas de cumplimiento normativo.</summary>
public sealed record ConsultarAlertasCumplimientoConsulta(
    string? Estado = null,
    Guid? ResponsableId = null,
    Guid? ReglaId = null,
    int Limite = 200);

/// <summary>Proyección libre de dominio de una alerta de cumplimiento (<c>SCRUM-145</c>).</summary>
public sealed record AlertaCumplimientoDto(
    Guid AlertaCumplimientoId,
    Guid EvaluacionId,
    Guid ReglaId,
    string CodigoRegla,
    string DescripcionRegla,
    string SeveridadRegla,
    DateOnly FechaCorteEvaluacion,
    long ValorMedido,
    long ValorLimite,
    string ResultadoUltimaEvaluacion,
    DateTimeOffset FechaUtc,
    string Estado,
    Guid ResponsableId,
    string? Justificacion,
    Guid? EvidenciaArchivoId,
    bool IncumplimientoPersiste);

/// <summary>
/// Orquestador de <c>CU-D12.8 Atender alertas de cumplimiento</c> (<c>SCRUM-145</c>):
/// permite al representante legal (decisión humana, <c>DEC-43</c>) asignar responsable y acción
/// correctiva (<c>EN_GESTION</c>) y cerrar la alerta con justificación (<c>CERRADA</c>) cuando la
/// evaluación vigente acredita el cumplimiento; si el incumplimiento persiste, mantiene la alerta
/// en <c>EN_GESTION</c> (<c>CA-2</c>), garantizando idempotencia (<c>CA-3</c>) y bitácora
/// encadenada (<c>CA-4</c>).
/// </summary>
public sealed class ServicioAtenderAlertasDeCumplimiento(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IAlertaCumplimientoRepositorio alertas,
    IReglaCumplimientoRepositorio reglas,
    ITraductorErrores traductorErrores)
{
    public const string RolPermitido = "REPRESENTANTE_LEGAL";
    public const string PermisoAtenderAlertas = "d12.atender_alertas_de_cumplimiento";

    public const string OperacionGestionar = "D12.GestionarAlertaCumplimiento";
    public const string OperacionCerrar = "D12.CerrarAlertaCumplimiento";
    private const string TablaAlerta = "reg_alerta_cumplimiento";
    private const string ResultadoIncumple = "INCUMPLE";

    public const string CodigoErrorAlertaNoEncontrada = "E-REG-ALERTA-NO-ENCONTRADA";
    public const string CodigoErrorEvaluacionNoEncontrada = "E-REG-EVALUACION-NO-ENCONTRADA";
    public const string CodigoErrorResponsableInexistente = "E-REG-ALERTA-RESPONSABLE";
    public const string CodigoErrorEvidenciaInexistente = "E-REG-ALERTA-EVIDENCIA";

    /// <summary>
    /// Registra la gestión y asigna responsable dejando la alerta en <c>EN_GESTION</c>
    /// (<c>ServicioAtenderAlertasDeCumplimiento.gestionarAlertaCumplimiento</c>).
    /// </summary>
    public Task<RespuestaAplicacion<AlertaCumplimientoDto>> GestionarAlertaCumplimiento(
        GestionarAlertaCumplimientoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<AlertaCumplimientoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaGestionarAlerta(this, comando, actorId),
            ct);
    }

    /// <summary>
    /// Cierra la alerta con su justificación cuando el incumplimiento se corrige; si persiste en
    /// la evaluación vigente, mantiene la alerta en <c>EN_GESTION</c> y termina
    /// (<c>ServicioAtenderAlertasDeCumplimiento.cerrarAlertaCumplimiento</c>, <c>CA-1</c>, <c>CA-2</c>).
    /// </summary>
    public Task<RespuestaAplicacion<AlertaCumplimientoDto>> CerrarAlertaCumplimiento(
        CerrarAlertaCumplimientoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<AlertaCumplimientoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaCerrarAlerta(this, comando, actorId),
            ct);
    }

    /// <summary>Consulta las alertas de cumplimiento registradas con su evaluación y regla asociada.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<AlertaCumplimientoDto>>> ConsultarAlertasCumplimiento(
        ConsultarAlertasCumplimientoConsulta? consulta = null,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<AlertaCumplimientoDto>>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar las alertas de cumplimiento.");
        }

        var filtro = consulta ?? new ConsultarAlertasCumplimientoConsulta();
        EstadoAlertaCumplimiento? estadoFiltro = null;
        if (!string.IsNullOrWhiteSpace(filtro.Estado))
        {
            var estadoRes = AlertaCumplimiento.ParsearEstado(filtro.Estado);
            if (estadoRes.EsFallo)
            {
                return RespuestaAplicacion.Desde(Resultado<IReadOnlyList<AlertaCumplimientoDto>>.Fallo(estadoRes.Error));
            }

            estadoFiltro = estadoRes.Valor;
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            try
            {
                var autorizado = await AutorizarActorAsync(tx, usuarioId, ct).ConfigureAwait(false);
                if (autorizado.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return RespuestaAplicacion.Desde(Resultado<IReadOnlyList<AlertaCumplimientoDto>>.Fallo(autorizado.Error));
                }

                var filas = await alertas.Listar(
                    tx,
                    estadoFiltro,
                    filtro.ResponsableId,
                    filtro.ReglaId,
                    filtro.Limite,
                    ct).ConfigureAwait(false);

                var salida = new List<AlertaCumplimientoDto>(filas.Count);
                foreach (var fila in filas)
                {
                    var ultimaEval = await alertas.ObtenerUltimaEvaluacionPorRegla(tx, fila.ReglaId, ct)
                        .ConfigureAwait(false);
                    var resultadoVigente = ultimaEval?.Resultado ?? fila.ResultadoEvaluacion;
                    var incumple = string.Equals(resultadoVigente, ResultadoIncumple, StringComparison.OrdinalIgnoreCase);

                    salida.Add(new AlertaCumplimientoDto(
                        fila.Alerta.AlertaCumplimientoId,
                        fila.Alerta.EvaluacionId,
                        fila.ReglaId,
                        fila.CodigoRegla,
                        fila.DescripcionRegla,
                        fila.SeveridadRegla,
                        ultimaEval?.FechaCorte ?? fila.FechaCorteEvaluacion,
                        ultimaEval?.ValorMedido ?? fila.ValorMedido,
                        ultimaEval?.ValorLimite ?? fila.ValorLimite,
                        resultadoVigente,
                        fila.Alerta.FechaUtc,
                        fila.Alerta.EstadoComoTexto(),
                        fila.Alerta.ResponsableId,
                        fila.Alerta.Justificacion,
                        fila.Alerta.EvidenciaArchivoId,
                        incumple));
                }

                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Exito<IReadOnlyList<AlertaCumplimientoDto>>(salida);
            }
            catch (DbException ex)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Desde(Resultado<IReadOnlyList<AlertaCumplimientoDto>>.Fallo(traductorErrores.Traducir(ex)));
            }
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde(Resultado<IReadOnlyList<AlertaCumplimientoDto>>.Fallo(traductorErrores.Traducir(ex)));
        }
    }

    private RespuestaAplicacion<T>? ValidarSesionYComando<T>(Guid comandoId, out Guid actorId)
    {
        if (sesion.Autenticada && sesion.EsSistema)
        {
            actorId = Guid.Empty;
            return RespuestaAplicacion.Fallo<T>(
                AlertaCumplimiento.CodigoErrorDecisionHumana,
                "Las alertas de cumplimiento requieren atención y cierre de un actor humano (DEC-43).");
        }

        if (!sesion.Autenticada ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            actorId = Guid.Empty;
            return RespuestaAplicacion.Fallo<T>(
                "E-SEG-SESION",
                "Debe iniciar sesión para atender alertas de cumplimiento.");
        }

        if (comandoId == Guid.Empty || comandoId.Version != 7)
        {
            actorId = Guid.Empty;
            return RespuestaAplicacion.Fallo<T>(
                "E-COM-COMANDO-ID",
                "Ingrese un identificador de comando UUIDv7 válido.");
        }

        actorId = usuarioId;
        return null;
    }

    private async Task<Resultado> AutorizarActorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolPermitido, StringComparer.Ordinal) ||
            !rolesYPermisos.Permisos.Contains(PermisoAtenderAlertas, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Se requieren el rol Representante Legal y el permiso para atender alertas de cumplimiento.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<AlertaCumplimientoDto>>> EjecutarGestionarAsync(
        ITransaccionUnidadDeTrabajo tx,
        GestionarAlertaCumplimientoComando comando,
        CancellationToken ct)
    {
        if (comando.AlertaCumplimientoId == Guid.Empty)
        {
            return Error.Funcional(
                AlertaCumplimiento.CodigoErrorDatos,
                "El identificador de la alerta de cumplimiento es obligatorio.");
        }

        var alerta = await alertas.ObtenerPorId(tx, comando.AlertaCumplimientoId, ct).ConfigureAwait(false);
        if (alerta is null)
        {
            return Error.Funcional(
                CodigoErrorAlertaNoEncontrada,
                "La alerta de cumplimiento indicada no existe.");
        }

        if (comando.ResponsableId == Guid.Empty ||
            !await alertas.ExisteUsuarioActivo(tx, comando.ResponsableId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                CodigoErrorResponsableInexistente,
                "El usuario responsable designado no existe o no se encuentra activo.");
        }

        if (comando.EvidenciaArchivoId is { } archivoId &&
            (archivoId == Guid.Empty || !await alertas.ExisteArchivoDigital(tx, archivoId, ct).ConfigureAwait(false)))
        {
            return Error.Funcional(
                CodigoErrorEvidenciaInexistente,
                "El archivo digital de evidencia referenciado no existe.");
        }

        var gestionadaRes = alerta.Gestionar(
            comando.ResponsableId,
            comando.AccionCorrectiva,
            esActorHumano: !sesion.EsSistema,
            comando.EvidenciaArchivoId);
        if (gestionadaRes.EsFallo)
        {
            return gestionadaRes.Error;
        }

        var alertaActualizada = gestionadaRes.Valor;
        await alertas.ActualizarGestion(tx, alertaActualizada, ct).ConfigureAwait(false);

        var contextoRes = await ConstruirDtoAsync(tx, alertaActualizada, ct).ConfigureAwait(false);
        if (contextoRes.EsFallo)
        {
            return contextoRes.Error;
        }

        return new SalidaComando<AlertaCumplimientoDto>(
            alertaActualizada.AlertaCumplimientoId.ToString("D"),
            contextoRes.Valor);
    }

    private async Task<Resultado<SalidaComando<AlertaCumplimientoDto>>> EjecutarCerrarAsync(
        ITransaccionUnidadDeTrabajo tx,
        CerrarAlertaCumplimientoComando comando,
        CancellationToken ct)
    {
        if (comando.AlertaCumplimientoId == Guid.Empty)
        {
            return Error.Funcional(
                AlertaCumplimiento.CodigoErrorDatos,
                "El identificador de la alerta de cumplimiento es obligatorio.");
        }

        var alerta = await alertas.ObtenerPorId(tx, comando.AlertaCumplimientoId, ct).ConfigureAwait(false);
        if (alerta is null)
        {
            return Error.Funcional(
                CodigoErrorAlertaNoEncontrada,
                "La alerta de cumplimiento indicada no existe.");
        }

        if (comando.EvidenciaArchivoId is { } archivoId &&
            (archivoId == Guid.Empty || !await alertas.ExisteArchivoDigital(tx, archivoId, ct).ConfigureAwait(false)))
        {
            return Error.Funcional(
                CodigoErrorEvidenciaInexistente,
                "El archivo digital de evidencia referenciado no existe.");
        }

        var evalOrigen = await alertas.ObtenerEvaluacionPorId(tx, alerta.EvaluacionId, ct).ConfigureAwait(false);
        if (evalOrigen is null)
        {
            return Error.Funcional(
                CodigoErrorEvaluacionNoEncontrada,
                "La evaluación de cumplimiento asociada a la alerta no existe.");
        }

        var ultimaEval = await alertas.ObtenerUltimaEvaluacionPorRegla(tx, evalOrigen.ReglaId, ct).ConfigureAwait(false)
            ?? evalOrigen;
        var incumplimientoPersiste = string.Equals(
            ultimaEval.Resultado,
            ResultadoIncumple,
            StringComparison.OrdinalIgnoreCase);

        var cierreRes = alerta.Cerrar(
            comando.JustificacionCierre,
            incumplimientoPersiste,
            esActorHumano: !sesion.EsSistema,
            comando.EvidenciaArchivoId);
        if (cierreRes.EsFallo)
        {
            return cierreRes.Error;
        }

        var alertaActualizada = cierreRes.Valor;
        await alertas.ActualizarGestion(tx, alertaActualizada, ct).ConfigureAwait(false);

        var regla = await reglas.ObtenerPorId(tx, evalOrigen.ReglaId, ct).ConfigureAwait(false);
        if (regla is null)
        {
            return Error.Funcional(
                "E-REG-REGLA-INEXISTENTE",
                "La regla de cumplimiento asociada a la alerta no existe.");
        }

        var dto = ProyectarDto(alertaActualizada, regla, ultimaEval, incumplimientoPersiste);
        return new SalidaComando<AlertaCumplimientoDto>(
            alertaActualizada.AlertaCumplimientoId.ToString("D"),
            dto);
    }

    private async Task<Resultado<AlertaCumplimientoDto>> ConstruirDtoAsync(
        ITransaccionUnidadDeTrabajo tx,
        AlertaCumplimiento alerta,
        CancellationToken ct)
    {
        var evalOrigen = await alertas.ObtenerEvaluacionPorId(tx, alerta.EvaluacionId, ct).ConfigureAwait(false);
        if (evalOrigen is null)
        {
            return Error.Funcional(
                CodigoErrorEvaluacionNoEncontrada,
                "La evaluación de cumplimiento asociada a la alerta no existe.");
        }

        var ultimaEval = await alertas.ObtenerUltimaEvaluacionPorRegla(tx, evalOrigen.ReglaId, ct).ConfigureAwait(false)
            ?? evalOrigen;
        var regla = await reglas.ObtenerPorId(tx, evalOrigen.ReglaId, ct).ConfigureAwait(false);
        if (regla is null)
        {
            return Error.Funcional(
                "E-REG-REGLA-INEXISTENTE",
                "La regla de cumplimiento asociada a la alerta no existe.");
        }

        var incumple = string.Equals(ultimaEval.Resultado, ResultadoIncumple, StringComparison.OrdinalIgnoreCase);
        return ProyectarDto(alerta, regla, ultimaEval, incumple);
    }

    private static AlertaCumplimientoDto ProyectarDto(
        AlertaCumplimiento alerta,
        ReglaCumplimiento regla,
        EvaluacionCumplimientoResumen evaluacionVigente,
        bool incumplimientoPersiste) =>
        new(
            alerta.AlertaCumplimientoId,
            alerta.EvaluacionId,
            regla.ReglaId,
            regla.Codigo,
            regla.Descripcion,
            regla.SeveridadComoTexto(),
            evaluacionVigente.FechaCorte,
            evaluacionVigente.ValorMedido,
            evaluacionVigente.ValorLimite,
            evaluacionVigente.Resultado,
            alerta.FechaUtc,
            alerta.EstadoComoTexto(),
            alerta.ResponsableId,
            alerta.Justificacion,
            alerta.EvidenciaArchivoId,
            incumplimientoPersiste);

    private sealed class EstrategiaGestionarAlerta(
        ServicioAtenderAlertasDeCumplimiento servicio,
        GestionarAlertaCumplimientoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<AlertaCumplimientoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionGestionar;
        public string EntidadTabla => TablaAlerta;
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<AlertaCumplimientoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarGestionarAsync(transaccion, comando, ct);
    }

    private sealed class EstrategiaCerrarAlerta(
        ServicioAtenderAlertasDeCumplimiento servicio,
        CerrarAlertaCumplimientoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<AlertaCumplimientoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionCerrar;
        public string EntidadTabla => TablaAlerta;
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<AlertaCumplimientoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarCerrarAsync(transaccion, comando, ct);
    }
}
