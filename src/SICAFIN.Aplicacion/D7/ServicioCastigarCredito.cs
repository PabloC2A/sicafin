using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RiesgoYProvisiones;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;
using SICAFIN.Dominio.RiesgoYProvisiones;

namespace SICAFIN.Aplicacion.D7;

/// <summary>Comando idempotente para castigar un crédito en categoría E con provisión 100 % (<c>SCRUM-101 / CU-D7.4</c>).</summary>
public sealed record CastigarCreditoComando(
    Guid ComandoId,
    Guid CreditoId,
    Guid ResolucionId,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null,
    bool PorIncobrabilidad = false,
    string? DocumentoSoporte = null,
    string? Glosa = null);

/// <summary>Proyección libre de dominio del castigo de crédito contabilizado en cuentas de orden.</summary>
public sealed record CastigoCreditoDto(
    Guid CastigoId,
    Guid CreditoId,
    string NumeroOperacion,
    DateOnly Fecha,
    long CapitalCentavos,
    long InteresesRegularizadosCentavos,
    Guid ResolucionId,
    Guid TransaccionId,
    string Comprobante,
    Guid AsientoId,
    string NumeroAsiento,
    Guid? AsientoRegularizacionInteresesId,
    string EstadoCreditoResultante,
    string Huella);

/// <summary>
/// Caso de uso <c>CU-D7.4 Castigar crédito</c> (<c>SCRUM-101</c>, <c>COMYF Art. 207</c>, <c>CUC-2023</c>):
/// verifica categoría <c>E</c> con provisión del 100 %, antigüedad o incobrabilidad autorizada por el
/// órgano directivo, exige doble firma (<c>R-03</c>), contabiliza atómicamente el castigo en cuentas de
/// orden (<c>710310</c> / <c>7203</c>) y baja contra provisión (<c>1499*</c>), regulariza intereses por
/// cobrar (<c>1603*</c>) y marca el crédito como <c>CASTIGADO</c>.
/// </summary>
public sealed class ServicioCastigarCredito(
    EjecutorComandoIdempotente ejecutor,
    IRiesgoYProvisionesRepositorio repositorio,
    IAsientoContableRepositorio asientos,
    IParametrosVigentes parametrosVigentes,
    Contabilizar contabilizar,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion)
{
    public const string RolContador = "CONTADOR";
    public const string PermisoCastigarCredito = "d7.castigar_credito";
    public const string OperacionCastigarCredito = "D7.CastigarCredito";

    /// <summary>Identificador sembrado en <c>tes_tipo_transaccion</c> para operaciones <c>CASTIGO</c>.</summary>
    public static readonly Guid TipoTransaccionCastigoId = Guid.Parse("55f12b7e-d620-5fa0-8e40-9a6afcc6dfcf");

    private const string TablaCastigo = "cre_castigo_credito";
    private const string CodigoParametroDiasAlertaCastigo = "DIAS_ALERTA_CASTIGO";

    private readonly IRiesgoYProvisionesRepositorio _repositorio = repositorio;
    private readonly IAsientoContableRepositorio _asientos = asientos;
    private readonly IParametrosVigentes _parametrosVigentes = parametrosVigentes;
    private readonly Contabilizar _contabilizar = contabilizar;
    private readonly ISesion _sesion = sesion;

    /// <summary>Ejecuta el castigo contable del crédito en una única unidad de trabajo atómica.</summary>
    public Task<RespuestaAplicacion<CastigoCreditoDto>> Castigar(
        CastigarCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<CastigoCreditoDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.CreditoId,
            comando.ResolucionId,
            comando.SolicitudAprobacionId,
            comando.AprobadoPor,
            comando.PorIncobrabilidad,
            DocumentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim(),
            Glosa = string.IsNullOrWhiteSpace(comando.Glosa) ? null : comando.Glosa.Trim(),
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaCastigarCredito(this, comando, actor.Valor, huella),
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
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario activa para castigar créditos.");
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
            !rolesYPermisos.Permisos.Contains(PermisoCastigarCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso d7.castigar_credito para castigar créditos.");
        }

        return Resultado.Exito();
    }

    private static (string CuentaIngreso, string CuentaInteresPorCobrar) ResolverCuentasIntereses(string codigoSegmento) =>
        codigoSegmento.Trim().ToUpperInvariant() switch
        {
            "CONSUMO" => ("510410", "160310"),
            "EDUCATIVO" => ("510428", "160341"),
            _ => ("510420", "160320"),
        };

    private static string CalcularHuella<T>(T carga) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(carga)));

    private sealed class EstrategiaCastigarCredito(
        ServicioCastigarCredito padre,
        CastigarCreditoComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<CastigoCreditoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionCastigarCredito;
        public string EntidadTabla => TablaCastigo;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => padre.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<CastigoCreditoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<CastigoCreditoDto>();
            if (!string.Equals(previo.Huella, huella, StringComparison.Ordinal))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado para castigar otro crédito.");
            }

            return previo;
        }

        public async Task<Resultado<SalidaComando<CastigoCreditoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (comando.CreditoId == Guid.Empty)
            {
                return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del crédito es obligatorio.");
            }

            if (comando.ResolucionId == Guid.Empty)
            {
                return Error.Funcional(
                    ReglasCastigoCredito.CodigoErrorResolucionInvalida,
                    "La resolución del órgano directivo es obligatoria para castigar un crédito.");
            }

            var fechaOperativa = await padre._asientos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fechaOperativa is not { } fecha)
            {
                return Error.Funcional(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para ejecutar el castigo de crédito.");
            }

            var parametroDias = await padre._parametrosVigentes
                .ObtenerVigente(CodigoParametroDiasAlertaCastigo, fecha, ct)
                .ConfigureAwait(false);
            if (parametroDias is null || parametroDias.Valor <= 0)
            {
                return Error.Funcional(
                    "E-REG-PARAMETRO-NO-VIGENTE",
                    "No existe un valor vigente del parámetro normativo DIAS_ALERTA_CASTIGO.");
            }

            var credito = await padre._repositorio.ObtenerCreditoParaCastigo(tx, comando.CreditoId, ct).ConfigureAwait(false);
            if (credito is null)
            {
                return Error.Funcional(
                    "E-CRE-NO-ENCONTRADO",
                    "No se encontró el crédito indicado para el castigo.");
            }

            var tipoOrgano = await padre._repositorio
                .ObtenerTipoOrganoDeResolucion(tx, comando.ResolucionId, ct)
                .ConfigureAwait(false);

            var elegibilidad = ReglasCastigoCredito.ValidarElegibilidad(
                credito.Estado,
                Dinero.DeCentavos(credito.SaldoCapitalCentavos),
                credito.CategoriaUltimoCorte,
                credito.ProvisionConstituidaUltimoCorteCentavos is { } p ? Dinero.DeCentavos(p) : null,
                credito.SaldoUltimoCorteCentavos is { } s ? Dinero.DeCentavos(s) : null,
                credito.DiasMora,
                checked((int)parametroDias.Valor),
                comando.PorIncobrabilidad,
                tipoOrgano);

            if (elegibilidad.EsFallo)
            {
                return elegibilidad.Error;
            }

            var capital = Dinero.DeCentavos(credito.SaldoCapitalCentavos);
            var partidas = new List<PartidaAContabilizar>(2);

            var tieneBajaVencida = await padre._repositorio.ExisteReglaMatrizContable(
                tx,
                TipoTransaccionCastigoId,
                "CAPITAL",
                credito.SegmentoId,
                "VENCIDA",
                fecha,
                ct).ConfigureAwait(false);

            if (tieneBajaVencida)
            {
                partidas.Add(new PartidaAContabilizar(
                    capital,
                    Componente: "CAPITAL",
                    SegmentoId: credito.SegmentoId,
                    EstadoCartera: "VENCIDA",
                    SocioId: credito.SocioId,
                    Referencia: $"CASTIGO-BAJA:{credito.NumeroOperacion}"));
            }

            partidas.Add(new PartidaAContabilizar(
                capital,
                Componente: "CAPITAL",
                SegmentoId: null,
                EstadoCartera: "CASTIGADA",
                SocioId: credito.SocioId,
                Referencia: $"CASTIGO-ORDEN:{credito.NumeroOperacion}"));

            var valorTransaccion = Dinero.DeCentavos(partidas.Aggregate(0L, static (acc, p) => checked(acc + p.Monto.Centavos)));
            var glosa = string.IsNullOrWhiteSpace(comando.Glosa)
                ? $"Castigo de crédito {credito.NumeroOperacion} a cuentas de orden (710310 / 7203)"
                : comando.Glosa.Trim();

            var solicitudContable = new SolicitudContabilizacion(
                TipoTransaccionCastigoId,
                valorTransaccion,
                glosa,
                SocioId: credito.SocioId,
                DocumentoSoporte: string.IsNullOrWhiteSpace(comando.DocumentoSoporte)
                    ? credito.NumeroOperacion
                    : comando.DocumentoSoporte.Trim(),
                FechaContable: fecha,
                AprobadoPor: comando.AprobadoPor,
                SolicitudAprobacionId: comando.SolicitudAprobacionId,
                Partidas: partidas);

            var contabilizado = await padre._contabilizar
                .EjecutarEnTransaccion(tx, solicitudContable, ct)
                .ConfigureAwait(false);
            if (contabilizado.EsFallo)
            {
                return contabilizado.Error;
            }

            Guid? asientoInteresesId = null;
            if (credito.InteresDevengadoCentavos > 0)
            {
                var regInteres = await RegularizarInteresesPorCobrarAsync(
                    tx,
                    fecha,
                    credito,
                    ct).ConfigureAwait(false);
                if (regInteres.EsFallo)
                {
                    return regInteres.Error;
                }

                asientoInteresesId = regInteres.Valor;
            }

            var castigoId = Guid.CreateVersion7();
            var registroCastigo = new CastigoCreditoRegistro(
                castigoId,
                credito.CreditoId,
                fecha,
                credito.SaldoCapitalCentavos,
                credito.InteresDevengadoCentavos,
                comando.ResolucionId,
                contabilizado.Valor.AsientoId);

            await padre._repositorio.InsertarCastigoCredito(tx, registroCastigo, ct).ConfigureAwait(false);
            await padre._repositorio
                .MarcarCreditoCastigado(tx, credito.CreditoId, credito.InteresDevengadoCentavos, ct)
                .ConfigureAwait(false);

            if (credito.FechaUltimoCorte is { } fechaCorte)
            {
                await padre._repositorio
                    .ActualizarCorteCastigoSiExiste(tx, credito.CreditoId, fechaCorte, credito.SaldoCapitalCentavos, fecha, ct)
                    .ConfigureAwait(false);
            }

            var dto = new CastigoCreditoDto(
                castigoId,
                credito.CreditoId,
                credito.NumeroOperacion,
                fecha,
                credito.SaldoCapitalCentavos,
                credito.InteresDevengadoCentavos,
                comando.ResolucionId,
                contabilizado.Valor.TransaccionId,
                contabilizado.Valor.Comprobante,
                contabilizado.Valor.AsientoId,
                contabilizado.Valor.NumeroAsiento,
                asientoInteresesId,
                "CASTIGADO",
                huella);

            return new SalidaComando<CastigoCreditoDto>(castigoId.ToString("D"), dto);
        }

        private async Task<Resultado<Guid>> RegularizarInteresesPorCobrarAsync(
            ITransaccionUnidadDeTrabajo tx,
            DateOnly fecha,
            CreditoParaCastigoDatos credito,
            CancellationToken ct)
        {
            var periodo = await padre._asientos.ObtenerPeriodoParaFecha(tx, fecha, ct).ConfigureAwait(false);
            if (periodo is null || !periodo.EstaAbierto)
            {
                return Error.Funcional(CodigosError.Con008, "No existe un periodo contable abierto para regularizar los intereses.");
            }

            var (codigoIngreso, codigoInteresPorCobrar) = ResolverCuentasIntereses(credito.CodigoSegmento);
            var cuentaDebe = await padre._repositorio
                .ObtenerCuentaContableMovimientoPorCodigo(tx, codigoIngreso, fecha, ct)
                .ConfigureAwait(false);
            var cuentaHaber = await padre._repositorio
                .ObtenerCuentaContableMovimientoPorCodigo(tx, codigoInteresPorCobrar, fecha, ct)
                .ConfigureAwait(false);

            if (cuentaDebe is null || cuentaHaber is null)
            {
                return Error.Funcional(
                    CodigosError.Con013,
                    $"No se encontraron cuentas vigentes {codigoIngreso} y {codigoInteresPorCobrar} para regularizar intereses por cobrar.");
            }

            var numero = await padre._asientos.GenerarSiguienteNumeroAsiento(tx, fecha, ct).ConfigureAwait(false);
            var monto = Dinero.DeCentavos(credito.InteresDevengadoCentavos);
            var borradorRes = AsientoContable.CrearBorrador(
                numero,
                periodo.PeriodoContableId,
                fecha,
                TipoAsiento.Ajuste,
                OrigenAsiento.Automatico,
                $"Regularización de intereses por cobrar ({codigoInteresPorCobrar}) por castigo del crédito {credito.NumeroOperacion}",
                AsientoContable.UsuarioSistemaId);
            if (borradorRes.EsFallo)
            {
                return borradorRes.Error;
            }

            var asiento = borradorRes.Valor;
            var d = asiento.Debitar(cuentaDebe.Value, monto, credito.SocioId, $"REG-1603:{credito.NumeroOperacion}");
            if (d.EsFallo)
            {
                return d.Error;
            }

            var h = asiento.Acreditar(cuentaHaber.Value, monto, credito.SocioId, $"REG-1603:{credito.NumeroOperacion}");
            if (h.EsFallo)
            {
                return h.Error;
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

            return asiento.AsientoId;
        }
    }
}
