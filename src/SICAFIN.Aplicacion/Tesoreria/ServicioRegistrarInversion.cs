using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Tesoreria;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;

using SICAFIN.Dominio.Inversiones;

using SICAFIN.Dominio.Tesoreria;


namespace SICAFIN.Aplicacion.Tesoreria;

/// <summary>Comando idempotente para registrar una inversión financiera institucional.</summary>
public sealed record RegistrarInversionComando(
    Guid ComandoId,
    Guid EntidadSfnId,
    string Tipo,
    long MontoCentavos,
    long TasaMillonesimas,
    DateOnly? Apertura = null,
    int? PlazoDias = null,
    DateOnly? Vencimiento = null,
    int? BaseDias = null,
    string? PeriodicidadPagoInteres = null,
    Guid? CuentaContableId = null,
    Guid? ResolucionId = null,
    Guid? SolicitudAprobacionId = null,
    Guid? TipoTransaccionId = null,
    string? Glosa = null,
    string? DocumentoSoporte = null);

/// <summary>Cuota estimada del cronograma de pago de rendimientos (solo tipos primitivos).</summary>
public sealed record CuotaCronogramaInversionDto(
    int NumeroCuota,
    DateOnly FechaPago,
    int DiasPeriodo,
    long RendimientoEstimadoCentavos);

/// <summary>Proyección libre de dominio de una inversión registrada (solo tipos primitivos).</summary>
public sealed record InversionDto(
    Guid InversionId,
    Guid EntidadSfnId,
    string CodigoEntidad,
    string TipoEntidad,
    string Tipo,
    long MontoCentavos,
    long TasaMillonesimas,
    DateOnly Apertura,
    DateOnly Vencimiento,
    int PlazoDias,
    string Estado,
    int BaseDias,
    string PeriodicidadPagoInteres,
    long InteresDevengadoCentavos,
    long RetencionIrCentavos,
    long RendimientoProyectadoCentavos,
    Guid? CuentaContableId,
    Guid? AsientoId,
    Guid? TransaccionId,
    string? Comprobante,
    string? NumeroAsiento,
    Guid? ResolucionId,
    IReadOnlyList<CuotaCronogramaInversionDto> Cronograma,
    string Huella);

/// <summary>
/// Caso de uso Registrar inversión:
/// valida la entidad del Sistema Financiero Nacional autorizada, resuelve la base anual vigente
/// desde <see cref="IParametrosVigentes"/> (<c>BASE_DIAS_ANIO</c>), evalúa límites prudenciales,
/// registra la inversión en <c>tes_inversion</c> y contabiliza atómicamente mediante
/// <see cref="Contabilizar.EjecutarEnTransaccion"/> en la misma unidad de trabajo <c>BEGIN IMMEDIATE</c>.
/// </summary>
public sealed class ServicioRegistrarInversion(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IEntidadSfnRepositorio entidadesSfn,
    IInversionRepositorio inversiones,
    IParametrosVigentes parametrosVigentes,
    Contabilizar contabilizar,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    IAsientoContableRepositorio asientos,
    ControlAcceso.EvaluadorCapacidadInstitucional? evaluadorCapacidades = null)
{
    private readonly IEntidadSfnRepositorio _entidadesSfn = entidadesSfn;
    private readonly IInversionRepositorio _inversiones = inversiones;
    private readonly Contabilizar _contabilizar = contabilizar;
    private readonly IAsientoContableRepositorio _asientos = asientos;

    public const string RolContador = "CONTADOR";
    public const string PermisoRegistrarInversion = "d9.registrar_inversion";
    public const string OperacionRegistrarInversion = "D9.RegistrarInversion";

    /// <summary>Identificador sembrado en <c>tes_tipo_transaccion</c> para operaciones <c>INVERSION</c>.</summary>
    public static readonly Guid TipoTransaccionInversionId = Guid.Parse("5b3cd016-445b-56af-92a6-775163f335f9");

    public const string CodigoErrorSesion = "E-SEG-SESION";
    public const string CodigoErrorPermiso = "E-SEG-PERMISO-DENEGADO";
    public const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    public const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    public const string CodigoErrorEntidadNoAutorizada = "E-TES-ENTIDAD-NO-AUTORIZADA";
    public const string CodigoErrorInversionNoEncontrada = "E-TES-INVERSION-NO-ENCONTRADA";
    public const string CodigoErrorCuentaContableNoEncontrada = "E-TES-CUENTA-CONTABLE-NO-ENCONTRADA";
    public const string CodigoErrorResolucionNoEncontrada = "E-TES-RESOLUCION-NO-ENCONTRADA";
    public const string CodigoErrorParametroNoVigente = "E-REG-PARAMETRO-NO-VIGENTE";

    private const string TablaInversion = "tes_inversion";
    private const string CodigoParametroConcentracion = "PCT_MAX_INVERSION_ENTIDAD";
    private const string UnidadPorcentajeCentesimas = "PORCENTAJE_CENTESIMAS";
    private const string UnidadMillonesimas = "MILLONESIMAS";

    /// <summary>Registra una nueva inversión institucional autorizada, calcula su cronograma y la contabiliza.</summary>
    public Task<RespuestaAplicacion<InversionDto>> RegistrarInversion(
        RegistrarInversionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<InversionDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.EntidadSfnId,
            Tipo = comando.Tipo?.Trim().ToUpperInvariant(),
            comando.MontoCentavos,
            comando.TasaMillonesimas,
            comando.Apertura,
            comando.PlazoDias,
            comando.Vencimiento,
            comando.BaseDias,
            Periodicidad = string.IsNullOrWhiteSpace(comando.PeriodicidadPagoInteres)
                ? Inversion.PeriodicidadAlVencimiento
                : comando.PeriodicidadPagoInteres.Trim().ToUpperInvariant(),
            comando.CuentaContableId,
            comando.ResolucionId,
            comando.SolicitudAprobacionId,
            comando.TipoTransaccionId,
            Glosa = string.IsNullOrWhiteSpace(comando.Glosa) ? null : comando.Glosa.Trim(),
            DocumentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim(),
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarInversion(this, comando, huella),
            ct);
    }

    /// <summary>Consulta en solo lectura una inversión financiera registrada y su cronograma calculado.</summary>
    public async Task<RespuestaAplicacion<InversionDto>> ConsultarInversion(
        Guid inversionId,
        CancellationToken ct = default)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Desde<InversionDto>(actor.Error);
        }

        if (inversionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<InversionDto>(
                Inversion.CodigoErrorDatos,
                "El identificador de la inversión es obligatorio.");
        }

        await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        var autorizacion = await AutorizarContadorAsync(tx, actor.Valor, ct).ConfigureAwait(false);
        if (autorizacion.EsFallo)
        {
            return RespuestaAplicacion.Desde<InversionDto>(autorizacion.Error);
        }

        var inversion = await _inversiones.ObtenerPorId(tx, inversionId, ct).ConfigureAwait(false);
        if (inversion is null)
        {
            return RespuestaAplicacion.Fallo<InversionDto>(
                CodigoErrorInversionNoEncontrada,
                "No se encontró la inversión financiera solicitada.");
        }

        var entidad = await _entidadesSfn.ObtenerPorId(tx, inversion.EntidadSfnId, ct).ConfigureAwait(false);
        if (entidad is null)
        {
            return RespuestaAplicacion.Fallo<InversionDto>(
                CodigoErrorEntidadNoAutorizada,
                "No se encontró la entidad financiera asociada a la inversión.");
        }

        await tx.Deshacer(ct).ConfigureAwait(false);
        return RespuestaAplicacion.Desde(
            Resultado<InversionDto>.Exito(
                ProyectarInversion(inversion, entidad, transaccionId: null, comprobante: null, numeroAsiento: null, string.Empty)));
    }

    private Resultado<Guid> ValidarSesion()
    {
        if (!sesion.Autenticada ||
            sesion.EsSistema ||
            sesion.UsuarioId is not { } actorId ||
            actorId == Guid.Empty ||
            sesion.SesionId is not { } sesionId ||
            sesionId == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorSesion,
                "Se requiere una sesión de usuario activa para registrar inversiones.");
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

        if (comandoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorComandoId, "El identificador del comando es obligatorio.");
        }

        return actor.Valor;
    }

    private async Task<Resultado> AutorizarContadorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        if (evaluadorCapacidades is not null)
        {
            var capacidad = await evaluadorCapacidades
                .ExigirOperacionPermitida(Dominio.Institucion.CodigosCapacidad.Inversiones, ct)
                .ConfigureAwait(false);
            if (capacidad.EsFallo)
            {
                return capacidad.Error;
            }
        }

        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoRegistrarInversion,
                "Se requiere el permiso efectivo d9.registrar_inversion para operar inversiones.")
            .Evaluar(rolesYPermisos);
    }

    private async Task<Resultado<int>> ResolverBaseDiasAsync(
        int? baseDiasSolicitada,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        if (baseDiasSolicitada.HasValue)
        {
            return baseDiasSolicitada.Value;
        }

        var parametroBase = await parametrosVigentes.BaseDiasAnio(fechaOperativa, ct).ConfigureAwait(false);
        if (parametroBase.EsFallo)
        {
            return parametroBase.Error;
        }

        if (parametroBase.Valor is not { } dias || dias <= 0)
        {
            return Error.Funcional(
                CodigoErrorParametroNoVigente,
                "No existe un parámetro vigente BASE_DIAS_ANIO para la fecha operativa.");
        }

        return dias;
    }

    private async Task<Resultado> ValidarLimitesPrudencialesAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid entidadSfnId,
        Dinero montoInversion,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var topeActivosRes = await parametrosVigentes.TopeActivos(fechaOperativa, ct).ConfigureAwait(false);
        if (topeActivosRes.EsFallo)
        {
            return topeActivosRes.Error;
        }

        var totalVigentes = await _inversiones.ObtenerTotalInversionesVigentes(tx, ct: ct).ConfigureAwait(false);
        var totalEntidad = await _inversiones.ObtenerTotalInversionesVigentes(tx, entidadSfnId, ct).ConfigureAwait(false);

        Tasa? pctConcentracion = null;
        var paramConcentracion = await parametrosVigentes
            .ObtenerVigente(CodigoParametroConcentracion, fechaOperativa, ct)
            .ConfigureAwait(false);
        if (paramConcentracion is not null)
        {
            pctConcentracion = paramConcentracion.Unidad switch
            {
                UnidadPorcentajeCentesimas => Tasa.DeCentesimasDePorcentaje(paramConcentracion.Valor),
                UnidadMillonesimas => Tasa.DeMillonesimas(paramConcentracion.Valor),
                _ => null,
            };

            if (pctConcentracion is null)
            {
                return Error.Tecnico(
                    "E-REG-UNIDAD-PARAMETRO",
                    $"El parámetro normativo «{CodigoParametroConcentracion}» registra una unidad incompatible ({paramConcentracion.Unidad}).");
            }
        }

        return Inversion.ValidarLimitesPrudenciales(
            montoInversion,
            totalVigentes,
            topeActivosRes.Valor,
            totalEntidad,
            topeActivosRes.Valor,
            pctConcentracion);
    }

    private static Resultado<DateOnly> ResolverVencimiento(
        DateOnly apertura,
        int? plazoDias,
        DateOnly? vencimiento,
        string? tipo)
    {
        if (vencimiento.HasValue && plazoDias.HasValue)
        {
            if (plazoDias.Value < 0 || apertura.AddDays(plazoDias.Value) != vencimiento.Value)
            {
                return Error.Funcional(
                    Inversion.CodigoErrorDatos,
                    "El plazo en días y la fecha de vencimiento informados no coinciden.");
            }

            return vencimiento.Value;
        }

        if (vencimiento.HasValue)
        {
            return vencimiento.Value;
        }

        if (plazoDias.HasValue)
        {
            var esPlazoFijo = string.Equals(tipo?.Trim(), Inversion.TipoPlazoFijo, StringComparison.OrdinalIgnoreCase);
            if (plazoDias.Value < 0 || (esPlazoFijo && plazoDias.Value == 0))
            {
                return Error.Funcional(
                    Inversion.CodigoErrorDatos,
                    "El plazo en días de la inversión debe ser mayor a cero.");
            }

            return apertura.AddDays(plazoDias.Value);
        }

        return Error.Funcional(
            Inversion.CodigoErrorDatos,
            "Debe indicar el plazo en días o la fecha de vencimiento de la inversión.");
    }

    private static InversionDto ProyectarInversion(
        Inversion inversion,
        EntidadSfn entidad,
        Guid? transaccionId,
        string? comprobante,
        string? numeroAsiento,
        string huella) =>
        new(
            inversion.InversionId,
            inversion.EntidadSfnId,
            entidad.CodigoEntidad,
            entidad.Tipo,
            inversion.Tipo,
            inversion.Monto.Centavos,
            inversion.Tasa.Millonesimas,
            inversion.Apertura,
            inversion.Vencimiento,
            inversion.PlazoDias,
            inversion.Estado,
            inversion.BaseDias,
            inversion.PeriodicidadPagoInteres,
            inversion.InteresDevengado.Centavos,
            inversion.RetencionIr.Centavos,
            inversion.CalcularRendimientoTotal().Centavos,
            inversion.CuentaContableId,
            inversion.AsientoId,
            transaccionId,
            comprobante,
            numeroAsiento,
            inversion.ResolucionId,
            [
                .. inversion.GenerarCronogramaRendimiento()
                    .Select(static c => new CuotaCronogramaInversionDto(
                        c.NumeroCuota,
                        c.FechaPago,
                        c.DiasPeriodo,
                        c.RendimientoEstimado.Centavos)),
            ],
            huella);

    private static string CalcularHuella<T>(T carga)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(carga);
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private sealed class EstrategiaRegistrarInversion(
        ServicioRegistrarInversion servicio,
        RegistrarInversionComando comando,
        string huella) : IEstrategiaComandoIdempotente<InversionDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarInversion;

        public string EntidadTabla => TablaInversion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) =>
            {
                var actor = servicio.ValidarSesion();
                return actor.EsFallo
                    ? Task.FromResult(Resultado.Fallo(actor.Error))
                    : servicio.AutorizarContadorAsync(tx, actor.Valor, ct);
            };

        public Resultado<InversionDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var dto = existente.Como<InversionDto>();
            return string.Equals(dto.Huella, huella, StringComparison.Ordinal)
                ? dto
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador del comando ya fue procesado con parámetros distintos.");
        }

        public async Task<Resultado<SalidaComando<InversionDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (comando.EntidadSfnId == Guid.Empty)
            {
                return Error.Funcional(
                    Inversion.CodigoErrorDatos,
                    "La entidad financiera autorizada es obligatoria.");
            }

            if (comando.TipoTransaccionId is { } tipoTxExplicito && tipoTxExplicito == Guid.Empty)
            {
                return Error.Funcional(
                    Inversion.CodigoErrorDatos,
                    "El identificador del tipo de transacción no es válido.");
            }

            var entidad = await servicio._entidadesSfn
                .ObtenerPorId(tx, comando.EntidadSfnId, ct)
                .ConfigureAwait(false);
            if (entidad is null)
            {
                return Error.Funcional(
                    CodigoErrorEntidadNoAutorizada,
                    "La entidad financiera indicada no está autorizada o registrada en el Sistema Financiero Nacional.");
            }

            var fechaOperativa = await servicio._asientos
                .ObtenerFechaOperativaAbierta(tx, ct)
                .ConfigureAwait(false);
            if (fechaOperativa is not { } fecha)
            {
                return Error.Funcional(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para registrar la inversión.");
            }

            var apertura = comando.Apertura ?? fecha;
            var vencimientoRes = ResolverVencimiento(apertura, comando.PlazoDias, comando.Vencimiento, comando.Tipo);
            if (vencimientoRes.EsFallo)
            {
                return vencimientoRes.Error;
            }

            var baseDiasRes = await servicio.ResolverBaseDiasAsync(comando.BaseDias, fecha, ct).ConfigureAwait(false);
            if (baseDiasRes.EsFallo)
            {
                return baseDiasRes.Error;
            }

            if (comando.CuentaContableId is { } cuentaContableId)
            {
                if (cuentaContableId == Guid.Empty ||
                    !await servicio._inversiones
                        .ExisteCuentaContableMovimiento(tx, cuentaContableId, ct)
                        .ConfigureAwait(false))
                {
                    return Error.Funcional(
                        CodigoErrorCuentaContableNoEncontrada,
                        "La cuenta contable indicada no existe o no admite movimientos.");
                }
            }

            if (comando.ResolucionId is { } resolucionId)
            {
                if (resolucionId == Guid.Empty ||
                    !await servicio._inversiones
                        .ExisteResolucionDirectivo(tx, resolucionId, ct)
                        .ConfigureAwait(false))
                {
                    return Error.Funcional(
                        CodigoErrorResolucionNoEncontrada,
                        "La resolución del órgano directivo indicada no existe o no pertenece al órgano directivo.");
                }
            }

            var monto = Dinero.DeCentavos(comando.MontoCentavos);
            var tasa = Tasa.DeMillonesimas(comando.TasaMillonesimas);
            var inversionRes = Inversion.Constituir(
                entidad.EntidadSfnId,
                comando.Tipo,
                monto,
                tasa,
                apertura,
                vencimientoRes.Valor,
                baseDiasRes.Valor,
                comando.PeriodicidadPagoInteres,
                comando.CuentaContableId,
                asientoId: null,
                resolucionId: comando.ResolucionId);
            if (inversionRes.EsFallo)
            {
                return inversionRes.Error;
            }

            var inversion = inversionRes.Valor;
            var limitesRes = await servicio
                .ValidarLimitesPrudencialesAsync(tx, entidad.EntidadSfnId, inversion.Monto, fecha, ct)
                .ConfigureAwait(false);
            if (limitesRes.EsFallo)
            {
                return limitesRes.Error;
            }

            var documentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte)
                ? null
                : comando.DocumentoSoporte.Trim();
            var glosa = string.IsNullOrWhiteSpace(comando.Glosa)
                ? $"Constitución de inversión {inversion.Tipo} en {entidad.CodigoEntidad}"
                : comando.Glosa.Trim();

            var solicitudContab = new SolicitudContabilizacion(
                TipoId: comando.TipoTransaccionId ?? TipoTransaccionInversionId,
                Valor: inversion.Monto,
                Glosa: glosa,
                DocumentoSoporte: documentoSoporte,
                FechaContable: fecha,
                SolicitudAprobacionId: comando.SolicitudAprobacionId,
                Partidas:
                [
                    new PartidaAContabilizar(
                        inversion.Monto,
                        Referencia: documentoSoporte ?? inversion.InversionId.ToString("D")),
                ]);

            var contabRes = await servicio._contabilizar
                .EjecutarEnTransaccion(tx, solicitudContab, ct)
                .ConfigureAwait(false);
            if (contabRes.EsFallo)
            {
                return contabRes.Error;
            }

            var vinculadaRes = inversion.VincularAsiento(contabRes.Valor.AsientoId);
            if (vinculadaRes.EsFallo)
            {
                return vinculadaRes.Error;
            }

            var inversionFinal = vinculadaRes.Valor;
            await servicio._inversiones.Insertar(tx, inversionFinal, ct).ConfigureAwait(false);

            var dto = ProyectarInversion(
                inversionFinal,
                entidad,
                contabRes.Valor.TransaccionId,
                contabRes.Valor.Comprobante,
                contabRes.Valor.NumeroAsiento,
                huella);

            return new SalidaComando<InversionDto>(inversionFinal.InversionId.ToString("D"), dto);
        }
    }
}
