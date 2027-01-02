using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.Aportaciones;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Fondos;
using SICAFIN.Aplicacion.Puertos.Recaudacion;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Recaudacion;

namespace SICAFIN.Aplicacion.Recaudacion;

/// <summary>Regla de distribución declarada como entrada de comando (sin acoplar capas externas al dominio).</summary>
public sealed record ReglaCuotaCompuestaEntrada(
    int Orden,
    string TipoDestino,
    string Modo,
    long? ValorFijoCentavos = null,
    long? PorcentajeMillonesimas = null,
    Guid? DestinoId = null);

/// <summary>Comando para registrar una política de cuota compuesta versionada.</summary>
public sealed record DefinirPoliticaCuotaCompuestaComando(
    Guid ComandoId,
    string Codigo,
    long MontoReferencialCentavos,
    string Periodicidad,
    IReadOnlyList<ReglaCuotaCompuestaEntrada> Reglas,
    Guid? ResolucionId = null);

/// <summary>Comando para ejecutar una sola recaudación compuesta del socio y distribuirla atómicamente.</summary>
public sealed record RegistrarRecaudacionCompuestaComando(
    Guid ComandoId,
    Guid PoliticaCuotaId,
    Guid SocioId,
    Guid TipoTransaccionId,
    long MontoCentavos,
    Guid? TurnoId = null,
    string? DocumentoSoporte = null);

/// <summary>Detalle de un renglón aplicado dentro de una recaudación compuesta.</summary>
public sealed record DetalleAplicacionRecaudacionDto(
    string TipoDestino,
    Guid? DestinoId,
    long MontoCentavos);

/// <summary>Resultado consolidado de una recaudación compuesta atómica.</summary>
public sealed record RecaudacionCompuestaRegistradaDto(
    Guid TransaccionId,
    Guid AsientoId,
    Guid PoliticaCuotaId,
    Guid SocioId,
    long MontoTotalCentavos,
    IReadOnlyList<DetalleAplicacionRecaudacionDto> Aplicaciones,
    int CertificadosEmitidos);

/// <summary>
/// Caso de uso de recaudación compuesta: el socio realiza una sola operación y el sistema
/// distribuye el dinero en la misma transacción SQLite entre ahorro (pasivo), aportaciones
/// patrimoniales (patrimonio + emisión de certificados) y fondos institucionales, manteniendo
/// conciliación exacta al centavo y un solo asiento contable.
/// </summary>
public sealed class ServicioRecaudacionCompuesta(
    IUnidadDeTrabajo unidadDeTrabajo,
    IRecaudacionCompuestaRepositorio repositorioRecaudacion,
    ISocioRepositorio repositorioSocios,
    ICuentaAhorroRepositorio repositorioAhorros,
    ICuentaAportacionRepositorio repositorioAportaciones,
    IFondoInstitucionalRepositorio repositorioFondos,
    Contabilizar contabilizar,
    ITraductorErrores traductorErrores,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    ITransaccionRepositorio? repositorioTransacciones = null,
    ITurnoCajaRepositorio? repositorioTurnos = null)
{
    public const string PermisoGestionarRecaudacion = "d15.gestionar_recaudacion_compuesta";

    private const string TablaPolitica = "rec_politica_cuota";
    private const string TablaAplicacion = "rec_recaudacion_aplicacion";

    private async Task<Resultado> AutorizarEscrituraAsync(
        ITransaccionUnidadDeTrabajo tx,
        long? montoCentavos,
        CancellationToken ct)
    {
        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión autenticada para gestionar recaudación compuesta.");
        }

        if (sesion.EsSistema)
        {
            return Resultado.Exito();
        }

        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoGestionarRecaudacion,
                $"Se requiere el permiso {PermisoGestionarRecaudacion} para gestionar recaudación compuesta.",
                excluirAuditor: true,
                montoCentavos: montoCentavos)
            .Evaluar(rolesYPermisos);
    }

    public async Task<Resultado<PoliticaCuotaResumen>> DefinirPolitica(
        DefinirPoliticaCuotaCompuestaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(comando.Periodicidad))
        {
            return Error.Funcional("E-REC-PERIODICIDAD", "La periodicidad de la política de cuota es obligatoria.");
        }

        var montoRef = Dinero.Crear(comando.MontoReferencialCentavos);
        if (montoRef.EsFallo)
        {
            return montoRef.Error;
        }

        var reglasDominio = new List<ReglaDistribucionCuota>(comando.Reglas.Count);
        foreach (var r in comando.Reglas)
        {
            if (!IntentarParsearDestino(r.TipoDestino, out var destino))
            {
                return Error.Funcional("E-REC-DESTINO", $"Tipo de destino de recaudación inválido: '{r.TipoDestino}'.");
            }

            if (!IntentarParsearModo(r.Modo, out var modo))
            {
                return Error.Funcional("E-REC-MODO", $"Modo de regla de cuota inválido: '{r.Modo}'.");
            }

            Dinero? valorFijo = null;
            if (r.ValorFijoCentavos.HasValue)
            {
                var vf = Dinero.Crear(r.ValorFijoCentavos.Value);
                if (vf.EsFallo)
                {
                    return vf.Error;
                }

                valorFijo = vf.Valor;
            }

            reglasDominio.Add(new ReglaDistribucionCuota(
                r.Orden,
                destino,
                modo,
                valorFijo,
                r.PorcentajeMillonesimas,
                r.DestinoId));
        }

        var politicaId = Guid.CreateVersion7();
        var politicaRes = PoliticaCuotaCompuesta.Crear(
            politicaId,
            comando.Codigo,
            numeroVersion: 1,
            montoRef.Valor,
            reglasDominio);
        if (politicaRes.EsFallo)
        {
            return politicaRes.Error;
        }

        var periodicidad = comando.Periodicidad.Trim().ToUpperInvariant();
        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var auth = await AutorizarEscrituraAsync(tx, montoCentavos: null, ct).ConfigureAwait(false);
            if (auth.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return auth.Error;
            }

            var hoy = await repositorioSocios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (!hoy.HasValue)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
            }

            await repositorioRecaudacion.InsertarPolitica(
                tx,
                politicaRes.Valor,
                periodicidad,
                hoy.Value,
                comando.ResolucionId,
                ct).ConfigureAwait(false);

            var dto = new PoliticaCuotaResumen(
                politicaRes.Valor.PoliticaCuotaId,
                politicaRes.Valor.Codigo,
                politicaRes.Valor.NumeroVersion,
                politicaRes.Valor.MontoReferencial.Centavos,
                periodicidad,
                hoy.Value,
                politicaRes.Valor.Reglas.Count);

            return await tx.Confirmar(
                comando.ComandoId,
                "REC.DefinirPolitica",
                TablaPolitica,
                politicaId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<Resultado<RecaudacionCompuestaRegistradaDto>> RegistrarRecaudacion(
        RegistrarRecaudacionCompuestaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty
            || comando.PoliticaCuotaId == Guid.Empty
            || comando.SocioId == Guid.Empty
            || comando.TipoTransaccionId == Guid.Empty)
        {
            return Error.Funcional("E-REC-ID", "Los identificadores de política, socio y tipo de transacción son obligatorios.");
        }

        var montoRes = Dinero.Crear(comando.MontoCentavos);
        if (montoRes.EsFallo)
        {
            return montoRes.Error;
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var auth = await AutorizarEscrituraAsync(tx, comando.MontoCentavos, ct).ConfigureAwait(false);
            if (auth.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return auth.Error;
            }

            var previoRes = await tx.YaProcesado(comando.ComandoId, "REC.RegistrarRecaudacion", TablaAplicacion, ct).ConfigureAwait(false);
            if (previoRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previoRes.Error;
            }

            if (previoRes.Valor is { } previo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                var anterior = previo.Como<RecaudacionCompuestaRegistradaDto>();
                if (anterior.PoliticaCuotaId != comando.PoliticaCuotaId
                    || anterior.SocioId != comando.SocioId
                    || anterior.MontoTotalCentavos != comando.MontoCentavos)
                {
                    return Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue procesado con parámetros o importe distintos.");
                }

                return Resultado<RecaudacionCompuestaRegistradaDto>.Exito(anterior);
            }

            var hoy = await repositorioSocios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (!hoy.HasValue)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
            }

            var socio = await repositorioSocios.ObtenerPorId(tx, comando.SocioId, ct).ConfigureAwait(false);
            if (socio is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-PER-SOCIO-NO-ENCONTRADO", "El socio indicado no existe.");
            }

            var politicaConVigencia = await repositorioRecaudacion.ObtenerPoliticaPorId(tx, comando.PoliticaCuotaId, ct).ConfigureAwait(false);
            if (politicaConVigencia is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-REC-POLITICA-NO-ENCONTRADA", "La política de cuota compuesta no existe o no está activa.");
            }

            if (hoy.Value < politicaConVigencia.VigenteDesde
                || (politicaConVigencia.VigenteHasta is { } hasta && hoy.Value > hasta))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-REC-POLITICA-NO-VIGENTE",
                    $"La política de cuota '{politicaConVigencia.Politica.Codigo}' no está vigente para la fecha operativa {hoy.Value:yyyy-MM-dd}.");
            }

            var politica = politicaConVigencia.Politica;

            var distribucionRes = politica.Distribuir(montoRes.Valor);
            if (distribucionRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return distribucionRes.Error;
            }

            TipoTransaccionDatos? tipoTx = null;
            TurnoCaja? turnoEfectivo = null;
            if (repositorioTransacciones is not null)
            {
                tipoTx = await repositorioTransacciones.ObtenerTipo(tx, comando.TipoTransaccionId, ct).ConfigureAwait(false);
                if (tipoTx is null)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(CodigosError.PersistenciaReferencia, "El tipo de transacción seleccionado no existe.");
                }

                if (tipoTx.AfectaEfectivo && repositorioTurnos is not null)
                {
                    var actorId = sesion.UsuarioId!.Value;
                    var turnoRes = await ResolverTurnoAbiertoActorAsync(tx, comando.TurnoId, actorId, hoy.Value, ct).ConfigureAwait(false);
                    if (turnoRes.EsFallo)
                    {
                        await tx.Deshacer(ct).ConfigureAwait(false);
                        return turnoRes.Error;
                    }

                    turnoEfectivo = turnoRes.Valor;
                }
            }

            var aplicaciones = politica.Distribuir(montoRes.Valor).Valor;
            var partidas = aplicaciones.Select(a => new PartidaAContabilizar(
                a.Monto,
                Componente: ConvertirDestino(a.TipoDestino),
                SocioId: comando.SocioId,
                Referencia: politica.Codigo)).ToArray();

            var contabilizado = await contabilizar.EjecutarEnTransaccion(
                tx,
                new SolicitudContabilizacion(
                    TipoId: comando.TipoTransaccionId,
                    Valor: montoRes.Valor,
                    Glosa: $"Recaudación compuesta {politica.Codigo}",
                    TurnoId: turnoEfectivo?.TurnoId ?? comando.TurnoId,
                    SocioId: comando.SocioId,
                    DocumentoSoporte: comando.DocumentoSoporte,
                    FechaContable: hoy.Value,
                    Partidas: partidas),
                ct).ConfigureAwait(false);
            if (contabilizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return contabilizado.Error;
            }

            var transaccionId = contabilizado.Valor.TransaccionId;
            var asientoId = contabilizado.Valor.AsientoId;
            var certificadosEmitidos = 0;

            foreach (var app in aplicaciones)
            {
                switch (app.TipoDestino)
                {
                    case TipoDestinoRecaudacion.Ahorro:
                        {
                            var cuentaAhorro = app.DestinoId is { } destinoCuentaId && destinoCuentaId != Guid.Empty
                                ? await repositorioAhorros.ObtenerPorId(tx, destinoCuentaId, ct).ConfigureAwait(false)
                                : await repositorioAhorros.ObtenerPorSocioId(tx, comando.SocioId, ct).ConfigureAwait(false);
                            if (cuentaAhorro is null || cuentaAhorro.Contrato is null)
                            {
                                await tx.Deshacer(ct).ConfigureAwait(false);
                                return Error.Funcional("E-AHO-CUENTA-NO-ENCONTRADA", "El socio no posee una cuenta de ahorro activa con contrato vigente.");
                            }

                            if (cuentaAhorro.SocioId != comando.SocioId)
                            {
                                await tx.Deshacer(ct).ConfigureAwait(false);
                                return Error.Funcional("E-AHO-TITULAR-DISTINTO", "La cuenta de ahorro destino no pertenece al socio de la recaudación.");
                            }

                            var deposRes = cuentaAhorro.Depositar(
                                Guid.CreateVersion7(),
                                transaccionId,
                                cuentaAhorro.Contrato.VersionProductoId,
                                app.Monto,
                                hoy.Value);
                            if (deposRes.EsFallo)
                            {
                                await tx.Deshacer(ct).ConfigureAwait(false);
                                return deposRes.Error;
                            }

                            await repositorioAhorros.RegistrarDeposito(tx, cuentaAhorro, deposRes.Valor, ct).ConfigureAwait(false);
                            break;
                        }

                    case TipoDestinoRecaudacion.AportacionPatrimonial:
                        {
                            var cuentaApo = await repositorioAportaciones.ObtenerPorSocioId(tx, comando.SocioId, ct).ConfigureAwait(false);
                            if (cuentaApo is null)
                            {
                                await tx.Deshacer(ct).ConfigureAwait(false);
                                return Error.Funcional("E-APO-CUENTA-NO-ENCONTRADA", "El socio no posee una cuenta de aportaciones patrimoniales.");
                            }

                            var condiciones = await repositorioAportaciones.ObtenerCondicionesPorVersion(tx, cuentaApo.VersionProductoId, ct).ConfigureAwait(false);
                            if (condiciones is null)
                            {
                                await tx.Deshacer(ct).ConfigureAwait(false);
                                return Error.Funcional("E-APO-PRODUCTO-NO-ENCONTRADO", "La versión del producto de aportaciones no existe.");
                            }

                            var correlativoCert = await repositorioAportaciones.CalcularSiguienteCorrelativoCertificado(tx, ct).ConfigureAwait(false);
                            var aporteRes = cuentaApo.RegistrarAportacion(
                                Guid.CreateVersion7(),
                                transaccionId,
                                condiciones,
                                app.Monto,
                                hoy.Value,
                                correlativoCert);
                            if (aporteRes.EsFallo)
                            {
                                await tx.Deshacer(ct).ConfigureAwait(false);
                                return aporteRes.Error;
                            }

                            await repositorioAportaciones.RegistrarMovimientoYCertificados(
                                tx,
                                cuentaApo,
                                aporteRes.Valor.Movimiento,
                                aporteRes.Valor.CertificadosEmitidos,
                                ct).ConfigureAwait(false);
                            certificadosEmitidos += aporteRes.Valor.CertificadosEmitidos.Count;
                            break;
                        }

                    case TipoDestinoRecaudacion.FondoInstitucional:
                        {
                            if (!app.DestinoId.HasValue || app.DestinoId.Value == Guid.Empty)
                            {
                                await tx.Deshacer(ct).ConfigureAwait(false);
                                return Error.Funcional("E-REC-FONDO-DESTINO", "La regla de fondo institucional requiere especificar el identificador del fondo destino.");
                            }

                            var fondo = await repositorioFondos.ObtenerPorId(tx, app.DestinoId.Value, ct).ConfigureAwait(false);
                            if (fondo is null)
                            {
                                await tx.Deshacer(ct).ConfigureAwait(false);
                                return Error.Funcional("E-FON-NO-ENCONTRADO", "El fondo institucional destino no existe.");
                            }

                            var politicaFondo = await repositorioFondos.ObtenerPoliticaActiva(tx, fondo.FondoId, ct).ConfigureAwait(false);
                            if (politicaFondo is null)
                            {
                                await tx.Deshacer(ct).ConfigureAwait(false);
                                return Error.Funcional("E-FON-POLITICA-NO-ACTIVA", "El fondo institucional destino no tiene una política activa.");
                            }

                            var movRes = fondo.RegistrarContribucion(
                                Guid.CreateVersion7(),
                                transaccionId,
                                comando.SocioId,
                                politicaFondo,
                                app.Monto,
                                hoy.Value);
                            if (movRes.EsFallo)
                            {
                                await tx.Deshacer(ct).ConfigureAwait(false);
                                return movRes.Error;
                            }

                            await repositorioFondos.RegistrarMovimiento(tx, fondo, movRes.Valor, ct).ConfigureAwait(false);
                            break;
                        }

                    default:
                        await tx.Deshacer(ct).ConfigureAwait(false);
                        return Error.Funcional("E-REC-DESTINO-NO-SOPORTADO", $"El destino '{app.TipoDestino}' requiere una cuenta u obligación explícita.");
                }
            }

            await repositorioRecaudacion.RegistrarAplicaciones(
                tx,
                transaccionId,
                politica.PoliticaCuotaId,
                comando.SocioId,
                aplicaciones,
                ct).ConfigureAwait(false);

            if (turnoEfectivo is not null)
            {
                var regTurnoRes = turnoEfectivo.Registrar(montoRes.Valor, esIngreso: true);
                if (regTurnoRes.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return regTurnoRes.Error;
                }

                await repositorioAhorros.IncrementarSaldoSistemaTurno(tx, turnoEfectivo.TurnoId, montoRes.Valor, ct).ConfigureAwait(false);
            }

            var detalles = aplicaciones.Select(static a => new DetalleAplicacionRecaudacionDto(
                ConvertirDestino(a.TipoDestino),
                a.DestinoId,
                a.Monto.Centavos)).ToArray();

            var dto = new RecaudacionCompuestaRegistradaDto(
                transaccionId,
                asientoId,
                politica.PoliticaCuotaId,
                comando.SocioId,
                montoRes.Valor.Centavos,
                detalles,
                certificadosEmitidos);

            return await tx.Confirmar(
                comando.ComandoId,
                "REC.RegistrarRecaudacion",
                TablaAplicacion,
                transaccionId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<Resultado<IReadOnlyList<PoliticaCuotaResumen>>> ListarPoliticasActivas(
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema
            || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar las políticas activas de recaudación compuesta.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            var autorizado = rolesYPermisos.Roles.Contains("AUDITOR", StringComparer.Ordinal)
                || rolesYPermisos.Permisos.Any(static p =>
                    p.StartsWith("recaudacion.", StringComparison.Ordinal)
                    || p.StartsWith("d1.", StringComparison.Ordinal)
                    || p.StartsWith("d5.", StringComparison.Ordinal)
                    || p.StartsWith("d12.", StringComparison.Ordinal)
                    || p.StartsWith("d14.", StringComparison.Ordinal)
                    || p.StartsWith("caja.", StringComparison.Ordinal)
                    || p.StartsWith("auditoria.", StringComparison.Ordinal));
            if (!autorizado)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    "No cuenta con permiso vigente para consultar las políticas activas de recaudación compuesta.");
            }

            var lista = await repositorioRecaudacion.ListarPoliticasActivas(tx, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return Resultado<IReadOnlyList<PoliticaCuotaResumen>>.Exito(lista);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<RespuestaAplicacion<PoliticaCuotaResumen>> DefinirPoliticaParaServicio(
        DefinirPoliticaCuotaCompuestaComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await DefinirPolitica(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<RecaudacionCompuestaRegistradaDto>> RegistrarRecaudacionParaServicio(
        RegistrarRecaudacionCompuestaComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await RegistrarRecaudacion(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<IReadOnlyList<PoliticaCuotaResumen>>> ListarPoliticasActivasParaServicio(
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ListarPoliticasActivas(ct).ConfigureAwait(false));

    private static bool IntentarParsearDestino(string? valor, out TipoDestinoRecaudacion destino)
    {
        switch (valor?.Trim().ToUpperInvariant())
        {
            case "AHORRO":
                destino = TipoDestinoRecaudacion.Ahorro;
                return true;
            case "APORTACION_PATRIMONIAL":
                destino = TipoDestinoRecaudacion.AportacionPatrimonial;
                return true;
            case "FONDO_INSTITUCIONAL":
                destino = TipoDestinoRecaudacion.FondoInstitucional;
                return true;
            case "CARGO_SOCIO":
                destino = TipoDestinoRecaudacion.CargoSocio;
                return true;
            default:
                destino = default;
                return false;
        }
    }

    private static bool IntentarParsearModo(string? valor, out ModoReglaCuota modo)
    {
        switch (valor?.Trim().ToUpperInvariant())
        {
            case "VALOR_FIJO":
                modo = ModoReglaCuota.ValorFijo;
                return true;
            case "PORCENTAJE":
                modo = ModoReglaCuota.Porcentaje;
                return true;
            case "REMANENTE":
                modo = ModoReglaCuota.Remanente;
                return true;
            default:
                modo = default;
                return false;
        }
    }

    private async Task<Resultado<TurnoCaja>> ResolverTurnoAbiertoActorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? turnoIdSolicitado,
        Guid actorId,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var turno = turnoIdSolicitado is { } tid && tid != Guid.Empty
            ? await repositorioTurnos!.ObtenerPorId(tx, tid, ct).ConfigureAwait(false)
            : await repositorioTurnos!.ObtenerTurnoAbiertoPorCajero(tx, actorId, ct).ConfigureAwait(false);

        if (turno is null || turno.Estado != EstadoTurno.Abierto)
        {
            return Error.Funcional(
                "E-TES-TURNO-NO-ABIERTO",
                "Debe mantener un turno de caja ABIERTO para recaudaciones en efectivo (R-01).");
        }

        if (turno.CajeroId != actorId)
        {
            return Error.Funcional(
                "E-TES-TURNO-CAJERO-DISTINTO",
                "El turno de caja indicado pertenece a otro cajero.");
        }

        if (turno.Fecha != fechaOperativa)
        {
            return Error.Funcional(
                "E-TES-TURNO-FECHA",
                "El turno de caja abierto no corresponde a la fecha operativa vigente.");
        }

        return turno;
    }

    private static string ConvertirDestino(TipoDestinoRecaudacion destino) => destino switch
    {
        TipoDestinoRecaudacion.Ahorro => "AHORRO",
        TipoDestinoRecaudacion.AportacionPatrimonial => "APORTACION_PATRIMONIAL",
        TipoDestinoRecaudacion.FondoInstitucional => "FONDO_INSTITUCIONAL",
        TipoDestinoRecaudacion.CargoSocio => "CARGO_SOCIO",
        _ => throw new ArgumentOutOfRangeException(nameof(destino)),
    };
}
