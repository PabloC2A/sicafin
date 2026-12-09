using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.RiesgoCrediticio;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.RiesgoCrediticio;


namespace SICAFIN.Aplicacion.RiesgoCrediticio;

/// <summary>Comando idempotente para calificar y provisionar cartera al corte (<c>SCRUM-97 / CU-D7.1</c>).</summary>
public sealed record CalificarCarteraComando(
    Guid ComandoId,
    DateOnly FechaCorte,
    string? Glosa = null);

/// <summary>Resumen de cartera calificada por categoría (solo tipos primitivos).</summary>
public sealed record ResumenCategoriaCarteraDto(
    string Categoria,
    int CantidadCreditos,
    long SaldoTotalCentavos,
    long BaseProvisionCentavos,
    long ProvisionRequeridaCentavos,
    long ProvisionConstituidaCentavos);

/// <summary>Proyección libre de dominio del resultado de calificación y provisión de cartera.</summary>
public sealed record CalificacionCarteraDto(
    DateOnly FechaCorte,
    Guid PeriodoContableId,
    int TotalCreditosCalificados,
    long SaldoTotalCentavos,
    long CoberturaAutoliquidableTotalCentavos,
    long BaseProvisionTotalCentavos,
    long ProvisionRequeridaTotalCentavos,
    long ProvisionConstituidaTotalCentavos,
    long ProvisionContabilizadaCentavos,
    Guid? AsientoId,
    string? NumeroAsiento,
    bool ContabilizadoConAprobacionDirectivo,
    IReadOnlyList<ResumenCategoriaCarteraDto> ResumenPorCategoria,
    string Huella);

/// <summary>
/// Caso de uso <c>CU-D7.1 Calificar y provisionar cartera</c> (<c>SCRUM-97</c>, <c>N-02</c>):
/// aplica a cada crédito vigente la matriz versionada de su segmento, congela <c>cre_corte_credito</c>
/// y contabiliza la provisión cuando la política cuenta con resolución aprobatoria del órgano directivo.
/// </summary>
public sealed class ServicioCalificarYProvisionarCartera(
    EjecutorComandoIdempotente ejecutor,
    IRiesgoYProvisionesRepositorio repositorio,
    IAsientoContableRepositorio asientos,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion)
{
    public const string RolContador = "CONTADOR";
    public const string PermisoCalificarCartera = "d7.calificar_y_provisionar_cartera";
    public const string OperacionCalificarCartera = "D7.CalificarCartera";

    private const string TablaCorteCredito = "cre_corte_credito";
    private const string CodigoCuentaGastoConsumo = "440220";
    private const string CodigoCuentaProvisionConsumo = "149910";
    private const string CodigoCuentaGastoMicro = "440240";
    private const string CodigoCuentaProvisionMicro = "149920";

    private readonly IRiesgoYProvisionesRepositorio _repositorio = repositorio;
    private readonly IAsientoContableRepositorio _asientos = asientos;
    private readonly ISesion _sesion = sesion;
    private readonly MotorCalificacion _motor = new();

    /// <summary>Ejecuta la calificación trimestral de cartera y contabiliza su provisión si aplica.</summary>
    public Task<RespuestaAplicacion<CalificacionCarteraDto>> CalificarCartera(
        CalificarCarteraComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<CalificacionCarteraDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.FechaCorte,
            Glosa = string.IsNullOrWhiteSpace(comando.Glosa) ? null : comando.Glosa.Trim(),
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaCalificarCartera(this, comando, actor.Valor, huella),
            ct);
    }

    private Resultado<Guid> ValidarSesionYComando(Guid comandoId)
    {
        if (!_sesion.Autenticada ||
            _sesion.EsSistema ||
            _sesion.UsuarioId is not { } actorId ||
            actorId == Guid.Empty ||
            _sesion.SesionId is not { } sesionId ||
            sesionId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario activa para calificar la cartera.");
        }

        if (comandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        return actorId;
    }

    private async Task<Resultado> AutorizarContadorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolContador, StringComparer.Ordinal) ||
            !rolesYPermisos.Permisos.Contains(PermisoCalificarCartera, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso d7.calificar_y_provisionar_cartera para calificar cartera.");
        }

        return Resultado.Exito();
    }

    private static (long PorVencer, long NoDevenga, long Vencido) DescomponerSaldo(CreditoParaCorteDatos credito)
    {
        var saldo = credito.SaldoCapitalCentavos;
        if (string.Equals(credito.EstadoCartera, "VENCIDA", StringComparison.Ordinal))
        {
            var vencido = credito.CapitalVencidoCentavos > 0
                ? Math.Min(credito.CapitalVencidoCentavos, saldo)
                : saldo;
            return (saldo - vencido, 0L, vencido);
        }

        if (string.Equals(credito.EstadoCartera, "NO_DEVENGA", StringComparison.Ordinal))
        {
            return (0L, saldo, 0L);
        }

        return (saldo, 0L, 0L);
    }

    private static string CalcularHuella<T>(T carga) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(carga)));

    private sealed class EstrategiaCalificarCartera(
        ServicioCalificarYProvisionarCartera padre,
        CalificarCarteraComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<CalificacionCarteraDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionCalificarCartera;
        public string EntidadTabla => TablaCorteCredito;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => padre.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<CalificacionCarteraDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<CalificacionCarteraDto>();
            if (!string.Equals(previo.Huella, huella, StringComparison.Ordinal))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros de corte distintos.");
            }

            return previo;
        }

        public async Task<Resultado<SalidaComando<CalificacionCarteraDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var periodo = await padre._asientos.ObtenerPeriodoParaFecha(tx, comando.FechaCorte, ct).ConfigureAwait(false);
            if (periodo is null || !periodo.EstaAbierto)
            {
                return Error.Funcional(
                    CodigosError.Con008,
                    "No existe un periodo contable abierto para la fecha de corte indicada.");
            }

            var bandas = await padre._repositorio
                .ListarBandasVigentes(tx, MotorCalificacion.TipoActivoCartera, comando.FechaCorte, ct)
                .ConfigureAwait(false);

            var creditos = await padre._repositorio
                .ListarCreditosVigentesParaCorte(tx, comando.FechaCorte, ct)
                .ConfigureAwait(false);

            var preparacion = new List<(CreditoParaCorteDatos Credito, (long PorVencer, long NoDevenga, long Vencido) Saldo, EntradaCalificacionCredito Entrada, ResultadoCalificacionCredito Calificacion)>(creditos.Count);
            foreach (var credito in creditos)
            {
                var saldo = DescomponerSaldo(credito);
                var entrada = new EntradaCalificacionCredito(
                    credito.CreditoId,
                    credito.SegmentoId,
                    comando.FechaCorte,
                    credito.DiasMora,
                    Dinero.DeCentavos(saldo.PorVencer),
                    Dinero.DeCentavos(saldo.NoDevenga),
                    Dinero.DeCentavos(saldo.Vencido),
                    Dinero.DeCentavos(credito.CoberturaAutoliquidableCentavos),
                    Dinero.DeCentavos(credito.CoberturaHipotecariaCentavos),
                    Dinero.DeCentavos(credito.ProvisionPreviaCentavos));

                var calificacionRes = padre._motor.CalificarCredito(entrada, bandas);
                if (calificacionRes.EsFallo)
                {
                    return calificacionRes.Error;
                }

                preparacion.Add((credito, saldo, entrada, calificacionRes.Valor));
            }

            // Efecto arrastre (homologación) por socio: todas las operaciones del mismo deudor adoptan su peor categoría.
            var arrastreRes = padre._motor.AplicarArrastrePorSocio(
                [.. preparacion.Select(static p => (p.Credito.SocioId, p.Entrada, p.Calificacion))],
                bandas);
            if (arrastreRes.EsFallo)
            {
                return arrastreRes.Error;
            }

            var homologadas = arrastreRes.Valor;
            var resultados = new List<(CreditoParaCorteDatos Credito, ResultadoCalificacionCredito Calificacion)>(creditos.Count);
            var ajustesPorSegmento = new Dictionary<Guid, (string CodigoSegmento, long DeltaCentavos)>();
            var todasAprobadas = creditos.Count > 0;

            for (var i = 0; i < preparacion.Count; i++)
            {
                var credito = preparacion[i].Credito;
                var (porVencer, noDevenga, vencido) = preparacion[i].Saldo;
                var cal = homologadas[i];

                var corte = new CorteCreditoRegistro(
                    credito.CreditoId,
                    comando.FechaCorte,
                    periodo.PeriodoContableId,
                    credito.DiasMora,
                    cal.Categoria,
                    cal.PoliticaProvisionId,
                    porVencer,
                    noDevenga,
                    vencido,
                    cal.SaldoTotal.Centavos,
                    CuotaPeriodoCentavos: 0L,
                    credito.TipoOperacion,
                    cal.CoberturaAutoliquidable.Centavos,
                    Math.Min(credito.CoberturaHipotecariaCentavos, cal.SaldoTotal.Centavos),
                    cal.BaseProvision.Centavos,
                    cal.ProvisionRequerida.Centavos,
                    cal.ProvisionConstituida.Centavos,
                    credito.InteresDevengadoCentavos,
                    credito.InteresEnSuspensoCentavos,
                    credito.SegmentoId,
                    credito.CodigoSegmento);

                await padre._repositorio.InsertarOActualizarCorteCredito(tx, corte, ct).ConfigureAwait(false);
                resultados.Add((credito, cal));

                if (!cal.PoliticaAprobadaPorDirectivo)
                {
                    todasAprobadas = false;
                    continue;
                }

                var deltaProvision = checked(cal.ProvisionConstituida.Centavos - credito.ProvisionPreviaCentavos);
                if (deltaProvision != 0)
                {
                    if (ajustesPorSegmento.TryGetValue(credito.SegmentoId, out var acumulado))
                    {
                        ajustesPorSegmento[credito.SegmentoId] = (acumulado.CodigoSegmento, checked(acumulado.DeltaCentavos + deltaProvision));
                    }
                    else
                    {
                        ajustesPorSegmento[credito.SegmentoId] = (credito.CodigoSegmento, deltaProvision);
                    }
                }
            }

            Guid? asientoId = null;
            string? numeroAsiento = null;
            var segmentosConAjuste = ajustesPorSegmento
                .Where(static kv => kv.Value.DeltaCentavos != 0)
                .OrderBy(static kv => kv.Value.CodigoSegmento, StringComparer.Ordinal)
                .ToArray();
            var totalContabilizado = segmentosConAjuste.Aggregate(0L, static (acc, kv) => checked(acc + kv.Value.DeltaCentavos));

            if (segmentosConAjuste.Length > 0)
            {
                var contabilizacion = await ContabilizarProvisionAsync(
                    tx,
                    periodo,
                    segmentosConAjuste,
                    ct).ConfigureAwait(false);

                if (contabilizacion.EsFallo)
                {
                    return contabilizacion.Error;
                }

                asientoId = contabilizacion.Valor.AsientoId;
                numeroAsiento = contabilizacion.Valor.Numero;
            }

            var resumen = resultados
                .GroupBy(static r => r.Calificacion.Categoria, StringComparer.Ordinal)
                .OrderBy(static g => g.Key, StringComparer.Ordinal)
                .Select(static g => new ResumenCategoriaCarteraDto(
                    g.Key,
                    g.Count(),
                    g.Sum(static x => x.Calificacion.SaldoTotal.Centavos),
                    g.Sum(static x => x.Calificacion.BaseProvision.Centavos),
                    g.Sum(static x => x.Calificacion.ProvisionRequerida.Centavos),
                    g.Sum(static x => x.Calificacion.ProvisionConstituida.Centavos)))
                .ToArray();

            var dto = new CalificacionCarteraDto(
                comando.FechaCorte,
                periodo.PeriodoContableId,
                resultados.Count,
                resultados.Sum(static r => r.Calificacion.SaldoTotal.Centavos),
                resultados.Sum(static r => r.Calificacion.CoberturaAutoliquidable.Centavos),
                resultados.Sum(static r => r.Calificacion.BaseProvision.Centavos),
                resultados.Sum(static r => r.Calificacion.ProvisionRequerida.Centavos),
                resultados.Sum(static r => r.Calificacion.ProvisionConstituida.Centavos),
                totalContabilizado,
                asientoId,
                numeroAsiento,
                todasAprobadas && asientoId is not null,
                resumen,
                huella);

            var registroId = comando.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return new SalidaComando<CalificacionCarteraDto>(registroId, dto);
        }

        private async Task<Resultado<(Guid AsientoId, string Numero)>> ContabilizarProvisionAsync(
            ITransaccionUnidadDeTrabajo tx,
            PeriodoContableContexto periodo,
            IReadOnlyList<KeyValuePair<Guid, (string CodigoSegmento, long DeltaCentavos)>> ajustesPorSegmento,
            CancellationToken ct)
        {
            var numero = await padre._asientos.GenerarSiguienteNumeroAsiento(tx, comando.FechaCorte, ct).ConfigureAwait(false);
            var glosa = string.IsNullOrWhiteSpace(comando.Glosa)
                ? $"Provisión de cartera al corte {comando.FechaCorte:yyyy-MM-dd}"
                : comando.Glosa.Trim();

            var borradorRes = AsientoContable.CrearBorrador(
                numero,
                periodo.PeriodoContableId,
                comando.FechaCorte,
                TipoAsiento.Provision,
                OrigenAsiento.Automatico,
                glosa,
                AsientoContable.UsuarioSistemaId);

            if (borradorRes.EsFallo)
            {
                return borradorRes.Error;
            }

            var asiento = borradorRes.Valor;

            foreach (var (segmentoId, (codigoSegmento, deltaCentavos)) in ajustesPorSegmento)
            {
                var esLiberacion = deltaCentavos < 0;
                var cuentas = await ResolverCuentasProvisionSegmentoAsync(
                    tx,
                    segmentoId,
                    codigoSegmento,
                    esLiberacion,
                    ct).ConfigureAwait(false);
                if (cuentas.EsFallo)
                {
                    return cuentas.Error;
                }

                var montoAbs = Dinero.DeCentavos(Math.Abs(deltaCentavos));
                var segmentoTag = string.IsNullOrWhiteSpace(codigoSegmento)
                    ? "CARTERA"
                    : codigoSegmento.Trim().ToUpperInvariant();
                var referencia = esLiberacion
                    ? $"LIBERACION-PROVISION-{segmentoTag}"
                    : $"PROVISION-{segmentoTag}";

                var d = asiento.Debitar(cuentas.Valor.CuentaDebeId, montoAbs, null, referencia);
                if (d.EsFallo)
                {
                    return d.Error;
                }

                var h = asiento.Acreditar(cuentas.Valor.CuentaHaberId, montoAbs, null, referencia);
                if (h.EsFallo)
                {
                    return h.Error;
                }
            }

            using (padre._sesion.AmbitoSistema())
            {
                await padre._asientos.InsertarBorradorYDetalles(tx, asiento, ct).ConfigureAwait(false);
                var aprobacion = asiento.Aprobar(AsientoContable.UsuarioSistemaId);
                if (aprobacion.EsFallo)
                {
                    return aprobacion.Error;
                }

                await padre._asientos.Aprobar(tx, asiento.AsientoId, AsientoContable.UsuarioSistemaId, ct).ConfigureAwait(false);
            }

            return (asiento.AsientoId, asiento.Numero);
        }

        private async Task<Resultado<(Guid CuentaDebeId, Guid CuentaHaberId)>> ResolverCuentasProvisionSegmentoAsync(
            ITransaccionUnidadDeTrabajo tx,
            Guid segmentoId,
            string codigoSegmento,
            bool esLiberacion,
            CancellationToken ct)
        {
            var desdeMatriz = await padre._repositorio
                .ObtenerCuentasProvisionDesdeMatriz(tx, segmentoId, comando.FechaCorte, esLiberacion, ct)
                .ConfigureAwait(false);
            if (desdeMatriz is { } parMatriz)
            {
                return parMatriz;
            }

            var (codigoGasto, codigoProvision) = string.Equals(codigoSegmento, "CONSUMO", StringComparison.OrdinalIgnoreCase)
                ? (CodigoCuentaGastoConsumo, CodigoCuentaProvisionConsumo)
                : (CodigoCuentaGastoMicro, CodigoCuentaProvisionMicro);

            var gasto = await padre._repositorio
                .ObtenerCuentaContableMovimientoPorCodigo(tx, codigoGasto, comando.FechaCorte, ct)
                .ConfigureAwait(false);
            var provision = await padre._repositorio
                .ObtenerCuentaContableMovimientoPorCodigo(tx, codigoProvision, comando.FechaCorte, ct)
                .ConfigureAwait(false);

            if (gasto is null || provision is null)
            {
                return Error.Funcional(
                    CodigosError.Con013,
                    $"No se encontraron vigentes las cuentas contables {codigoGasto} y {codigoProvision} para provisión del segmento {codigoSegmento}.");
            }

            return esLiberacion
                ? (provision.Value, gasto.Value)
                : (gasto.Value, provision.Value);
        }
    }
}
