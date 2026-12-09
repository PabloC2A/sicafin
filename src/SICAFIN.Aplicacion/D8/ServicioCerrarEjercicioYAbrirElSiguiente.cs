using System.Data.Common;
using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Aplicacion.D8;

/// <summary>Consulta para calcular el resultado y la propuesta de distribución antes del cierre anual (<c>SCRUM-114</c>).</summary>
public sealed record CerrarEjercicioComando(
    Guid EjercicioId,
    string BaseReparto = "AHORRO_PROMEDIO",
    long? PctReservaAprobadoMillonesimas = null);

/// <summary>Comando idempotente para aprobar el cierre del ejercicio y abrir el siguiente (<c>SCRUM-114</c>).</summary>
public sealed record AprobarCierreEjercicioComando(
    Guid ComandoId,
    Guid EjercicioId,
    Guid? ResolucionAsambleaId = null,
    Guid? AuditoriaControlId = null,
    string BaseReparto = "AHORRO_PROMEDIO",
    long? PctReservaAprobadoMillonesimas = null,
    string? DirectorioRespaldo = null);

/// <summary>Participación individual propuesta o aprobada para un socio (solo tipos primitivos).</summary>
public sealed record ExcedenteSocioDto(
    Guid SocioId,
    long BaseSocioCentavos,
    long ValorCentavos);

/// <summary>Propuesta de cierre anual y distribución de excedentes libre de tipos de dominio.</summary>
public sealed record PropuestaCierreEjercicioDto(
    Guid EjercicioId,
    int Anio,
    long ResultadoCentavos,
    long ExcedenteSociosCentavos,
    long UtilidadTercerosCentavos,
    bool EsExcedente,
    long PctReservaMinimoMillonesimas,
    long PctReservaAplicadoMillonesimas,
    long ValorReservaLegalCentavos,
    long MontoDistribuibleCentavos,
    string BaseReparto,
    IReadOnlyList<ExcedenteSocioDto> Socios);

/// <summary>Proyección devuelta y persistida para idempotencia de la aprobación del cierre anual (<c>SCRUM-114</c>).</summary>
public sealed record AprobarCierreEjercicioDto(
    Guid CierreId,
    Guid EjercicioId,
    int Anio,
    string EstadoEjercicio,
    long ResultadoCentavos,
    long ExcedenteSociosCentavos,
    long UtilidadTercerosCentavos,
    bool EsExcedente,
    Guid? ResolucionAsambleaId,
    Guid? AuditoriaControlId,
    Guid? ReservaId,
    long PctReservaMillonesimas,
    long ValorReservaLegalCentavos,
    Guid? AsientoCierreId,
    Guid? DistribucionId,
    string? BaseReparto,
    long MontoDistribuidoCentavos,
    IReadOnlyList<ExcedenteSocioDto> Socios,
    Guid SiguienteEjercicioId,
    int SiguienteAnio,
    Guid SiguientePrimerPeriodoId,
    string RutaRespaldo,
    string HuellaRespaldoSha256);

/// <summary>
/// Caso de uso <c>CU-D8.5 Cerrar ejercicio y abrir el siguiente</c> (<c>SCRUM-114</c>):
/// calcula resultados diferenciando <c>excedente_socios</c> de <c>utilidad_terceros</c> (LOEPS Art. 50),
/// simula y registra la reserva legal irrepartible (<c>RESERVA_EXCEDENTES_PCT</c>) y el reparto proporcional
/// al centavo, cierra el ejercicio anual y abre el ejercicio siguiente con su primer periodo mensual.
/// </summary>
public sealed class ServicioCerrarEjercicioYAbrirElSiguiente(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ITraductorErrores traductorErrores,
    IEjercicioRepositorio ejercicios,
    IPeriodoContableRepositorio periodos,
    ICierreEjercicioRepositorio cierres,
    IAsientoCierreRepositorio asientos,
    IParametrosVigentes parametros,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    TimeProvider reloj,
    IRespaldoBase respaldoBase,
    DirectorioRespaldos? directorioRespaldos = null)
{
    /// <summary>Permiso requerido para simular y aprobar el cierre anual de ejercicio.</summary>
    public const string PermisoCerrarEjercicio = "d8.cerrar_ejercicio_y_abrir_el_siguiente";

    private const string RolContador = "CONTADOR";
    private const string TablaCierreEjercicio = "con_cierre_ejercicio";
    private const string TipoCierreRespaldo = "cierre_ejercicio";

    /// <summary>
    /// Paso 1-3 del flujo: verifica los 12 periodos cerrados, calcula el resultado y retorna la propuesta
    /// de reserva legal y distribución entre socios sin mutar la base de datos.
    /// </summary>
    public async Task<RespuestaAplicacion<PropuestaCierreEjercicioDto>> CerrarEjercicio(
        CerrarEjercicioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return RespuestaAplicacion.Fallo<PropuestaCierreEjercicioDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para cerrar el ejercicio contable.");
        }

        if (comando.EjercicioId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<PropuestaCierreEjercicioDto>(
                CodigosError.PersistenciaValidacion,
                "Seleccione un ejercicio contable válido.");
        }

        var baseRepartoResultado = CierreEjercicio.ParsearBaseReparto(comando.BaseReparto);
        if (baseRepartoResultado.EsFallo)
        {
            return RespuestaAplicacion.Desde(Resultado<PropuestaCierreEjercicioDto>.Fallo(baseRepartoResultado.Error));
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

            var autorizado = await AutorizarContadorAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);
                return RespuestaAplicacion.Desde(Resultado<PropuestaCierreEjercicioDto>.Fallo(autorizado.Error));
            }

            var preparacion = await PrepararCierreAsync(
                tx,
                comando.EjercicioId,
                baseRepartoResultado.Valor,
                comando.PctReservaAprobadoMillonesimas,
                resolucionSimulada: Guid.CreateVersion7(),
                esSimulacion: true,
                ct).ConfigureAwait(false);

            await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);

            if (preparacion.EsFallo)
            {
                return RespuestaAplicacion.Desde(Resultado<PropuestaCierreEjercicioDto>.Fallo(preparacion.Error));
            }

            var datos = preparacion.Valor;
            var socios = datos.Cierre.DistribucionExcedente?.DetalleSocios
                .Select(static s => new ExcedenteSocioDto(s.SocioId, s.BaseSocio.Centavos, s.Valor.Centavos))
                .ToArray() ?? [];

            return RespuestaAplicacion.Exito(new PropuestaCierreEjercicioDto(
                datos.Ejercicio.EjercicioId,
                datos.Ejercicio.Anio,
                datos.Cierre.Resultado.Centavos,
                datos.Cierre.ExcedenteSocios.Centavos,
                datos.Cierre.UtilidadTerceros.Centavos,
                datos.Cierre.EsExcedente,
                datos.PctReservaMinimo.Millonesimas,
                datos.PctReservaAplicado.Millonesimas,
                datos.Cierre.ReservaLegal?.Valor.Centavos ?? 0,
                datos.Cierre.DistribucionExcedente?.Monto.Centavos ?? 0,
                baseRepartoResultado.Valor == BaseRepartoExcedente.AhorroPromedio ? "AHORRO_PROMEDIO" : "INTERESES_PAGADOS",
                socios));
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde(Resultado<PropuestaCierreEjercicioDto>.Fallo(traductorErrores.Traducir(ex)));
        }
    }

    /// <summary>
    /// Paso 4-6 del flujo: registra la resolución de asamblea, constituye la reserva legal y la distribución,
    /// genera el asiento de cierre en el nuevo ejercicio abierto, cierra el ejercicio actual y abre el siguiente.
    /// </summary>
    public Task<RespuestaAplicacion<AprobarCierreEjercicioDto>> AprobarCierre(
        AprobarCierreEjercicioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<AprobarCierreEjercicioDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para aprobar el cierre del ejercicio contable."));
        }

        if (!string.IsNullOrWhiteSpace(comando.DirectorioRespaldo))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<AprobarCierreEjercicioDto>(
                "E-OPE-RESPALDO-RUTA",
                "El directorio de respaldos se configura en el servidor."));
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaAprobarCierre(this, comando, actorId), ct);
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
            !rolesYPermisos.Permisos.Contains(PermisoCerrarEjercicio, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso para cerrar el ejercicio contable.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<PreparacionCierre>> PrepararCierreAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        BaseRepartoExcedente baseReparto,
        long? pctReservaAprobadoMillonesimas,
        Guid? resolucionSimulada,
        bool esSimulacion,
        CancellationToken ct)
    {
        var ejercicio = await ejercicios.ObtenerPorId(tx, ejercicioId, ct).ConfigureAwait(false);
        if (ejercicio is null)
        {
            return Error.Funcional(CodigosError.Con008, "El ejercicio contable indicado no existe.");
        }

        var cierrePrevio = await cierres.ObtenerPorEjercicio(tx, ejercicio.EjercicioId, ct).ConfigureAwait(false);
        if (cierrePrevio is not null)
        {
            return Error.Funcional(CodigosError.Con015, "El ejercicio contable ya cuenta con un cierre registrado.");
        }

        var listaPeriodos = await periodos.ListarPorEjercicio(tx, ejercicio.EjercicioId, ct).ConfigureAwait(false);
        var validacionPeriodos = ejercicio.ValidarPeriodosCerrados(listaPeriodos);
        if (validacionPeriodos.EsFallo)
        {
            return validacionPeriodos.Error;
        }

        var borradores = await cierres.ContarBorradoresEnEjercicio(tx, ejercicio.EjercicioId, ct).ConfigureAwait(false);
        if (borradores > 0)
        {
            return Error.Funcional(
                CodigosError.Con016,
                "No se puede cerrar el ejercicio contable mientras existan asientos en borrador.");
        }

        var resumen = await cierres.CalcularResultadosEjercicio(tx, ejercicio.EjercicioId, ct).ConfigureAwait(false);
        var cierreResultado = CierreEjercicio.Crear(
            ejercicio.EjercicioId,
            resumen.ExcedenteSocios,
            resumen.UtilidadTerceros);
        if (cierreResultado.EsFallo)
        {
            return cierreResultado.Error;
        }

        var cierre = cierreResultado.Valor;
        var pctMinimo = Tasa.Cero;
        var pctAplicado = Tasa.Cero;
        var asientoCierreId = resumen.Cuentas.Count > 0 ? Guid.CreateVersion7() : (Guid?)null;

        if (cierre.EsExcedente && cierre.ExcedenteBaseSocios.Centavos > 0)
        {
            var fechaCorteEjercicio = new DateOnly(ejercicio.Anio, 12, 31);
            var paramResultado = await parametros.ReservaExcedentesPct(fechaCorteEjercicio, ct).ConfigureAwait(false);
            if (paramResultado.EsFallo)
            {
                return paramResultado.Error;
            }

            if (paramResultado.Valor is not { } minimoVigente)
            {
                return Error.Funcional(
                    "E-REG-PARAMETRO-FALTANTE",
                    "No existe el parámetro normativo vigente RESERVA_EXCEDENTES_PCT para la fecha de cierre.");
            }

            pctMinimo = minimoVigente;
            pctAplicado = pctReservaAprobadoMillonesimas is { } aprobado
                ? Tasa.DeMillonesimas(aprobado)
                : pctMinimo;

            var asientoParaReserva = asientoCierreId ?? Guid.CreateVersion7();
            var rReserva = cierre.AsignarReserva(pctAplicado, pctMinimo, asientoParaReserva);
            if (rReserva.EsFallo)
            {
                return rReserva.Error;
            }

            var remanente = cierre.ExcedenteBaseSocios.Centavos - rReserva.Valor.Valor.Centavos;
            if (remanente > 0)
            {
                var bases = await cierres.CalcularBasesSocios(tx, ejercicio.EjercicioId, ejercicio.Anio, baseReparto, ct)
                    .ConfigureAwait(false);
                var rDist = cierre.Distribuir(baseReparto, bases, resolucionSimulada);
                if (rDist.EsFallo)
                {
                    if (esSimulacion && string.Equals(rDist.Error.Codigo, "E-CON-BASE-DISTRIBUCION", StringComparison.Ordinal))
                    {
                        // En simulación previa se devuelve el remanente sin detalle si aún no hay bases registradas.
                        return new PreparacionCierre(ejercicio, listaPeriodos, resumen, cierre, pctMinimo, pctAplicado, asientoCierreId);
                    }

                    return rDist.Error;
                }
            }
        }

        return new PreparacionCierre(ejercicio, listaPeriodos, resumen, cierre, pctMinimo, pctAplicado, asientoCierreId);
    }

    private async Task<Resultado<SalidaComando<AprobarCierreEjercicioDto>>> EjecutarAprobacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        AprobarCierreEjercicioComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (comando.EjercicioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Seleccione un ejercicio contable válido.");
        }

        if (comando.ResolucionAsambleaId == Guid.Empty || comando.AuditoriaControlId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Los identificadores de resolución de asamblea e informe de control no son válidos.");
        }

        var baseRepartoResultado = CierreEjercicio.ParsearBaseReparto(comando.BaseReparto);
        if (baseRepartoResultado.EsFallo)
        {
            return baseRepartoResultado.Error;
        }

        if (comando.ResolucionAsambleaId is { } resId &&
            !await cierres.ResolucionAsambleaExiste(tx, resId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                CodigosError.PersistenciaReferencia,
                "La resolución de la asamblea general indicada no existe.");
        }

        if (comando.AuditoriaControlId is { } audId &&
            !await cierres.AuditoriaControlExiste(tx, audId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                CodigosError.PersistenciaReferencia,
                "El informe del órgano de control indicado no existe.");
        }

        var preparacion = await PrepararCierreAsync(
            tx,
            comando.EjercicioId,
            baseRepartoResultado.Valor,
            comando.PctReservaAprobadoMillonesimas,
            comando.ResolucionAsambleaId,
            esSimulacion: false,
            ct).ConfigureAwait(false);
        if (preparacion.EsFallo)
        {
            return preparacion.Error;
        }

        var prep = preparacion.Valor;
        var cierre = prep.Cierre;
        var ejercicio = prep.Ejercicio;

        var aprobacionCierre = cierre.Aprobar(comando.ResolucionAsambleaId, comando.AuditoriaControlId);
        if (aprobacionCierre.EsFallo)
        {
            return aprobacionCierre.Error;
        }

        var fechaAperturaSiguiente = new DateOnly(ejercicio.Anio + 1, 1, 1);
        CuentasPatrimonialesCierre? cuentasPatrimoniales = null;
        if (prep.Resumen.Cuentas.Count > 0)
        {
            cuentasPatrimoniales = await cierres
                .ObtenerCuentasPatrimonialesCierre(tx, fechaAperturaSiguiente, ct)
                .ConfigureAwait(false);
            if (cuentasPatrimoniales is null)
            {
                return Error.Funcional(
                    CodigosError.Con013,
                    "Faltan cuentas patrimoniales vigentes (330105/3304, 3603 y 3601) para contabilizar el cierre anual.");
            }
        }

        var ahoraUtc = reloj.GetUtcNow().ToUniversalTime();
        var rutaRespaldoDestino = ConstruirRutaRespaldo(directorioRespaldos, ejercicio.Anio, ahoraUtc);
        var respaldo = await respaldoBase.GenerarCopia(rutaRespaldoDestino, ct).ConfigureAwait(false);
        if (respaldo.EsFallo)
        {
            return respaldo.Error;
        }

        var cierreEjercicioRes = ejercicio.Cerrar(prep.Periodos);
        if (cierreEjercicioRes.EsFallo)
        {
            return cierreEjercicioRes.Error;
        }

        await ejercicios.ActualizarCierre(tx, ejercicio, ct).ConfigureAwait(false);

        var siguienteEjercicio = await ejercicios.ObtenerPorAnio(tx, ejercicio.Anio + 1, ct).ConfigureAwait(false);
        PeriodoContable primerPeriodoSiguiente;

        if (siguienteEjercicio is null)
        {
            var apertura = ejercicio.AbrirSiguiente();
            if (apertura.EsFallo)
            {
                return apertura.Error;
            }

            siguienteEjercicio = apertura.Valor.SiguienteEjercicio;
            primerPeriodoSiguiente = apertura.Valor.PrimerPeriodo;
            await ejercicios.Insertar(tx, siguienteEjercicio, ct).ConfigureAwait(false);
            await periodos.Insertar(tx, primerPeriodoSiguiente, ct).ConfigureAwait(false);
        }
        else
        {
            var existenteMes1 = await periodos
                .ObtenerPorEjercicioYMes(tx, siguienteEjercicio.EjercicioId, 1, ct)
                .ConfigureAwait(false);
            if (existenteMes1 is not null)
            {
                if (existenteMes1.Estado != EstadoPeriodoContable.Abierto)
                {
                    return Error.Funcional(
                        CodigosError.Con008,
                        "El primer periodo del ejercicio siguiente ya existe y no está abierto.");
                }

                primerPeriodoSiguiente = existenteMes1;
            }
            else
            {
                var aperturaMes1 = siguienteEjercicio.AbrirPeriodo(1);
                if (aperturaMes1.EsFallo)
                {
                    return aperturaMes1.Error;
                }

                primerPeriodoSiguiente = aperturaMes1.Valor;
                await periodos.Insertar(tx, primerPeriodoSiguiente, ct).ConfigureAwait(false);
            }
        }

        Guid? asientoCierrePersistidoId = null;
        if (prep.Resumen.Cuentas.Count > 0 && cuentasPatrimoniales is not null)
        {
            var numeroAsiento = await asientos
                .GenerarSiguienteNumeroAsiento(tx, fechaAperturaSiguiente, ct)
                .ConfigureAwait(false);

            var asientoRes = ejercicio.GenerarAsientoCierreResultados(
                numeroAsiento,
                primerPeriodoSiguiente,
                fechaAperturaSiguiente,
                prep.Resumen.Cuentas,
                cuentasPatrimoniales.CuentaUtilidadEjercicioId,
                cuentasPatrimoniales.CuentaReservaLegalId,
                cierre.ReservaLegal?.Valor,
                cuentasPatrimoniales.CuentaUtilidadesAcumuladasId,
                prep.AsientoCierreId);
            if (asientoRes.EsFallo)
            {
                return asientoRes.Error;
            }

            var asientoCierre = asientoRes.Valor;
            using (sesion.AmbitoSistema())
            {
                await asientos.InsertarBorradorYDetalles(tx, asientoCierre, ct).ConfigureAwait(false);
                await asientos.Aprobar(tx, asientoCierre.AsientoId, AsientoContable.UsuarioSistemaId, ct).ConfigureAwait(false);
            }

            asientoCierrePersistidoId = asientoCierre.AsientoId;
        }

        await cierres.Insertar(tx, cierre, ct).ConfigureAwait(false);

        var sociosDto = cierre.DistribucionExcedente?.DetalleSocios
            .Select(static s => new ExcedenteSocioDto(s.SocioId, s.BaseSocio.Centavos, s.Valor.Centavos))
            .ToArray() ?? [];

        var dto = new AprobarCierreEjercicioDto(
            cierre.CierreId,
            ejercicio.EjercicioId,
            ejercicio.Anio,
            ejercicio.EstadoSqlite,
            cierre.Resultado.Centavos,
            cierre.ExcedenteSocios.Centavos,
            cierre.UtilidadTerceros.Centavos,
            cierre.EsExcedente,
            cierre.ResolucionAsambleaId,
            cierre.AuditoriaControlId,
            cierre.ReservaLegal?.ReservaId,
            cierre.ReservaLegal?.PctExcedente.Millonesimas ?? 0,
            cierre.ReservaLegal?.Valor.Centavos ?? 0,
            asientoCierrePersistidoId,
            cierre.DistribucionExcedente?.DistribucionId,
            cierre.DistribucionExcedente?.BaseSqlite,
            cierre.DistribucionExcedente?.Monto.Centavos ?? 0,
            sociosDto,
            siguienteEjercicio.EjercicioId,
            siguienteEjercicio.Anio,
            primerPeriodoSiguiente.PeriodoContableId,
            respaldo.Valor.Ruta,
            respaldo.Valor.HuellaSha256);

        return new SalidaComando<AprobarCierreEjercicioDto>(
            cierre.CierreId.ToString("D", CultureInfo.InvariantCulture),
            dto);
    }

    private static string ConstruirRutaRespaldo(
        DirectorioRespaldos? directorioRespaldos,
        int anio,
        DateTimeOffset ahoraUtc)
    {
        var directorio = (directorioRespaldos ?? new DirectorioRespaldos()).Ruta;

        var nombreArchivo = string.Format(
            CultureInfo.InvariantCulture,
            "respaldo_{0}_{1:D4}_{2:yyyyMMdd}_{2:HHmmss}.db",
            TipoCierreRespaldo,
            anio,
            ahoraUtc);

        return Path.Combine(directorio, nombreArchivo);
    }

    private static async Task DeshacerSeguroAsync(ITransaccionUnidadDeTrabajo tx, CancellationToken ct)
    {
        try
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // La transacción ya fue revertida o cerrada por el motor.
        }
    }

    private sealed record PreparacionCierre(
        Ejercicio Ejercicio,
        IReadOnlyList<PeriodoContable> Periodos,
        ResumenResultadosEjercicio Resumen,
        CierreEjercicio Cierre,
        Tasa PctReservaMinimo,
        Tasa PctReservaAplicado,
        Guid? AsientoCierreId);

    private sealed class EstrategiaAprobarCierre(
        ServicioCerrarEjercicioYAbrirElSiguiente servicio,
        AprobarCierreEjercicioComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<AprobarCierreEjercicioDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "D8.AprobarCierreEjercicio";
        public string EntidadTabla => TablaCierreEjercicio;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<AprobarCierreEjercicioDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarAprobacionAsync(transaccion, comando, actorId, ct);
    }
}
