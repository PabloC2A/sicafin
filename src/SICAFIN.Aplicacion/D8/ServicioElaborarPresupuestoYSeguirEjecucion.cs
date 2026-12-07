using System.Data.Common;
using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.D8;

/// <summary>Partida mensual por cuenta contable recibida para registrar presupuesto (solo primitivos).</summary>
public sealed record PartidaPresupuestoEntrada(
    Guid CuentaContableId,
    int Mes,
    long ValorCentavos);

/// <summary>Comando idempotente para registrar las partidas del presupuesto anual aprobadas por órgano competente (<c>SCRUM-126</c>).</summary>
public sealed record RegistrarPresupuestoComando(
    Guid ComandoId,
    Guid EjercicioId,
    Guid ResolucionId,
    IReadOnlyList<PartidaPresupuestoEntrada> Partidas);

/// <summary>Comando idempotente para reformar una partida presupuestaria aprobada (<c>SCRUM-126</c>).</summary>
public sealed record ReformarPresupuestoComando(
    Guid ComandoId,
    Guid EjercicioId,
    Guid ResolucionId,
    Guid CuentaContableId,
    int Mes,
    long NuevoValorCentavos,
    string Motivo);

/// <summary>Consulta de seguimiento de ejecución presupuestaria contra contabilidad real (<c>SCRUM-126</c>).</summary>
public sealed record ConsultarEjecucionPresupuestoConsulta(
    Guid EjercicioId,
    int? Mes = null,
    Guid? CuentaContableId = null);

/// <summary>Proyección libre de dominio de una partida presupuestaria registrada.</summary>
public sealed record PartidaPresupuestoDto(
    Guid PresupuestoId,
    Guid EjercicioId,
    Guid CuentaContableId,
    string CodigoCuenta,
    string NombreCuenta,
    int Mes,
    long ValorCentavos,
    Guid? ResolucionId);

/// <summary>Proyección devuelta y persistida para idempotencia del registro o reforma de presupuesto (<c>SCRUM-126</c>).</summary>
public sealed record PresupuestoRegistradoDto(
    Guid EjercicioId,
    int Anio,
    Guid ResolucionId,
    long TotalPresupuestadoCentavos,
    IReadOnlyList<PartidaPresupuestoDto> Partidas);

/// <summary>Proyección de ejecución presupuestaria por partida en centavos y millonésimas.</summary>
public sealed record EjecucionPartidaPresupuestoDto(
    Guid CuentaContableId,
    string CodigoCuenta,
    string NombreCuenta,
    int Mes,
    long PresupuestadoCentavos,
    long EjecutadoCentavos,
    long VariacionCentavos,
    long PorcentajeEjecucionMillonesimas);

/// <summary>Resultado comparativo del presupuesto frente a la ejecución contable real del ejercicio.</summary>
public sealed record EjecucionPresupuestoDto(
    Guid EjercicioId,
    int Anio,
    bool EsPreliminar,
    long TotalPresupuestadoCentavos,
    long TotalEjecutadoCentavos,
    long TotalVariacionCentavos,
    long PorcentajeEjecucionTotalMillonesimas,
    IReadOnlyList<EjecucionPartidaPresupuestoDto> Partidas);

/// <summary>
/// Caso de uso <c>CU-D8.7 Elaborar presupuesto y seguir su ejecución</c> (<c>SCRUM-126</c>):
/// registra y reforma partidas presupuestarias mensuales por cuenta contable con aprobación de órgano competente
/// dentro de una unidad de trabajo <c>BEGIN IMMEDIATE</c>, y compara lo presupuestado contra la ejecución real.
/// </summary>
public sealed class ServicioElaborarPresupuestoYSeguirEjecucion(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ITraductorErrores traductorErrores,
    IEjercicioRepositorio ejercicios,
    IPresupuestoRepositorio presupuestos,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion)
{
    /// <summary>Permiso requerido para elaborar, reformar y consultar la ejecución del presupuesto.</summary>
    public const string PermisoElaborarPresupuesto = "d8.elaborar_presupuesto_y_seguir_su_ejecucion";

    private const string RolContador = "CONTADOR";
    private const string TablaPresupuesto = "con_presupuesto";

    /// <summary>Paso 1-2 del flujo: registra las partidas mensuales aprobadas para el ejercicio abierto.</summary>
    public Task<RespuestaAplicacion<PresupuestoRegistradoDto>> RegistrarPresupuesto(
        RegistrarPresupuestoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<PresupuestoRegistradoDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para registrar el presupuesto."));
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaRegistrarPresupuesto(this, comando, actorId), ct);
    }

    /// <summary>Aplica una reforma aprobada sobre una partida presupuestaria existente.</summary>
    public Task<RespuestaAplicacion<PresupuestoRegistradoDto>> ReformarPresupuesto(
        ReformarPresupuestoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<PresupuestoRegistradoDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para reformar el presupuesto."));
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaReformarPresupuesto(this, comando, actorId), ct);
    }

    /// <summary>Paso 3-5 del flujo: consulta la ejecución presupuestaria comparada con la contabilidad real.</summary>
    public async Task<RespuestaAplicacion<EjecucionPresupuestoDto>> ConsultarEjecucion(
        ConsultarEjecucionPresupuestoConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return RespuestaAplicacion.Fallo<EjecucionPresupuestoDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar la ejecución del presupuesto.");
        }

        if (consulta.EjercicioId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<EjecucionPresupuestoDto>(
                CodigosError.PersistenciaValidacion,
                "Seleccione un ejercicio contable válido.");
        }

        if (consulta.Mes is < 1 or > 12)
        {
            return RespuestaAplicacion.Fallo<EjecucionPresupuestoDto>(
                "E-CON-PRESUPUESTO-MES",
                "El mes consultado debe estar entre 1 y 12.");
        }

        if (consulta.CuentaContableId is { } cuentaId && cuentaId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<EjecucionPresupuestoDto>(
                CodigosError.PersistenciaValidacion,
                "El identificador de la cuenta contable no es válido.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

            var autorizado = await AutorizarContadorAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);
                return RespuestaAplicacion.Desde(Resultado<EjecucionPresupuestoDto>.Fallo(autorizado.Error));
            }

            var ejercicio = await ejercicios.ObtenerPorId(tx, consulta.EjercicioId, ct).ConfigureAwait(false);
            if (ejercicio is null)
            {
                await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<EjecucionPresupuestoDto>(
                    CodigosError.Con008,
                    "El ejercicio contable indicado no existe.");
            }

            var partidasExistentes = await presupuestos
                .ListarPorEjercicio(tx, ejercicio.EjercicioId, ct)
                .ConfigureAwait(false);

            var presupuestoResultado = Presupuesto.Cargar(ejercicio, partidasExistentes);
            if (presupuestoResultado.EsFallo)
            {
                await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);
                return RespuestaAplicacion.Desde(Resultado<EjecucionPresupuestoDto>.Fallo(presupuestoResultado.Error));
            }

            var filasEjecucion = await presupuestos
                .ConsultarEjecucionPorEjercicio(tx, ejercicio.EjercicioId, consulta.Mes, consulta.CuentaContableId, ct)
                .ConfigureAwait(false);

            await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);

            var ejecutadosPorClave = filasEjecucion.ToDictionary(
                static f => (f.CuentaContableId, f.Mes),
                static f => f.Ejecutado);

            var resumen = presupuestoResultado.Valor.CalcularEjecucion(
                ejecutadosPorClave,
                consulta.Mes,
                consulta.CuentaContableId);

            return RespuestaAplicacion.Exito(ProyectarEjecucion(resumen));
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde(Resultado<EjecucionPresupuestoDto>.Fallo(traductorErrores.Traducir(ex)));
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
            !rolesYPermisos.Permisos.Contains(PermisoElaborarPresupuesto, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso para elaborar y seguir el presupuesto.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<PresupuestoRegistradoDto>>> EjecutarRegistroAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarPresupuestoComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        _ = actorId;

        if (comando.EjercicioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Seleccione un ejercicio contable válido.");
        }

        if (comando.ResolucionId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Seleccione la resolución que aprueba el presupuesto.");
        }

        if (comando.Partidas is null || comando.Partidas.Count == 0)
        {
            return Error.Funcional("E-CON-PRESUPUESTO-VACIO", "Debe ingresar al menos una partida presupuestaria.");
        }

        var ejercicio = await ejercicios.ObtenerPorId(tx, comando.EjercicioId, ct).ConfigureAwait(false);
        if (ejercicio is null)
        {
            return Error.Funcional(CodigosError.Con008, "El ejercicio contable indicado no existe.");
        }

        var resolucion = await presupuestos
            .ObtenerResolucionCompetente(tx, comando.ResolucionId, ct)
            .ConfigureAwait(false);
        if (resolucion is null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaReferencia,
                "La resolución de aprobación presupuestaria indicada no existe.");
        }

        var cuentas = await presupuestos
            .ObtenerCuentasContablesPorIds(tx, [.. comando.Partidas.Select(static p => p.CuentaContableId)], ct)
            .ConfigureAwait(false);

        var inicioEjercicio = new DateOnly(ejercicio.Anio, 1, 1);
        var entradas = new List<DatosPartidaPresupuesto>(comando.Partidas.Count);
        foreach (var item in comando.Partidas)
        {
            if (item.CuentaContableId == Guid.Empty)
            {
                return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador de la cuenta contable es obligatorio.");
            }

            if (!cuentas.TryGetValue(item.CuentaContableId, out var cuenta))
            {
                return Error.Funcional(
                    CodigosError.PersistenciaReferencia,
                    "Una de las cuentas contables indicadas no existe en el plan de cuentas.");
            }

            if (!cuenta.Movimiento)
            {
                return Error.Funcional(
                    CodigosError.Con012,
                    $"La cuenta contable {cuenta.Codigo} ({cuenta.Nombre}) no es de movimiento.");
            }

            if (cuenta.VigenteHasta is { } hasta && hasta < inicioEjercicio)
            {
                return Error.Funcional(
                    CodigosError.Con013,
                    $"La cuenta contable {cuenta.Codigo} no está vigente para el ejercicio {ejercicio.Anio}.");
            }

            entradas.Add(new DatosPartidaPresupuesto(
                cuenta.CuentaContableId,
                cuenta.Codigo,
                cuenta.Nombre,
                item.Mes,
                Dinero.DeCentavos(item.ValorCentavos)));
        }

        var existentes = await presupuestos.ListarPorEjercicio(tx, ejercicio.EjercicioId, ct).ConfigureAwait(false);
        var presupuestoResultado = Presupuesto.Cargar(ejercicio, existentes);
        if (presupuestoResultado.EsFallo)
        {
            return presupuestoResultado.Error;
        }

        var presupuesto = presupuestoResultado.Valor;
        var registro = presupuesto.RegistrarPartidas(entradas, resolucion);
        if (registro.EsFallo)
        {
            return registro.Error;
        }

        foreach (var nueva in registro.Valor)
        {
            await presupuestos.GuardarPartida(tx, nueva, esNueva: true, ct).ConfigureAwait(false);
        }

        return new SalidaComando<PresupuestoRegistradoDto>(
            ejercicio.EjercicioId.ToString("D", CultureInfo.InvariantCulture),
            ProyectarPresupuesto(presupuesto, resolucion.ResolucionId));
    }

    private async Task<Resultado<SalidaComando<PresupuestoRegistradoDto>>> EjecutarReformaAsync(
        ITransaccionUnidadDeTrabajo tx,
        ReformarPresupuestoComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        _ = actorId;

        if (comando.EjercicioId == Guid.Empty || comando.CuentaContableId == Guid.Empty || comando.ResolucionId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Los identificadores de ejercicio, cuenta contable y resolución son obligatorios.");
        }

        var ejercicio = await ejercicios.ObtenerPorId(tx, comando.EjercicioId, ct).ConfigureAwait(false);
        if (ejercicio is null)
        {
            return Error.Funcional(CodigosError.Con008, "El ejercicio contable indicado no existe.");
        }

        var resolucion = await presupuestos
            .ObtenerResolucionCompetente(tx, comando.ResolucionId, ct)
            .ConfigureAwait(false);
        if (resolucion is null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaReferencia,
                "La resolución de reforma presupuestaria indicada no existe.");
        }

        var existentes = await presupuestos.ListarPorEjercicio(tx, ejercicio.EjercicioId, ct).ConfigureAwait(false);
        var presupuestoResultado = Presupuesto.Cargar(ejercicio, existentes);
        if (presupuestoResultado.EsFallo)
        {
            return presupuestoResultado.Error;
        }

        var presupuesto = presupuestoResultado.Valor;
        var reformada = presupuesto.ReformarPartida(
            comando.CuentaContableId,
            comando.Mes,
            Dinero.DeCentavos(comando.NuevoValorCentavos),
            resolucion,
            comando.Motivo);

        if (reformada.EsFallo)
        {
            return reformada.Error;
        }

        await presupuestos.GuardarPartida(tx, reformada.Valor, esNueva: false, ct).ConfigureAwait(false);

        return new SalidaComando<PresupuestoRegistradoDto>(
            reformada.Valor.PresupuestoId.ToString("D", CultureInfo.InvariantCulture),
            ProyectarPresupuesto(presupuesto, resolucion.ResolucionId));
    }

    private static PresupuestoRegistradoDto ProyectarPresupuesto(Presupuesto presupuesto, Guid resolucionId) =>
        new(
            presupuesto.EjercicioId,
            presupuesto.Anio,
            resolucionId,
            presupuesto.TotalPresupuestado().Centavos,
            [
                .. presupuesto.Partidas
                    .OrderBy(static p => p.Mes)
                    .ThenBy(static p => p.CodigoCuenta, StringComparer.Ordinal)
                    .Select(static p => new PartidaPresupuestoDto(
                        p.PresupuestoId,
                        p.EjercicioId,
                        p.CuentaContableId,
                        p.CodigoCuenta,
                        p.NombreCuenta,
                        p.Mes,
                        p.Valor.Centavos,
                        p.ResolucionId)),
            ]);

    private static EjecucionPresupuestoDto ProyectarEjecucion(ResumenEjecucionPresupuesto resumen) =>
        new(
            resumen.EjercicioId,
            resumen.Anio,
            resumen.EsPreliminar,
            resumen.TotalPresupuestado.Centavos,
            resumen.TotalEjecutado.Centavos,
            resumen.TotalVariacion.Centavos,
            resumen.PorcentajeEjecucionTotal.Millonesimas,
            [
                .. resumen.Partidas.Select(static p => new EjecucionPartidaPresupuestoDto(
                    p.CuentaContableId,
                    p.CodigoCuenta,
                    p.NombreCuenta,
                    p.Mes,
                    p.Presupuestado.Centavos,
                    p.Ejecutado.Centavos,
                    p.Variacion.Centavos,
                    p.PorcentajeEjecucion.Millonesimas)),
            ]);

    private static async Task DeshacerSeguroAsync(ITransaccionUnidadDeTrabajo tx, CancellationToken ct)
    {
        try
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // La transacción ya fue cerrada o revertida por el motor.
        }
    }

    private sealed class EstrategiaRegistrarPresupuesto(
        ServicioElaborarPresupuestoYSeguirEjecucion servicio,
        RegistrarPresupuestoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<PresupuestoRegistradoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D8.RegistrarPresupuesto";

        public string EntidadTabla => TablaPresupuesto;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<PresupuestoRegistradoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRegistroAsync(transaccion, comando, actorId, ct);
    }

    private sealed class EstrategiaReformarPresupuesto(
        ServicioElaborarPresupuestoYSeguirEjecucion servicio,
        ReformarPresupuestoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<PresupuestoRegistradoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D8.ReformarPresupuesto";

        public string EntidadTabla => TablaPresupuesto;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<PresupuestoRegistradoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarReformaAsync(transaccion, comando, actorId, ct);
    }
}
