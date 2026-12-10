using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.RiesgoCrediticio;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.RiesgoCrediticio;

namespace SICAFIN.Aplicacion.RiesgoCrediticio;

/// <summary>Comando idempotente para registrar la recuperación parcial o total de un crédito castigado.</summary>
public sealed record RecuperarCreditoCastigadoComando(
    Guid ComandoId,
    Guid CreditoId,
    long MontoCentavos,
    string? DocumentoSoporte = null,
    string? Glosa = null);

/// <summary>Proyección libre de dominio de una recuperación de cartera castigada contabilizada.</summary>
public sealed record RecuperacionCastigoDto(
    Guid CreditoId,
    string NumeroOperacion,
    DateOnly Fecha,
    long MontoRecuperadoCentavos,
    long SaldoCastigadoAnteriorCentavos,
    long SaldoCastigadoResultanteCentavos,
    bool RecuperacionTotal,
    Guid AsientoId,
    string NumeroAsiento,
    string Huella);

/// <summary>
/// Caso de uso de recuperación de cartera castigada (<c>CUC-2023</c>):
/// registra el ingreso por recuperación de activos castigados (<c>110105 / 560405</c>) y el reverso
/// proporcional en cuentas de orden (<c>7203 / 710310</c>) en un único asiento atómico y cuadrado.
/// </summary>
public sealed class ServicioRecuperarCreditoCastigado(
    EjecutorComandoIdempotente ejecutor,
    IRiesgoYProvisionesRepositorio repositorio,
    IAsientoContableRepositorio asientos,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion)
{
    public const string RolContador = "CONTADOR";
    public const string PermisoRecuperarCastigo = "d7.castigar_credito";
    public const string OperacionRecuperarCastigo = "RiesgoCrediticio.RecuperarCreditoCastigado";

    private const string TablaCastigo = "cre_castigo_credito";
    private const string CodigoCuentaEfectivo = "110105";
    private const string CodigoCuentaIngresoRecuperacion = "560405";
    private const string CodigoCuentaOrdenDeudoraCastigo = "710310";
    private const string CodigoCuentaOrdenAcreedoraCastigo = "7203";

    private readonly IRiesgoYProvisionesRepositorio _repositorio = repositorio;
    private readonly IAsientoContableRepositorio _asientos = asientos;
    private readonly ISesion _sesion = sesion;

    /// <summary>Ejecuta y contabiliza la recuperación parcial o total de un crédito castigado.</summary>
    public Task<RespuestaAplicacion<RecuperacionCastigoDto>> Recuperar(
        RecuperarCreditoCastigadoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!_sesion.Autenticada ||
            _sesion.EsSistema ||
            _sesion.UsuarioId is not { } actorId ||
            actorId == Guid.Empty ||
            _sesion.SesionId is not { } sesionId ||
            sesionId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<RecuperacionCastigoDto>(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario activa para registrar recuperaciones de cartera castigada."));
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<RecuperacionCastigoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio."));
        }

        var huella = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            comando.CreditoId,
            comando.MontoCentavos,
            DocumentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim(),
            Glosa = string.IsNullOrWhiteSpace(comando.Glosa) ? null : comando.Glosa.Trim(),
        })));

        return ejecutor.EjecutarParaServicio(
            new EstrategiaRecuperarCastigo(this, comando, actorId, huella),
            ct);
    }

    private async Task<Resultado> AutorizarContadorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolContador, StringComparer.Ordinal) ||
            !rolesYPermisos.Permisos.Contains(PermisoRecuperarCastigo, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso habilitado para recuperar cartera castigada.");
        }

        return Resultado.Exito();
    }

    private sealed class EstrategiaRecuperarCastigo(
        ServicioRecuperarCreditoCastigado padre,
        RecuperarCreditoCastigadoComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<RecuperacionCastigoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRecuperarCastigo;
        public string EntidadTabla => TablaCastigo;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => padre.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<RecuperacionCastigoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<RecuperacionCastigoDto>();
            if (!string.Equals(previo.Huella, huella, StringComparison.Ordinal))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado para otra recuperación de cartera castigada.");
            }

            return previo;
        }

        public async Task<Resultado<SalidaComando<RecuperacionCastigoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (comando.CreditoId == Guid.Empty)
            {
                return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del crédito es obligatorio.");
            }

            if (comando.MontoCentavos <= 0)
            {
                return Error.Funcional(
                    "E-CRE-RECUPERACION-MONTO",
                    "El monto recuperado de cartera castigada debe ser mayor que cero.");
            }

            var fechaOperativa = await padre._asientos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fechaOperativa is not { } fecha)
            {
                return Error.Funcional(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para registrar la recuperación.");
            }

            var periodo = await padre._asientos.ObtenerPeriodoParaFecha(tx, fecha, ct).ConfigureAwait(false);
            if (periodo is null || !periodo.EstaAbierto)
            {
                return Error.Funcional(
                    CodigosError.Con008,
                    "No existe un periodo contable abierto para la fecha operativa actual.");
            }

            var castigo = await padre._repositorio.ObtenerCastigoParaRecuperacion(tx, comando.CreditoId, ct).ConfigureAwait(false);
            if (castigo is null)
            {
                return Error.Funcional(
                    "E-CRE-CASTIGO-NO-ENCONTRADO",
                    "No se encontró un castigo registrado para el crédito indicado.");
            }

            var saldoPendienteCentavos = Math.Max(0L, checked(castigo.CapitalCastigadoCentavos - castigo.CapitalRecuperadoPrevioCentavos));
            var monto = Dinero.DeCentavos(comando.MontoCentavos);
            var saldoPendiente = Dinero.DeCentavos(saldoPendienteCentavos);

            var validacion = ReglasCastigoCredito.ValidarRecuperacion(
                castigo.EstadoCredito,
                monto,
                saldoPendiente);
            if (validacion.EsFallo)
            {
                return validacion.Error;
            }

            var cuentaEfectivo = await padre._repositorio
                .ObtenerCuentaContableMovimientoPorCodigo(tx, CodigoCuentaEfectivo, fecha, ct)
                .ConfigureAwait(false);
            var cuentaIngreso = await padre._repositorio
                .ObtenerCuentaContableMovimientoPorCodigo(tx, CodigoCuentaIngresoRecuperacion, fecha, ct)
                .ConfigureAwait(false);
            var cuentaOrdenDeudora = await padre._repositorio
                .ObtenerCuentaContableMovimientoPorCodigo(tx, CodigoCuentaOrdenDeudoraCastigo, fecha, ct)
                .ConfigureAwait(false);
            var cuentaOrdenAcreedora = await padre._repositorio
                .ObtenerCuentaContableMovimientoPorCodigo(tx, CodigoCuentaOrdenAcreedoraCastigo, fecha, ct)
                .ConfigureAwait(false);

            if (cuentaEfectivo is null || cuentaIngreso is null || cuentaOrdenDeudora is null || cuentaOrdenAcreedora is null)
            {
                return Error.Funcional(
                    CodigosError.Con013,
                    "Faltan cuentas contables vigentes (110105, 560405, 710310, 7203) para contabilizar la recuperación de cartera castigada.");
            }

            var numeroAsiento = await padre._asientos.GenerarSiguienteNumeroAsiento(tx, fecha, ct).ConfigureAwait(false);
            var glosa = string.IsNullOrWhiteSpace(comando.Glosa)
                ? $"Recuperación de cartera castigada crédito {castigo.NumeroOperacion}"
                : comando.Glosa.Trim();

            var borradorRes = AsientoContable.CrearBorrador(
                numeroAsiento,
                periodo.PeriodoContableId,
                fecha,
                TipoAsiento.Diario,
                OrigenAsiento.Automatico,
                glosa,
                AsientoContable.UsuarioSistemaId);
            if (borradorRes.EsFallo)
            {
                return borradorRes.Error;
            }

            var asiento = borradorRes.Valor;
            var refIngreso = string.IsNullOrWhiteSpace(comando.DocumentoSoporte)
                ? $"RECUP-INGRESO:{castigo.NumeroOperacion}"
                : comando.DocumentoSoporte.Trim();
            var refOrden = $"RECUP-CASTIGO:{castigo.NumeroOperacion}";

            // 1. Ingreso monetario por recuperación de activo castigado (110105 / 560405)
            // 2. Reverso proporcional de cuentas de orden (7203 / 710310)
            var lineas = new[]
            {
                asiento.Debitar(cuentaEfectivo.Value, monto, castigo.SocioId, refIngreso),
                asiento.Acreditar(cuentaIngreso.Value, monto, castigo.SocioId, refIngreso),
                asiento.Debitar(cuentaOrdenAcreedora.Value, monto, castigo.SocioId, refOrden),
                asiento.Acreditar(cuentaOrdenDeudora.Value, monto, castigo.SocioId, refOrden),
            };
            foreach (var r in lineas)
            {
                if (r.EsFallo)
                {
                    return r.Error;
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

            var saldoResultante = validacion.Valor;
            var dto = new RecuperacionCastigoDto(
                castigo.CreditoId,
                castigo.NumeroOperacion,
                fecha,
                monto.Centavos,
                saldoPendiente.Centavos,
                saldoResultante.Centavos,
                RecuperacionTotal: saldoResultante.Centavos == 0,
                asiento.AsientoId,
                asiento.Numero,
                huella);

            return new SalidaComando<RecuperacionCastigoDto>(asiento.AsientoId.ToString("D"), dto);
        }
    }
}
