using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.Socios;

/// <summary>Comando idempotente para abrir una cuenta de ahorro a la vista.</summary>
public sealed record AbrirCuentaDeAhorroComando(
    Guid ComandoId,
    Guid SocioId,
    long? DepositoInicialCentavos = null,
    Guid? TurnoId = null,
    string? DocumentoSoporte = null,
    Guid? ProductoId = null,
    Guid? VersionEsperadaId = null);

/// <summary>Proyección DTO de la cuenta de ahorro abierta o existente (<c>aho_cuenta_ahorro</c>).</summary>
public sealed record CuentaAhorroDto(
    Guid CuentaAhorroId,
    Guid SocioId,
    string NumeroCuenta,
    string TipoCuenta,
    string TipoDeposito,
    DateOnly FechaApertura,
    long SaldoContableCentavos,
    long SaldoBloqueadoCentavos,
    long SaldoDisponibleCentavos,
    string Estado,
    Guid? ProductoId);

/// <summary>Proyección DTO del depósito inicial contabilizado en la misma unidad de trabajo.</summary>
public sealed record DepositoInicialDto(
    Guid MovimientoId,
    Guid TransaccionId,
    string Comprobante,
    Guid AsientoId,
    string NumeroAsiento,
    long MontoCentavos,
    bool RequiereFormularioLicitud);

/// <summary>Resultado confirmado de la apertura de cuenta de ahorro.</summary>
public sealed record CuentaAhorroAbiertaDto(
    CuentaAhorroDto Cuenta,
    bool YaExistia,
    DepositoInicialDto? DepositoInicial,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso Abrir cuenta de ahorro:
/// verifica que el socio esté <c>ACTIVO</c>, aplica la regla de una cuenta por socio mostrando la
/// cuenta existente si ya posee una, valida el monto mínimo de apertura vigente,
/// abre la cuenta a la vista en estado <c>ACTIVA</c> con saldo cero y, si el socio entrega
/// un depósito inicial, contabiliza y acredita el depósito en la misma unidad de trabajo
/// <c>BEGIN IMMEDIATE</c>.
/// </summary>
public sealed class ServicioAbrirCuentaDeAhorro
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para abrir cuentas de ahorro.</summary>
    public const string PermisoAbrirCuentaDeAhorro = "d3.abrir_cuenta_de_ahorro";

    /// <summary>Código opcional de parámetro normativo para el monto mínimo de apertura en centavos.</summary>
    public const string CodigoMontoMinimoApertura = "MONTO_MINIMO_APERTURA";

    private const string RolSecretario = "SECRETARIO";
    private const string OperacionAbrirCuenta = "D3.AbrirCuentaDeAhorro";
    private const string TablaCuentaAhorro = "aho_cuenta_ahorro";
    private const string UnidadUsdCentavos = "USD_CENTAVOS";

    private readonly IUnidadDeTrabajo _unidad;
    private readonly ITraductorErrores _traductor;
    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ISocioRepositorio _socios;
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly Contabilizar _contabilizar;

    /// <summary>Inicializa el servicio transaccional de apertura de cuentas de ahorro.</summary>
    public ServicioAbrirCuentaDeAhorro(
        EjecutorComandoIdempotente ejecutor,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ISocioRepositorio socios,
        ICuentaAhorroRepositorio cuentas,
        IParametrosVigentes parametrosVigentes,
        Contabilizar contabilizar,
        IUnidadDeTrabajo unidad,
        ITraductorErrores traductor)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(cuentas);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(contabilizar);

        _unidad = unidad ?? throw new ArgumentNullException(nameof(unidad));
        _traductor = traductor ?? throw new ArgumentNullException(nameof(traductor));
        _ejecutor = ejecutor;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _socios = socios;
        _cuentas = cuentas;
        _parametrosVigentes = parametrosVigentes;
        _contabilizar = contabilizar;
    }

    public async Task<RespuestaAplicacion<IReadOnlyList<OfertaAhorro>>> ListarOfertasParaServicio(CancellationToken ct)
    {
        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Desde<IReadOnlyList<OfertaAhorro>>(actor.Error);
        }

        try
        {
            await using var tx = await _unidad.Iniciar(ct).ConfigureAwait(false);
            var permiso = await AutorizarActorEnTransaccionAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                return RespuestaAplicacion.Desde<IReadOnlyList<OfertaAhorro>>(permiso.Error);
            }

            var fecha = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fecha is null)
            {
                return RespuestaAplicacion.Fallo<IReadOnlyList<OfertaAhorro>>("E-OP-FECHA-NO-ABIERTA",
                    "Abra una fecha operativa para consultar las ofertas de ahorro.");
            }

            var ofertas = await _cuentas.ListarOfertas(tx, fecha.Value, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return RespuestaAplicacion.Exito(ofertas);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return RespuestaAplicacion.Desde<IReadOnlyList<OfertaAhorro>>(_traductor.Traducir(error));
        }
    }

    /// <summary>Ejecuta la apertura de cuenta devolviendo <see cref="RespuestaAplicacion{T}"/> libre de tipos de dominio.</summary>
    public Task<RespuestaAplicacion<CuentaAhorroAbiertaDto>> AbrirCuentaParaServicio(
        AbrirCuentaDeAhorroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<CuentaAhorroAbiertaDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico));
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<CuentaAhorroAbiertaDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio."));
        }

        var huellaSolicitud = CalcularHuellaSolicitud(comando);
        var estrategia = new EstrategiaAbrirCuenta(this, comando, actor.Valor, huellaSolicitud);
        return _ejecutor.EjecutarParaServicio(estrategia, ct);
    }

    /// <summary>Ejecuta la apertura de cuenta devolviendo <see cref="Resultado{T}"/>.</summary>
    public async Task<Resultado<CuentaAhorroAbiertaDto>> AbrirCuenta(
        AbrirCuentaDeAhorroComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await AbrirCuentaParaServicio(comando, ct).ConfigureAwait(false);
        if (respuesta.Exito)
        {
            return respuesta.Datos!;
        }

        return respuesta.Error.EsTecnico
            ? Error.Tecnico(respuesta.Error.Codigo, respuesta.Error.Mensaje)
            : Error.Funcional(respuesta.Error.Codigo, respuesta.Error.Mensaje);
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para abrir cuentas de ahorro.")
            : actorId;

    private async Task<Resultado> AutorizarActorEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para abrir cuentas de ahorro.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolSecretario, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoAbrirCuentaDeAhorro, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Secretario vigente con el permiso d3.abrir_cuenta_de_ahorro puede abrir cuentas de ahorro.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<CuentaAhorroAbiertaDto>>> EjecutarAperturaEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        AbrirCuentaDeAhorroComando comando,
        string huellaSolicitud,
        CancellationToken ct)
    {
        if (comando.SocioId == Guid.Empty)
        {
            return Error.Funcional("E-PER-SOCIO-REQUERIDO", "El identificador del socio es obligatorio.");
        }

        if (comando.DepositoInicialCentavos is { } depRaw && (depRaw < 0 || depRaw > CuentaAhorro.MontoMaximoCentavos))
        {
            return Error.Funcional(
                "E-AHO-MONTO-INVALIDO",
                "El monto del depósito inicial no puede ser negativo ni superar el máximo permitido.");
        }

        if (comando.TurnoId is { } turnoRaw && turnoRaw == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-TURNO-REQUERIDO",
                "El identificador del turno de caja no puede ser vacío.");
        }

        var socio = await _socios.ObtenerPorId(tx, comando.SocioId, ct).ConfigureAwait(false);
        if (socio is null)
        {
            return Error.Funcional("E-PER-SOCIO-NO-ENCONTRADO", "El socio indicado no existe en el registro institucional.");
        }

        if (socio.Estado != EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ACTIVO",
                "Solo un socio en estado ACTIVO puede abrir una cuenta de ahorro.");
        }

        // Flujo 2a: una cuenta por socio; si ya tiene cuenta, el sistema la muestra y termina.
        var cuentaExistente = await _cuentas.ObtenerPorSocioId(tx, socio.SocioId, ct).ConfigureAwait(false);
        if (cuentaExistente is not null)
        {
            if (comando.ProductoId is { } solicitado && cuentaExistente.ProductoId != solicitado)
            {
                return Error.Funcional("E-AHO-CONTRATO-DISTINTO",
                    "La cuenta existente pertenece a otro producto. Verifique el contrato del socio.");
            }

            var dtoExistente = new CuentaAhorroAbiertaDto(
                MapearCuenta(cuentaExistente),
                YaExistia: true,
                DepositoInicial: null,
                huellaSolicitud);
            return new SalidaComando<CuentaAhorroAbiertaDto>(cuentaExistente.CuentaAhorroId.ToString("D"), dtoExistente);
        }

        var fechaOperativa = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                "E-OP-FECHA-NO-ABIERTA",
                "No existe una fecha operativa abierta para abrir cuentas de ahorro.");
        }

        var productoCtx = await _cuentas
            .ObtenerOfertaAhorro(tx, comando.ProductoId, fechaOperativa.Value, ct)
            .ConfigureAwait(false);
        if (productoCtx is null)
        {
            return Error.Funcional(
                "E-AHO-PRODUCTO-NO-VIGENTE",
                "Seleccione un producto de ahorro activo con condiciones vigentes para abrir la cuenta.");
        }

        if (comando.VersionEsperadaId is { } version && version != productoCtx.Condiciones.VersionProductoId)
        {
            return Error.Funcional("E-AHO-VERSION-OBSOLETA",
                "Las condiciones han cambiado. Consulte la oferta vigente antes de confirmar la apertura.");
        }

        var montoMinimoRes = await ResolverMontoMinimoAperturaAsync(
            productoCtx.Producto.MontoMinimoApertura,
            fechaOperativa.Value,
            ct).ConfigureAwait(false);
        if (montoMinimoRes.EsFallo)
        {
            return montoMinimoRes.Error;
        }

        Dinero? depositoInicial = comando.DepositoInicialCentavos is > 0
            ? Dinero.DeCentavos(comando.DepositoInicialCentavos.Value)
            : null;

        var correlativo = await _cuentas.CalcularSiguienteCorrelativo(tx, ct).ConfigureAwait(false);
        var numeroCuentaRes = CuentaAhorro.FormatearNumeroCuenta(correlativo);
        if (numeroCuentaRes.EsFallo)
        {
            return numeroCuentaRes.Error;
        }

        var cuentaRes = CuentaAhorro.Abrir(
            Guid.CreateVersion7(),
            socio,
            productoCtx.Producto,
            productoCtx.Condiciones,
            numeroCuentaRes.Valor,
            fechaOperativa.Value,
            depositoInicialPrevisto: depositoInicial,
            montoMinimoAperturaEfectivo: montoMinimoRes.Valor);
        if (cuentaRes.EsFallo)
        {
            return cuentaRes.Error;
        }

        var cuenta = cuentaRes.Valor;
        DepositoInicialDto? depositoDto = null;

        if (depositoInicial is { } montoDeposito)
        {
            var depRes = await ProcesarDepositoInicialEnTransaccionAsync(
                tx,
                socio,
                cuenta,
                productoCtx.Condiciones.VersionProductoId,
                montoDeposito,
                comando.TurnoId,
                comando.DocumentoSoporte,
                fechaOperativa.Value,
                ct).ConfigureAwait(false);
            if (depRes.EsFallo)
            {
                return depRes.Error;
            }

            depositoDto = depRes.Valor;
        }
        else
        {
            await _cuentas.Insertar(tx, cuenta, ct).ConfigureAwait(false);
        }

        var dto = new CuentaAhorroAbiertaDto(
            MapearCuenta(cuenta),
            YaExistia: false,
            depositoDto,
            huellaSolicitud);

        return new SalidaComando<CuentaAhorroAbiertaDto>(cuenta.CuentaAhorroId.ToString("D"), dto);
    }

    private async Task<Resultado<Dinero>> ResolverMontoMinimoAperturaAsync(
        Dinero montoProducto,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var parametro = await _parametrosVigentes
            .ObtenerVigente(CodigoMontoMinimoApertura, fechaOperativa, ct)
            .ConfigureAwait(false);
        if (parametro is null)
        {
            return montoProducto;
        }

        if (!string.Equals(parametro.Unidad, UnidadUsdCentavos, StringComparison.Ordinal) || parametro.Valor < 0)
        {
            return Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"El parámetro normativo {CodigoMontoMinimoApertura} registra una unidad o valor incompatible ({parametro.Unidad}).");
        }

        var efectivoCentavos = Math.Max(montoProducto.Centavos, parametro.Valor);
        return Dinero.DeCentavos(efectivoCentavos);
    }

    private async Task<Resultado<DepositoInicialDto>> ProcesarDepositoInicialEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Socio socio,
        CuentaAhorro cuenta,
        Guid versionProductoId,
        Dinero montoDeposito,
        Guid? turnoIdSolicitado,
        string? documentoSoporte,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        if (turnoIdSolicitado is not { } turnoId || turnoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-TURNO-REQUERIDO",
                "Para registrar el depósito inicial debe indicar un turno de caja ABIERTO.");
        }

        var turno = await _cuentas.ObtenerTurnoAbierto(tx, turnoId, ct).ConfigureAwait(false);
        if (turno is null)
        {
            return Error.Funcional(
                "E-TES-TURNO-NO-ABIERTO",
                "El turno de caja indicado no existe o no se encuentra ABIERTO para registrar el depósito inicial.");
        }

        if (turno.Fecha != fechaOperativa)
        {
            return Error.Funcional(
                "E-TES-TURNO-FECHA",
                "El turno de caja abierto no corresponde a la fecha operativa vigente.");
        }

        var tipoDepositoId = await _cuentas.ObtenerTipoTransaccionDepositoAhorroId(tx, ct).ConfigureAwait(false);
        if (tipoDepositoId is null)
        {
            return Error.Tecnico(
                "E-TES-TIPO-NO-CONFIGURADO",
                "No existe el tipo de transacción DEP_AHO configurado en tes_tipo_transaccion.");
        }

        var limitesRes = await VerificarLimitesDepositoInicialAsync(
            tx,
            socio.PersonaId,
            montoDeposito,
            fechaOperativa,
            ct).ConfigureAwait(false);
        if (limitesRes.EsFallo)
        {
            return limitesRes.Error;
        }

        var glosa = $"Depósito inicial por apertura de cuenta {cuenta.NumeroCuenta}";
        var solicitudContab = new SolicitudContabilizacion(
            tipoDepositoId.Value,
            montoDeposito,
            glosa,
            TurnoId: turno.TurnoId,
            SocioId: socio.SocioId,
            DocumentoSoporte: string.IsNullOrWhiteSpace(documentoSoporte) ? null : documentoSoporte.Trim(),
            FechaContable: fechaOperativa);

        var contabRes = await _contabilizar
            .EjecutarEnTransaccion(tx, solicitudContab, ct)
            .ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;
        var movRes = cuenta.Depositar(
            Guid.CreateVersion7(),
            contab.TransaccionId,
            versionProductoId,
            montoDeposito,
            fechaOperativa);
        if (movRes.EsFallo)
        {
            return movRes.Error;
        }

        await _cuentas.Insertar(tx, cuenta, ct).ConfigureAwait(false);
        await _cuentas.IncrementarSaldoSistemaTurno(tx, turno.TurnoId, montoDeposito, ct).ConfigureAwait(false);

        return new DepositoInicialDto(
            movRes.Valor.MovimientoId,
            contab.TransaccionId,
            contab.Comprobante,
            contab.AsientoId,
            contab.NumeroAsiento,
            montoDeposito.Centavos,
            limitesRes.Valor);
    }

    private async Task<Resultado<bool>> VerificarLimitesDepositoInicialAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid personaId,
        Dinero montoDeposito,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var diasVentanaRes = await _parametrosVigentes.DiasAcumuladoUmbral(fechaOperativa, ct).ConfigureAwait(false);
        if (diasVentanaRes.EsFallo)
        {
            return diasVentanaRes.Error;
        }

        var efectivoMaxRes = await _parametrosVigentes.EfectivoMaximo(fechaOperativa, ct).ConfigureAwait(false);
        if (efectivoMaxRes.EsFallo)
        {
            return efectivoMaxRes.Error;
        }

        var umbralLicitudRes = await _parametrosVigentes.UmbralLicitud(fechaOperativa, ct).ConfigureAwait(false);
        if (umbralLicitudRes.EsFallo)
        {
            return umbralLicitudRes.Error;
        }

        var diasVentana = diasVentanaRes.Valor is > 0 ? diasVentanaRes.Valor.Value : 30;
        var (acumuladoVentana, acumuladoMes) = await _cuentas
            .ObtenerAcumuladosEfectivoPersona(tx, personaId, fechaOperativa, diasVentana, ct)
            .ConfigureAwait(false);

        if (efectivoMaxRes.Valor is { } efectivoMax
            && checked(acumuladoVentana.Centavos + montoDeposito.Centavos) >= efectivoMax.Centavos)
        {
            return Error.Funcional(
                "E-PLA-EFECTIVO-MAXIMO",
                $"El depósito en efectivo alcanza o supera el límite máximo permitido (USD {efectivoMax}).");
        }

        var requiereLicitud = umbralLicitudRes.Valor is { } umbralLicitud
            && checked(acumuladoMes.Centavos + montoDeposito.Centavos) >= umbralLicitud.Centavos;

        var pctAhoRes = await _parametrosVigentes.PctMaxAhorroSocio(fechaOperativa, ct).ConfigureAwait(false);
        if (pctAhoRes.EsFallo)
        {
            return pctAhoRes.Error;
        }

        if (pctAhoRes.Valor is { } pctMax)
        {
            var regimenArranqueRes = await _parametrosVigentes.Lim5RegimenArranque(fechaOperativa, ct).ConfigureAwait(false);
            if (regimenArranqueRes.EsFallo)
            {
                return regimenArranqueRes.Error;
            }

            var minSociosRes = await _parametrosVigentes.Lim5MinSociosConSaldo(fechaOperativa, ct).ConfigureAwait(false);
            if (minSociosRes.EsFallo)
            {
                return minSociosRes.Error;
            }

            var minTotalRes = await _parametrosVigentes.Lim5MinTotalDepositos(fechaOperativa, ct).ConfigureAwait(false);
            if (minTotalRes.EsFallo)
            {
                return minTotalRes.Error;
            }

            var captaciones = await _cuentas.ObtenerContextoCaptaciones(tx, ct).ConfigureAwait(false);
            var sociosProyectados = captaciones.SociosConSaldo + 1;
            var totalProyectadoCentavos = checked(captaciones.TotalDepositos.Centavos + montoDeposito.Centavos);

            var enRegimenArranque = regimenArranqueRes.Valor == true
                && ((minSociosRes.Valor is { } minSocios && sociosProyectados < minSocios)
                    || (minTotalRes.Valor is { } minTotal && totalProyectadoCentavos < minTotal.Centavos));

            if (!enRegimenArranque && totalProyectadoCentavos > 0)
            {
                var limitePermitido = Dinero.DeCentavos(totalProyectadoCentavos).AplicarTasa(pctMax);
                if (montoDeposito > limitePermitido)
                {
                    return Error.Funcional(
                        "E-LIM-PCT-AHO-SOCIO",
                        $"El depósito inicial supera el porcentaje máximo de ahorro por socio vigente (máximo permitido: USD {limitePermitido}).");
                }
            }
        }

        return requiereLicitud;
    }

    private static CuentaAhorroDto MapearCuenta(CuentaAhorro cuenta) =>
        new(
            cuenta.CuentaAhorroId,
            cuenta.SocioId,
            cuenta.NumeroCuenta,
            cuenta.TipoCuenta,
            cuenta.TipoDeposito,
            cuenta.FechaApertura,
            cuenta.SaldoContable.Centavos,
            cuenta.SaldoBloqueado.Centavos,
            cuenta.SaldoDisponible.Centavos,
            cuenta.EstadoComoTexto(),
            cuenta.ProductoId);

    private static string CalcularHuellaSolicitud(AbrirCuentaDeAhorroComando comando)
    {
        var carga = new
        {
            comando.SocioId,
            comando.DepositoInicialCentavos,
            comando.TurnoId,
            DocumentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte)
                ? null
                : comando.DocumentoSoporte.Trim(),
        };

        var json = comando.ProductoId is null && comando.VersionEsperadaId is null
            ? JsonSerializer.Serialize(carga)
            : JsonSerializer.Serialize(new { comando.ProductoId, comando.VersionEsperadaId, Solicitud = carga });
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private sealed class EstrategiaAbrirCuenta(
        ServicioAbrirCuentaDeAhorro propietario,
        AbrirCuentaDeAhorroComando comando,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<CuentaAhorroAbiertaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionAbrirCuenta;

        public string EntidadTabla => TablaCuentaAhorro;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<CuentaAhorroAbiertaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarAperturaEnTransaccionAsync(transaccion, comando, huellaSolicitud, ct);

        public Resultado<CuentaAhorroAbiertaDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<CuentaAhorroAbiertaDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de apertura de cuenta distinta.");
        }
    }
}
