using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.AuditoriaInterna;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.RiesgoCrediticio;


namespace SICAFIN.Aplicacion.D14;

/// <summary>
/// Consulta de solo lectura para seleccionar y evaluar la muestra priorizada de expedientes
/// de cartera en un período (<c>SCRUM-121 / CU-D14.3</c>).
/// </summary>
public sealed record SeleccionarMuestraCarteraConsulta(
    DateOnly FechaDesde,
    DateOnly FechaHasta,
    int TamanoMuestra = 25);

/// <summary>Elemento candidato de muestra con indicadores de riesgo (solo primitivos).</summary>
public sealed record ElementoMuestraCarteraDto(
    Guid ExpedienteCreditoId,
    Guid CreditoId,
    string NumeroOperacion,
    Guid SocioId,
    DateOnly FechaConcesion,
    long SaldoCapital,
    long DiasMora,
    string EstadoCartera,
    string EstadoExpediente,
    bool EsVinculado,
    int CantidadExcepciones,
    bool TieneConflictoInteresAprobacion,
    string ResultadoSugerido,
    string ObservacionesSugeridas);

/// <summary>Resultado de solo lectura de selección de muestra e indicadores calculados (solo primitivos).</summary>
public sealed record MuestraCarteraDto(
    DateOnly FechaDesde,
    DateOnly FechaHasta,
    int TotalCreditosPeriodo,
    long MorosidadAmpliada,
    long CoberturaProvisiones,
    IReadOnlyList<ElementoMuestraCarteraDto> Elementos);

/// <summary>Entrada de revisión para un expediente elegido en la muestra (<c>SCRUM-121</c>).</summary>
public sealed record ExpedienteRevisadoEntrada(
    Guid ExpedienteCreditoId,
    string Resultado,
    string? Observaciones = null);

/// <summary>Comando idempotente para registrar la revisión de cartera y su muestra (<c>SCRUM-121 / CU-D14.3</c>).</summary>
public sealed record RevisarCarteraComando(
    Guid ComandoId,
    string Periodicidad,
    DateOnly FechaDesde,
    DateOnly FechaHasta,
    string Conclusiones,
    IReadOnlyList<ExpedienteRevisadoEntrada> Expedientes,
    long? MorosidadAmpliada = null,
    long? CoberturaProvisiones = null);

/// <summary>Proyección de un expediente revisado (solo primitivos).</summary>
public sealed record RevisionExpedienteDto(
    Guid ExpedienteCreditoId,
    string Resultado,
    string? Observaciones);

/// <summary>Resultado confirmado de una revisión de cartera registrada (<c>SCRUM-121</c>).</summary>
public sealed record RevisionCarteraRegistradaDto(
    Guid RevisionCarteraId,
    string Periodicidad,
    DateOnly FechaCorte,
    long MorosidadAmpliada,
    long CoberturaProvisiones,
    string Conclusiones,
    Guid RevisadoPor,
    IReadOnlyList<RevisionExpedienteDto> Expedientes,
    string Huella);

/// <summary>Proyección de solo lectura de una revisión de cartera consultada (solo primitivos).</summary>
public sealed record RevisionCarteraDetalleDto(
    Guid RevisionCarteraId,
    string Periodicidad,
    DateOnly FechaCorte,
    long MorosidadAmpliada,
    long CoberturaProvisiones,
    string Conclusiones,
    Guid RevisadoPor,
    IReadOnlyList<RevisionExpedienteDto> Expedientes);

/// <summary>
/// Caso de uso <c>CU-D14.3 Revisar cartera</c> (<c>SD-D14.3</c>, <c>SCRUM-121</c>):
/// selecciona la muestra priorizada por factores de riesgo (vinculados, conflicto de interés,
/// excepciones, morosidad y expedientes incompletos) y registra la revisión de cartera junto
/// con el resultado de cada expediente evaluado por un auditor independiente (<c>DEC-103</c>).
/// </summary>
public sealed class ServicioRevisarCartera(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IRevisionCarteraRepositorio repositorio,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores)
{
    public const string RolAuditor = Auditor.RolAuditor;
    public const string PermisoRevisarCartera = "d14.revisar_cartera";
    public const int LimiteMuestra = 500;

    public const string OperacionRevisarCartera = "D14.RevisarCartera";

    public const string CodigoErrorSesion = "E-SEG-SESION";
    public const string CodigoErrorPermiso = "E-SEG-PERMISO";
    public const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    public const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    public const string CodigoErrorRevisionNoEncontrada = "E-AUD-REVISION-CARTERA-NO-ENCONTRADA";
    public const string CodigoErrorExpedienteNoEncontrado = "E-AUD-EXPEDIENTE-NO-ENCONTRADO";

    private const string TablaRevisionCartera = "cre_revision_cartera";

    /// <summary>
    /// Selecciona y evalúa en solo lectura la muestra priorizada de cartera para el período
    /// (<c>IUnidadDeTrabajo</c> <c>BEGIN IMMEDIATE</c>).
    /// </summary>
    public async Task<Resultado<MuestraCarteraDto>> SeleccionarMuestraCartera(
        SeleccionarMuestraCarteraConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (consulta.FechaHasta < consulta.FechaDesde)
        {
            return Error.Funcional(
                RevisionCartera.CodigoErrorDatos,
                "La fecha final del período a revisar no puede ser anterior a la fecha inicial.");
        }

        if (consulta.TamanoMuestra <= 0 || consulta.TamanoMuestra > LimiteMuestra)
        {
            return Error.Funcional(
                RevisionCartera.CodigoErrorMuestra,
                $"El tamaño de la muestra de cartera debe estar entre 1 y {LimiteMuestra} expedientes.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizacion = await AutorizarAuditor(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return autorizacion.Error;
            }

            var universo = await _repositorio
                .ListarCandidatosMuestraPeriodo(tx, consulta.FechaDesde, consulta.FechaHasta, ct)
                .ConfigureAwait(false);

            if (universo.Count == 0)
            {
                return Error.Funcional(
                    RevisionCartera.CodigoErrorSinCreditos,
                    "No existen créditos con expediente concedidos en el período indicado.");
            }

            var cortes = await _repositorio
                .ListarCortesParaIndicadores(tx, consulta.FechaHasta, ct)
                .ConfigureAwait(false);
            var indicadores = RevisionCartera.CalcularIndicadores(cortes);

            var seleccionados = RevisionCartera.SeleccionarMuestra(universo, consulta.TamanoMuestra);
            var elementos = seleccionados
                .Select(c =>
                {
                    var eval = RevisionCartera.EvaluarExpedienteMuestra(c);
                    return new ElementoMuestraCarteraDto(
                        c.ExpedienteCreditoId,
                        c.CreditoId,
                        c.NumeroOperacion,
                        c.SocioId,
                        c.FechaConcesion,
                        c.SaldoCapital,
                        c.DiasMora,
                        c.EstadoCartera,
                        c.EstadoExpediente,
                        c.EsVinculado,
                        c.CantidadExcepciones,
                        c.TieneConflictoInteresAprobacion,
                        eval.ResultadoSugerido,
                        eval.ResumenHallazgos);
                })
                .ToArray();

            return new MuestraCarteraDto(
                consulta.FechaDesde,
                consulta.FechaHasta,
                universo.Count,
                indicadores.MorosidadAmpliada,
                indicadores.CoberturaProvisiones,
                elementos);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public async Task<RespuestaAplicacion<MuestraCarteraDto>> SeleccionarMuestraCarteraParaServicio(
        SeleccionarMuestraCarteraConsulta consulta,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await SeleccionarMuestraCartera(consulta, ct).ConfigureAwait(false));

    /// <summary>
    /// Registra la revisión periódica de cartera y los resultados de su muestra de expedientes
    /// (<c>ServicioRevisarCartera.revisarCartera</c>, <c>CA-1</c>, <c>CA-2</c>, <c>CA-3</c>).
    /// </summary>
    public Task<Resultado<RevisionCarteraRegistradaDto>> RevisarCartera(
        RevisarCarteraComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRevisarCartera(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<RevisionCarteraRegistradaDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<RevisionCarteraRegistradaDto>> RevisarCarteraParaServicio(
        RevisarCarteraComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRevisarCartera(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<RevisionCarteraRegistradaDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Consulta de solo lectura de una revisión de cartera y sus expedientes evaluados.</summary>
    public async Task<Resultado<RevisionCarteraDetalleDto>> ConsultarRevisionCartera(
        Guid revisionCarteraId,
        CancellationToken ct = default)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (revisionCarteraId == Guid.Empty)
        {
            return Error.Funcional(
                RevisionCartera.CodigoErrorDatos,
                "El identificador de la revisión de cartera es obligatorio.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizacion = await AutorizarAuditor(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return autorizacion.Error;
            }

            var revision = await _repositorio
                .ObtenerRevisionCarteraPorId(tx, revisionCarteraId, ct)
                .ConfigureAwait(false);
            if (revision is null)
            {
                return Error.Funcional(
                    CodigoErrorRevisionNoEncontrada,
                    "No se encontró la revisión de cartera solicitada.");
            }

            return new RevisionCarteraDetalleDto(
                revision.RevisionCarteraId,
                revision.Periodicidad,
                revision.FechaCorte,
                revision.MorosidadAmpliada,
                revision.CoberturaProvisiones,
                revision.Conclusiones,
                revision.RevisadoPor,
                revision.Expedientes
                    .Select(e => new RevisionExpedienteDto(e.ExpedienteCreditoId, e.Resultado, e.Observaciones))
                    .ToArray());
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public async Task<RespuestaAplicacion<RevisionCarteraDetalleDto>> ConsultarRevisionCarteraParaServicio(
        Guid revisionCarteraId,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ConsultarRevisionCartera(revisionCarteraId, ct).ConfigureAwait(false));

    private Resultado<EstrategiaRevisarCartera> PrepararEstrategiaRevisarCartera(RevisarCarteraComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.FechaHasta < comando.FechaDesde)
        {
            return Error.Funcional(
                RevisionCartera.CodigoErrorDatos,
                "La fecha de corte no puede ser anterior a la fecha inicial del período.");
        }

        if (comando.Expedientes is null || comando.Expedientes.Count == 0)
        {
            return Error.Funcional(
                RevisionCartera.CodigoErrorMuestra,
                "Debe incluir al menos un expediente en la muestra de revisión de cartera.");
        }

        var huella = CalcularHuella(new
        {
            Periodicidad = comando.Periodicidad?.Trim().ToUpperInvariant(),
            comando.FechaDesde,
            comando.FechaHasta,
            comando.MorosidadAmpliada,
            comando.CoberturaProvisiones,
            Conclusiones = comando.Conclusiones?.Trim(),
            Expedientes = comando.Expedientes
                .Select(e => new
                {
                    e.ExpedienteCreditoId,
                    Resultado = e.Resultado?.Trim().ToUpperInvariant(),
                    Observaciones = string.IsNullOrWhiteSpace(e.Observaciones) ? null : e.Observaciones.Trim(),
                })
                .ToArray(),
        });

        return new EstrategiaRevisarCartera(this, comando, actor.Valor, huella);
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

    private async Task<Resultado> AutorizarAuditor(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorPermiso,
                "Se requiere el rol Auditor para revisar cartera.");
        }

        var independencia = RevisionCartera.ValidarIndependencia(rolesYPermisos.Roles);
        if (independencia.EsFallo)
        {
            return independencia.Error;
        }

        if (!rolesYPermisos.Permisos.Contains(PermisoRevisarCartera, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorPermiso,
                "El usuario no posee el permiso requerido para revisar cartera.");
        }

        return Resultado.Exito();
    }

    private static string CalcularHuella<T>(T carga)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(carga);
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private static Resultado<T> ValidarHuellaIdempotencia<T>(
        ComandoProcesado existente,
        string huellaEsperada,
        Func<T, string> obtenerHuella)
    {
        var dto = existente.Como<T>();
        return string.Equals(obtenerHuella(dto), huellaEsperada, StringComparison.Ordinal)
            ? dto
            : Error.Funcional(
                CodigoErrorIdempotenciaConflicto,
                "El identificador del comando ya fue procesado con parámetros distintos.");
    }

    private sealed class EstrategiaRevisarCartera(
        ServicioRevisarCartera servicio,
        RevisarCarteraComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<RevisionCarteraRegistradaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRevisarCartera;

        public string EntidadTabla => TablaRevisionCartera;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarAuditor(tx, actorId, ct);

        public Resultado<RevisionCarteraRegistradaDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<RevisionCarteraRegistradaDto>(existente, huella, d => d.Huella);

        public async Task<Resultado<SalidaComando<RevisionCarteraRegistradaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var hayCreditos = await servicio._repositorio
                .ExistenCreditosConcedidosEnPeriodo(tx, comando.FechaDesde, comando.FechaHasta, ct)
                .ConfigureAwait(false);
            if (!hayCreditos)
            {
                return Error.Funcional(
                    RevisionCartera.CodigoErrorSinCreditos,
                    "No existen créditos concedidos en el período indicado para revisar cartera.");
            }

            var expedienteIds = comando.Expedientes.Select(e => e.ExpedienteCreditoId).ToArray();
            var idsUnicos = expedienteIds.Distinct().ToArray();
            if (idsUnicos.Length != expedienteIds.Length)
            {
                return Error.Funcional(
                    RevisionCartera.CodigoErrorExpediente,
                    "La muestra no puede contener expedientes de crédito duplicados.");
            }

            var existentes = await servicio._repositorio
                .ObtenerCandidatosPorExpedientes(tx, idsUnicos, ct)
                .ConfigureAwait(false);
            if (existentes.Count != idsUnicos.Length)
            {
                return Error.Funcional(
                    CodigoErrorExpedienteNoEncontrado,
                    "Uno o más expedientes de crédito incluidos en la muestra no existen.");
            }

            long morosidadAmpliada;
            long coberturaProvisiones;
            if (comando.MorosidadAmpliada.HasValue && comando.CoberturaProvisiones.HasValue)
            {
                morosidadAmpliada = comando.MorosidadAmpliada.Value;
                coberturaProvisiones = comando.CoberturaProvisiones.Value;
            }
            else
            {
                var cortes = await servicio._repositorio
                    .ListarCortesParaIndicadores(tx, comando.FechaHasta, ct)
                    .ConfigureAwait(false);
                var calculados = RevisionCartera.CalcularIndicadores(cortes);
                morosidadAmpliada = comando.MorosidadAmpliada ?? calculados.MorosidadAmpliada;
                coberturaProvisiones = comando.CoberturaProvisiones ?? calculados.CoberturaProvisiones;
            }

            var revisionRes = RevisionCartera.Crear(
                comando.Periodicidad,
                comando.FechaHasta,
                morosidadAmpliada,
                coberturaProvisiones,
                comando.Conclusiones,
                actorId);
            if (revisionRes.EsFallo)
            {
                return revisionRes.Error;
            }

            var revision = revisionRes.Valor;
            foreach (var entrada in comando.Expedientes)
            {
                var expRes = revision.RevisarExpediente(
                    entrada.ExpedienteCreditoId,
                    entrada.Resultado,
                    entrada.Observaciones);
                if (expRes.EsFallo)
                {
                    return expRes.Error;
                }
            }

            await servicio._repositorio.InsertarRevisionCartera(tx, revision, ct).ConfigureAwait(false);
            foreach (var expediente in revision.Expedientes)
            {
                await servicio._repositorio.InsertarRevisionExpediente(tx, expediente, ct).ConfigureAwait(false);
            }

            var expedientesDto = revision.Expedientes
                .Select(e => new RevisionExpedienteDto(e.ExpedienteCreditoId, e.Resultado, e.Observaciones))
                .ToArray();

            var dto = new RevisionCarteraRegistradaDto(
                revision.RevisionCarteraId,
                revision.Periodicidad,
                revision.FechaCorte,
                revision.MorosidadAmpliada,
                revision.CoberturaProvisiones,
                revision.Conclusiones,
                revision.RevisadoPor,
                expedientesDto,
                huella);

            return new SalidaComando<RevisionCarteraRegistradaDto>(revision.RevisionCarteraId.ToString("D"), dto);
        }
    }

    private readonly IRevisionCarteraRepositorio _repositorio = repositorio;
}
