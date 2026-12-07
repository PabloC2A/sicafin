using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.D8;

/// <summary>Consulta de solo lectura para cuadrar los auxiliares operativos contra el mayor contable (<c>SCRUM-55</c>).</summary>
public sealed record CuadrarAuxiliaresConsulta(
    DateOnly FechaCorte,
    Guid? PeriodoContableId = null);

/// <summary>Proyección libre de dominio de una transacción sin asiento contable aprobado equivalente.</summary>
public sealed record TransaccionSinAsientoDto(
    Guid TransaccionId,
    string Comprobante,
    DateOnly FechaContable,
    long ValorCentavos,
    Guid? AsientoId,
    string? EstadoAsiento,
    long? TotalDebeAsientoCentavos);

/// <summary>Proyección libre de dominio de una discrepancia interna en <c>v_aho_conciliacion_saldos</c>.</summary>
public sealed record DiscrepanciaSaldoAhorroDto(
    Guid CuentaAhorroId,
    Guid ComponenteId,
    long SaldoGuardadoCentavos,
    long SaldoMovimientosCentavos,
    long DiferenciaCentavos);

/// <summary>Proyección libre de dominio de la conciliación de un auxiliar contra su cuenta contable del mayor.</summary>
public sealed record DiferenciaCuadreAuxiliarDto(
    string Auxiliar,
    string CodigoCuenta,
    string NombreCuenta,
    long SaldoAuxiliarCentavos,
    long SaldoMayorCentavos,
    long DiferenciaCentavos,
    bool Cuadra,
    string FuenteMayor);

/// <summary>Resultado consolidado del cuadre de auxiliares con la contabilidad (<c>SCRUM-55</c>, <c>CU-D8.3</c>).</summary>
public sealed record CuadreAuxiliaresDto(
    DateOnly FechaCorte,
    Guid? PeriodoContableId,
    bool IntegridadAprobada,
    bool AuxiliaresCuadrados,
    IReadOnlyList<TransaccionSinAsientoDto> TransaccionesSinAsiento,
    IReadOnlyList<DiscrepanciaSaldoAhorroDto> DiscrepanciasAhorro,
    IReadOnlyList<DiferenciaCuadreAuxiliarDto> Partidas,
    IReadOnlyList<DiferenciaCuadreAuxiliarDto> Diferencias);

/// <summary>
/// Caso de uso <c>CU-D8.3 Cuadrar auxiliares con la contabilidad</c> (<c>SCRUM-55</c>).
/// Operación de solo lectura que verifica primero la contabilización atómica (<c>CA-2</c>) y luego concilia
/// todos los auxiliares contra el mayor contable (<c>CA-1</c>) dentro de una lectura consistente
/// <c>BEGIN IMMEDIATE</c> sin escribir en <c>aud_comando_procesado</c> (<c>CA-4</c>).
/// </summary>
public sealed class ServicioCuadrarAuxiliaresConLaContabilidad(
    IUnidadDeTrabajo unidadDeTrabajo,
    ITraductorErrores traductorErrores,
    ICuadreAuxiliaresRepositorio cuadres,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    GeneradorAsientos? generadorAsientos = null)
{
    /// <summary>Permiso requerido para ejecutar el cuadre de auxiliares con la contabilidad.</summary>
    public const string PermisoCuadrarAuxiliares = "d8.cuadrar_auxiliares_con_la_contabilidad";

    private const string RolContador = "CONTADOR";
    private readonly GeneradorAsientos _generadorAsientos = generadorAsientos ?? new GeneradorAsientos();

    /// <summary>
    /// Verifica la integridad contable y concilia los saldos auxiliares contra el mayor al corte elegido.
    /// </summary>
    public async Task<RespuestaAplicacion<CuadreAuxiliaresDto>> CuadrarAuxiliares(
        CuadrarAuxiliaresConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return RespuestaAplicacion.Fallo<CuadreAuxiliaresDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para cuadrar los auxiliares con la contabilidad.");
        }

        if (consulta.FechaCorte == default)
        {
            return RespuestaAplicacion.Fallo<CuadreAuxiliaresDto>(
                CodigosError.PersistenciaValidacion,
                "Indique una fecha de corte válida para cuadrar los auxiliares.");
        }

        if (consulta.PeriodoContableId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<CuadreAuxiliaresDto>(
                CodigosError.PersistenciaValidacion,
                "El identificador del periodo contable no es válido.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

            var autorizacion = await AutorizarContadorAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return RespuestaAplicacion.Fallo<CuadreAuxiliaresDto>(
                    autorizacion.Error.Codigo,
                    autorizacion.Error.Mensaje,
                    autorizacion.Error.Tipo == TipoError.Tecnico);
            }

            PeriodoCorteContable? periodo;
            if (consulta.PeriodoContableId is { } periodoId)
            {
                periodo = await cuadres.ObtenerPeriodoPorId(tx, periodoId, ct).ConfigureAwait(false);
                if (periodo is null)
                {
                    return RespuestaAplicacion.Fallo<CuadreAuxiliaresDto>(
                        CodigosError.Con008,
                        "El periodo contable indicado para el cuadre no existe.");
                }
            }
            else
            {
                periodo = await cuadres.ObtenerPeriodoPorFecha(tx, consulta.FechaCorte, ct).ConfigureAwait(false);
            }

            var transaccionesSinAsiento = await cuadres
                .ListarTransaccionesSinAsiento(tx, consulta.FechaCorte, ct)
                .ConfigureAwait(false);

            var integridad = _generadorAsientos.VerificarIntegridad(transaccionesSinAsiento);
            if (!integridad.Integra)
            {
                var resultadoIncompleto = EvaluadorCuadreAuxiliares.Evaluar(
                    consulta.FechaCorte,
                    periodo?.PeriodoContableId,
                    integridad,
                    Array.Empty<DiscrepanciaSaldoAhorro>(),
                    Array.Empty<PartidaAuxiliarContable>());

                return RespuestaAplicacion.Exito(Proyectar(resultadoIncompleto));
            }

            var discrepanciasAhorro = await cuadres.ListarDiscrepanciasAhorro(tx, ct).ConfigureAwait(false);
            var partidas = await cuadres
                .ConsultarPartidasAuxiliaresContraMayor(tx, consulta.FechaCorte, periodo?.PeriodoContableId, ct)
                .ConfigureAwait(false);

            var resultado = EvaluadorCuadreAuxiliares.Evaluar(
                consulta.FechaCorte,
                periodo?.PeriodoContableId,
                integridad,
                discrepanciasAhorro,
                partidas);

            return RespuestaAplicacion.Exito(Proyectar(resultado));
        }
        catch (DbException ex)
        {
            var error = traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<CuadreAuxiliaresDto>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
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
            !rolesYPermisos.Permisos.Contains(PermisoCuadrarAuxiliares, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso para cuadrar los auxiliares con la contabilidad.");
        }

        return Resultado.Exito();
    }

    private static CuadreAuxiliaresDto Proyectar(ResultadoCuadreAuxiliares resultado) =>
        new(
            resultado.FechaCorte,
            resultado.PeriodoContableId,
            resultado.IntegridadAprobada,
            resultado.AuxiliaresCuadrados,
            resultado.TransaccionesSinAsiento
                .Select(static t => new TransaccionSinAsientoDto(
                    t.TransaccionId,
                    t.Comprobante,
                    t.FechaContable,
                    t.Valor.Centavos,
                    t.AsientoId,
                    t.EstadoAsiento,
                    t.TotalDebeAsiento?.Centavos))
                .ToArray(),
            resultado.DiscrepanciasAhorro
                .Select(static d => new DiscrepanciaSaldoAhorroDto(
                    d.CuentaAhorroId,
                    d.ComponenteId,
                    d.SaldoGuardado.Centavos,
                    d.SaldoMovimientos.Centavos,
                    d.Diferencia.Centavos))
                .ToArray(),
            resultado.Partidas.Select(ProyectarPartida).ToArray(),
            resultado.Diferencias.Select(ProyectarPartida).ToArray());

    private static DiferenciaCuadreAuxiliarDto ProyectarPartida(DiferenciaCuadreAuxiliar partida) =>
        new(
            partida.Auxiliar,
            partida.CodigoCuenta,
            partida.NombreCuenta,
            partida.SaldoAuxiliar.Centavos,
            partida.SaldoMayor.Centavos,
            partida.Diferencia.Centavos,
            partida.Cuadra,
            partida.FuenteMayor);
}
