using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Aplicacion.D8;

/// <summary>
/// Comando idempotente para cerrar un periodo contable mensual (<c>SCRUM-57</c>, <c>CU-D8.4</c>).
/// </summary>
public sealed record CerrarPeriodoContableComando(
    Guid ComandoId,
    Guid PeriodoContableId,
    string? DirectorioRespaldo = null);

/// <summary>
/// Proyección libre de dominio devuelta y almacenada para idempotencia del cierre de periodo contable (<c>SCRUM-57</c>).
/// </summary>
public sealed record CierrePeriodoContableDto(
    Guid PeriodoContableId,
    Guid EjercicioId,
    int Anio,
    int Mes,
    DateOnly FechaCorte,
    string Estado,
    Guid CerradoPor,
    DateTimeOffset FechaCierreUtc,
    int CantidadSaldosCongelados,
    int CantidadCortesAhorroCongelados,
    Guid? SiguientePeriodoContableId,
    int? SiguienteMes,
    string RutaRespaldo,
    string HuellaRespaldoSha256);

/// <summary>
/// Caso de uso <c>CU-D8.4 Cerrar periodo contable</c> (<c>SCRUM-57</c>):
/// verifica la integridad y el cuadre de auxiliares (<c>SCRUM-55</c>), genera respaldo cifrado automático
/// previo al cierre (<c>RNF-12</c>), congela <c>con_saldo_contable</c> y <c>aho_corte_cuenta_ahorro</c>,
/// cierra el periodo de forma irreversible (<c>ES-08</c>) y abre el periodo del mes siguiente salvo en diciembre.
/// </summary>
public sealed class ServicioCerrarPeriodoContable(
    EjecutorComandoIdempotente ejecutor,
    IPeriodoContableRepositorio periodos,
    IEjercicioRepositorio ejercicios,
    ISaldoContableRepositorio saldos,
    ICorteCuentaAhorroRepositorio cortesAhorro,
    ICuadreAuxiliaresRepositorio cuadres,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    TimeProvider reloj,
    IRespaldoBase respaldoBase,
    GeneradorAsientos? generadorAsientos = null,
    DirectorioRespaldos? directorioRespaldos = null)
{
    /// <summary>Permiso requerido para ejecutar el cierre de periodo contable.</summary>
    public const string PermisoCerrarPeriodoContable = "d8.cerrar_periodo_contable";

    private const string RolContador = "CONTADOR";
    private const string TablaPeriodo = "con_periodo_contable";
    private const string TipoCierreRespaldo = "cierre_periodo";

    private readonly GeneradorAsientos _generadorAsientos = generadorAsientos ?? new GeneradorAsientos();

    /// <summary>Ejecuta el cierre mensual de un periodo contable de forma atómica e idempotente.</summary>
    public Task<RespuestaAplicacion<CierrePeriodoContableDto>> CerrarPeriodo(
        CerrarPeriodoContableComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<CierrePeriodoContableDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para cerrar un periodo contable."));
        }

        if (!string.IsNullOrWhiteSpace(comando.DirectorioRespaldo))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<CierrePeriodoContableDto>(
                "E-OPE-RESPALDO-RUTA",
                "El directorio de respaldos se configura en el servidor."));
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaCerrarPeriodo(this, comando, actorId), ct);
    }

    private bool TryObtenerActorAutenticado(out Guid actorId)
    {
        if (sesion.Autenticada &&
            !sesion.EsSistema &&
            sesion.UsuarioId is { } id &&
            id != Guid.Empty &&
            sesion.SesionId is { } sesionId &&
            sesionId != Guid.Empty)
        {
            actorId = id;
            return true;
        }

        actorId = Guid.Empty;
        return false;
    }

    private async Task<Resultado> AutorizarContadorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolContador, StringComparer.Ordinal) ||
            !rolesYPermisos.Permisos.Contains(PermisoCerrarPeriodoContable, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso para cerrar el periodo contable.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<CierrePeriodoContableDto>>> EjecutarCierreAsync(
        ITransaccionUnidadDeTrabajo tx,
        CerrarPeriodoContableComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (comando.PeriodoContableId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Seleccione un periodo contable válido para cerrar.");
        }

        var periodo = await periodos.ObtenerPorId(tx, comando.PeriodoContableId, ct).ConfigureAwait(false);
        if (periodo is null)
        {
            return Error.Funcional(
                CodigosError.Con008,
                "El periodo contable indicado no existe.");
        }

        var borradores = await periodos.ContarAsientosEnBorrador(tx, periodo.PeriodoContableId, ct).ConfigureAwait(false);

        var transaccionesSinAsiento = await cuadres
            .ListarTransaccionesSinAsiento(tx, periodo.FechaCorte, ct)
            .ConfigureAwait(false);

        var integridad = _generadorAsientos.VerificarIntegridad(transaccionesSinAsiento);
        var auxiliaresCuadrados = false;
        if (integridad.Integra)
        {
            var discrepanciasAhorro = await cuadres.ListarDiscrepanciasAhorro(tx, ct).ConfigureAwait(false);
            var partidas = await cuadres
                .ConsultarPartidasAuxiliaresContraMayor(tx, periodo.FechaCorte, periodo.PeriodoContableId, ct)
                .ConfigureAwait(false);

            var evaluacion = EvaluadorCuadreAuxiliares.Evaluar(
                periodo.FechaCorte,
                periodo.PeriodoContableId,
                integridad,
                discrepanciasAhorro,
                partidas);

            auxiliaresCuadrados = evaluacion.AuxiliaresCuadrados;
        }

        var ahoraUtc = reloj.GetUtcNow().ToUniversalTime();
        var resultadoCierre = periodo.Cerrar(
            actorId,
            ahoraUtc,
            borradores,
            integridad.Integra,
            auxiliaresCuadrados);

        if (resultadoCierre.EsFallo)
        {
            return resultadoCierre.Error;
        }

        // CA-3 / RNF-12: respaldo cifrado automático antes de congelar y cerrar.
        var rutaRespaldoDestino = ConstruirRutaRespaldo(directorioRespaldos, periodo, ahoraUtc);
        var respaldo = await respaldoBase.GenerarCopia(rutaRespaldoDestino, ct).ConfigureAwait(false);
        if (respaldo.EsFallo)
        {
            return respaldo.Error;
        }

        // Congelar saldos contables y fotos de ahorro mientras el periodo aún está abierto en BD.
        var saldosCongelados = await saldos.CalcularSaldosParaCierre(tx, periodo, ct).ConfigureAwait(false);
        await saldos.InsertarLote(tx, saldosCongelados, ct).ConfigureAwait(false);

        var cortesCongelados = await cortesAhorro.CalcularCortesParaCierre(tx, periodo, ct).ConfigureAwait(false);
        await cortesAhorro.InsertarLote(tx, cortesCongelados, ct).ConfigureAwait(false);

        // Cerrar el periodo de forma irreversible en con_periodo_contable.
        await periodos.ActualizarCierre(tx, periodo, ct).ConfigureAwait(false);

        // Abrir el periodo del mes siguiente salvo en diciembre (lo abre CU-D8.5).
        Guid? siguientePeriodoId = null;
        int? siguienteMes = periodo.SiguienteMesEnEjercicio();
        if (siguienteMes is { } mesSiguiente)
        {
            var existente = await periodos
                .ObtenerPorEjercicioYMes(tx, periodo.EjercicioId, mesSiguiente, ct)
                .ConfigureAwait(false);

            if (existente is not null)
            {
                siguientePeriodoId = existente.PeriodoContableId;
            }
            else
            {
                var ejercicio = await ejercicios.ObtenerPorId(tx, periodo.EjercicioId, ct).ConfigureAwait(false);
                if (ejercicio is null)
                {
                    return Error.Funcional(
                        CodigosError.Con008,
                        "No se encontró el ejercicio contable asociado al periodo.");
                }

                var apertura = ejercicio.AbrirPeriodo(mesSiguiente);
                if (apertura.EsFallo)
                {
                    return apertura.Error;
                }

                await periodos.Insertar(tx, apertura.Valor, ct).ConfigureAwait(false);
                siguientePeriodoId = apertura.Valor.PeriodoContableId;
            }
        }

        var dto = new CierrePeriodoContableDto(
            periodo.PeriodoContableId,
            periodo.EjercicioId,
            periodo.Anio,
            periodo.Mes,
            periodo.FechaCorte,
            periodo.EstadoSqlite,
            actorId,
            periodo.FechaCierre!.Value,
            saldosCongelados.Count,
            cortesCongelados.Count,
            siguientePeriodoId,
            siguienteMes,
            respaldo.Valor.Ruta,
            respaldo.Valor.HuellaSha256);

        return new SalidaComando<CierrePeriodoContableDto>(periodo.PeriodoContableId.ToString("D"), dto);
    }

    private static string ConstruirRutaRespaldo(
        DirectorioRespaldos? directorioRespaldos,
        PeriodoContable periodo,
        DateTimeOffset ahoraUtc)
    {
        var directorio = (directorioRespaldos ?? new DirectorioRespaldos()).Ruta;

        var nombreArchivo = string.Format(
            CultureInfo.InvariantCulture,
            "respaldo_{0}_{1:D4}{2:D2}_{3:yyyyMMdd}_{3:HHmmss}.db",
            TipoCierreRespaldo,
            periodo.Anio,
            periodo.Mes,
            ahoraUtc);

        return Path.Combine(directorio, nombreArchivo);
    }

    private sealed class EstrategiaCerrarPeriodo(
        ServicioCerrarPeriodoContable servicio,
        CerrarPeriodoContableComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<CierrePeriodoContableDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "D8.CerrarPeriodoContable";
        public string EntidadTabla => TablaPeriodo;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<CierrePeriodoContableDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarCierreAsync(transaccion, comando, actorId, ct);
    }
}
