using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TesoreriaEInversiones;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.TesoreriaEInversiones;

namespace SICAFIN.Aplicacion.D9;

/// <summary>Comando idempotente para registrar o actualizar una entidad financiera (<c>SCRUM-98 CA-2/CA-3</c>).</summary>
public sealed record RegistrarOActualizarEntidadSfnComando(
    Guid ComandoId,
    Guid PersonaId,
    string Tipo,
    string CodigoEntidad,
    Guid? EntidadSfnId = null);

/// <summary>Proyección libre de dominio de la entidad financiera registrada o actualizada.</summary>
public sealed record EntidadSfnDto(
    Guid EntidadSfnId,
    Guid PersonaId,
    string Tipo,
    string CodigoEntidad,
    bool FueActualizada,
    string Huella);

/// <summary>Comando idempotente para registrar una cuenta bancaria institucional (<c>SCRUM-98 CA-2</c>).</summary>
public sealed record RegistrarCuentaInstitucionalComando(
    Guid ComandoId,
    Guid? EntidadSfnId,
    Guid? PersonaEntidadId,
    string? TipoEntidad,
    string? CodigoEntidad,
    string Numero,
    string TipoCuenta,
    string FirmasAutorizadas,
    Guid CuentaContableId);

/// <summary>Proyección libre de dominio de la cuenta institucional registrada.</summary>
public sealed record CuentaInstitucionalDto(
    Guid CuentaInstId,
    Guid EntidadSfnId,
    string Numero,
    string Tipo,
    string FirmasAutorizadas,
    Guid CuentaContableId,
    bool EntidadRegistradaEnOperacion,
    string Huella);

/// <summary>Elemento de entrada para un movimiento del extracto bancario (<c>SCRUM-98 CA-1</c>).</summary>
public sealed record MovimientoBancarioEntradaComando(
    string Tipo,
    DateOnly Fecha,
    long ValorCentavos,
    string? Referencia = null,
    Guid? TransaccionId = null);

/// <summary>Comando idempotente para registrar movimientos del estado de cuenta bancario (<c>SCRUM-98 CA-1/CA-2</c>).</summary>
public sealed record RegistrarMovimientosBancariosComando(
    Guid ComandoId,
    Guid? CuentaInstId,
    IReadOnlyList<MovimientoBancarioEntradaComando> Movimientos,
    Guid? EntidadSfnId = null,
    Guid? PersonaEntidadId = null,
    string? TipoEntidad = null,
    string? CodigoEntidad = null,
    string? NumeroCuenta = null,
    string? TipoCuenta = null,
    string? FirmasAutorizadas = null,
    Guid? CuentaContableId = null);

/// <summary>Proyección libre de dominio de un movimiento bancario registrado.</summary>
public sealed record MovimientoBancarioDto(
    Guid MovBancoId,
    string Tipo,
    Guid CuentaInstId,
    Guid? TransaccionId,
    DateOnly Fecha,
    long ValorCentavos,
    string? Referencia);

/// <summary>Proyección libre de dominio del lote de movimientos bancarios registrados.</summary>
public sealed record MovimientosBancariosRegistradosDto(
    Guid CuentaInstId,
    Guid EntidadSfnId,
    bool CuentaRegistradaEnOperacion,
    bool EntidadRegistradaEnOperacion,
    IReadOnlyList<MovimientoBancarioDto> Movimientos,
    string Huella);

/// <summary>Comando idempotente para conciliar mensualmente una cuenta bancaria institucional (<c>SCRUM-98 CA-1</c>).</summary>
public sealed record ConciliarCuentaBancariaComando(
    Guid ComandoId,
    Guid CuentaInstId,
    string Periodo,
    long SaldoEstadoCuentaCentavos);

/// <summary>Proyección libre de dominio de una partida conciliatoria detectada en el período.</summary>
public sealed record PartidaConciliatoriaDto(
    Guid? MovBancoId,
    Guid? TransaccionId,
    Guid? AsientoId,
    string Tipo,
    DateOnly Fecha,
    long ValorCentavos,
    string? Referencia,
    string Categoria,
    string Descripcion);

/// <summary>Proyección libre de dominio de la conciliación bancaria mensual (<c>SCRUM-98 CA-1</c>).</summary>
public sealed record ConciliacionBancariaDto(
    Guid ConciliacionId,
    Guid CuentaInstId,
    string Periodo,
    long SaldoEstadoCuentaCentavos,
    long SaldoLibrosCentavos,
    long DiferenciaCentavos,
    Guid ElaboradoPor,
    Guid? RevisadoPor,
    bool EstaCuadrada,
    IReadOnlyList<PartidaConciliatoriaDto> Partidas,
    string Huella);

/// <summary>
/// Caso de uso <c>CU-D9.1 Conciliar cuenta bancaria</c> (<c>SD-D9.1</c>, <c>SCRUM-98</c>):
/// registra o actualiza entidades del SFN, registra cuentas institucionales, incorpora movimientos
/// del extracto bancario y concilia el período mensual contrastando el saldo bancario contra libros
/// y mostrando las partidas conciliatorias.
/// </summary>
public sealed class ServicioConciliarCuentaBancaria(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IEntidadSfnRepositorio entidadesSfn,
    ICuentaInstitucionalRepositorio cuentasInstitucionales,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores)
{
    private readonly IEntidadSfnRepositorio _entidadesSfn =
        entidadesSfn ?? throw new ArgumentNullException(nameof(entidadesSfn));

    private readonly ICuentaInstitucionalRepositorio _cuentasInstitucionales =
        cuentasInstitucionales ?? throw new ArgumentNullException(nameof(cuentasInstitucionales));

    public const string RolContador = "CONTADOR";
    public const string PermisoConciliarCuentaBancaria = "d9.conciliar_cuenta_bancaria";

    public const string OperacionRegistrarEntidad = "D9.RegistrarOActualizarEntidadSfn";
    public const string OperacionRegistrarCuenta = "D9.RegistrarCuentaInstitucional";
    public const string OperacionRegistrarMovimientos = "D9.RegistrarMovimientosBancarios";
    public const string OperacionConciliar = "D9.ConciliarCuentaBancaria";

    public const string CodigoErrorSesion = "E-SEG-SESION";
    public const string CodigoErrorPermiso = "E-SEG-PERMISO";
    public const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    public const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    public const string CodigoErrorPersonaNoEncontrada = "E-TES-PERSONA-NO-ENCONTRADA";
    public const string CodigoErrorEntidadNoEncontrada = "E-TES-ENTIDAD-NO-ENCONTRADA";
    public const string CodigoErrorCuentaContableNoEncontrada = "E-TES-CUENTA-CONTABLE-NO-ENCONTRADA";
    public const string CodigoErrorCuentaNoEncontrada = "E-TES-CUENTA-NO-ENCONTRADA";
    public const string CodigoErrorTransaccionNoEncontrada = "E-TES-TRANSACCION-NO-ENCONTRADA";
    public const string CodigoErrorConciliacionNoEncontrada = "E-TES-CONCILIACION-NO-ENCONTRADA";

    private const string TablaEntidadSfn = "tes_entidad_sfn";
    private const string TablaCuentaInstitucional = "tes_cuenta_institucional";
    private const string TablaMovimientoBancario = "tes_movimiento_bancario";
    private const string TablaConciliacionBancaria = "tes_conciliacion_bancaria";

    /// <summary>Registra una entidad financiera nueva o actualiza su tipo y código (<c>CA-2</c>, <c>CA-3</c>).</summary>
    public Task<RespuestaAplicacion<EntidadSfnDto>> RegistrarOActualizarEntidadSfn(
        RegistrarOActualizarEntidadSfnComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<EntidadSfnDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.PersonaId,
            Tipo = comando.Tipo?.Trim().ToUpperInvariant(),
            Codigo = comando.CodigoEntidad?.Trim(),
            comando.EntidadSfnId,
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarEntidadSfn(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Registra una cuenta institucional y, si hace falta, su entidad financiera (<c>CA-2</c>).</summary>
    public Task<RespuestaAplicacion<CuentaInstitucionalDto>> RegistrarCuentaInstitucional(
        RegistrarCuentaInstitucionalComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<CuentaInstitucionalDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.EntidadSfnId,
            comando.PersonaEntidadId,
            TipoEntidad = comando.TipoEntidad?.Trim().ToUpperInvariant(),
            CodigoEntidad = comando.CodigoEntidad?.Trim(),
            Numero = comando.Numero?.Trim(),
            TipoCuenta = comando.TipoCuenta?.Trim().ToUpperInvariant(),
            Firmas = comando.FirmasAutorizadas?.Trim(),
            comando.CuentaContableId,
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarCuentaInstitucional(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Registra los movimientos del extracto bancario, registrando banco/cuenta si aún no existen (<c>CA-1</c>, <c>CA-2</c>).</summary>
    public Task<RespuestaAplicacion<MovimientosBancariosRegistradosDto>> RegistrarMovimientos(
        RegistrarMovimientosBancariosComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<MovimientosBancariosRegistradosDto>(actor.Error));
        }

        if (comando.Movimientos is null || comando.Movimientos.Count == 0)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<MovimientosBancariosRegistradosDto>(
                MovimientoBancario.CodigoErrorDatos,
                "Debe incluir al menos un movimiento del estado de cuenta bancario."));
        }

        var huella = CalcularHuella(new
        {
            comando.CuentaInstId,
            comando.EntidadSfnId,
            comando.PersonaEntidadId,
            TipoEntidad = comando.TipoEntidad?.Trim().ToUpperInvariant(),
            CodigoEntidad = comando.CodigoEntidad?.Trim(),
            NumeroCuenta = comando.NumeroCuenta?.Trim(),
            TipoCuenta = comando.TipoCuenta?.Trim().ToUpperInvariant(),
            Firmas = comando.FirmasAutorizadas?.Trim(),
            comando.CuentaContableId,
            Movimientos = comando.Movimientos.Select(static m => new
            {
                Tipo = m.Tipo?.Trim().ToUpperInvariant(),
                m.Fecha,
                m.ValorCentavos,
                Referencia = string.IsNullOrWhiteSpace(m.Referencia) ? null : m.Referencia.Trim(),
                m.TransaccionId,
            }),
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarMovimientos(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Concilia el mes de una cuenta bancaria contra libros y devuelve sus partidas conciliatorias (<c>CA-1</c>).</summary>
    public Task<RespuestaAplicacion<ConciliacionBancariaDto>> Conciliar(
        ConciliarCuentaBancariaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<ConciliacionBancariaDto>(actor.Error));
        }

        if (comando.CuentaInstId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ConciliacionBancariaDto>(
                ConciliacionBancaria.CodigoErrorDatos,
                "La cuenta institucional a conciliar es obligatoria."));
        }

        var huella = CalcularHuella(new
        {
            comando.CuentaInstId,
            Periodo = comando.Periodo?.Trim(),
            comando.SaldoEstadoCuentaCentavos,
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaConciliarCuenta(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Consulta en solo lectura una conciliación bancaria registrada con sus partidas del período.</summary>
    public async Task<RespuestaAplicacion<ConciliacionBancariaDto>> ConsultarConciliacion(
        Guid conciliacionId,
        CancellationToken ct = default)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Desde<ConciliacionBancariaDto>(actor.Error);
        }

        if (conciliacionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<ConciliacionBancariaDto>(
                ConciliacionBancaria.CodigoErrorDatos,
                "El identificador de la conciliación bancaria es obligatorio.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizacion = await AutorizarContadorAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return RespuestaAplicacion.Desde<ConciliacionBancariaDto>(autorizacion.Error);
            }

            var conciliacion = await _cuentasInstitucionales
                .ObtenerConciliacionPorId(tx, conciliacionId, ct)
                .ConfigureAwait(false);
            if (conciliacion is null)
            {
                return RespuestaAplicacion.Fallo<ConciliacionBancariaDto>(
                    CodigoErrorConciliacionNoEncontrada,
                    "No se encontró la conciliación bancaria solicitada.");
            }

            var cuenta = await _cuentasInstitucionales
                .ObtenerPorId(tx, conciliacion.CuentaInstId, ct)
                .ConfigureAwait(false);
            if (cuenta is null)
            {
                return RespuestaAplicacion.Fallo<ConciliacionBancariaDto>(
                    CodigoErrorCuentaNoEncontrada,
                    "No se encontró la cuenta institucional asociada a la conciliación.");
            }

            var periodoRes = ConciliacionBancaria.ValidarPeriodo(conciliacion.Periodo);
            if (periodoRes.EsFallo)
            {
                return RespuestaAplicacion.Desde<ConciliacionBancariaDto>(periodoRes.Error);
            }

            var movimientosBanco = await _cuentasInstitucionales
                .ListarMovimientosPorPeriodo(tx, cuenta.CuentaInstId, periodoRes.Valor.Desde, periodoRes.Valor.Hasta, ct)
                .ConfigureAwait(false);
            var movimientosLibros = await _cuentasInstitucionales
                .ListarMovimientosContablesPeriodo(tx, cuenta.CuentaContableId, periodoRes.Valor.Desde, periodoRes.Valor.Hasta, ct)
                .ConfigureAwait(false);

            var partidas = CuentaInstitucional.CalcularPartidasConciliatorias(movimientosBanco, movimientosLibros);
            var reconstruida = ConciliacionBancaria.Reconstruir(
                conciliacion.ConciliacionId,
                conciliacion.CuentaInstId,
                conciliacion.Periodo,
                conciliacion.SaldoEstadoCuenta,
                conciliacion.SaldoLibros,
                conciliacion.Diferencia,
                conciliacion.ElaboradoPor,
                conciliacion.RevisadoPor,
                partidas);

            return RespuestaAplicacion.Exito(ProyectarConciliacion(reconstruida, string.Empty));
        }
        catch (DbException ex)
        {
            var error = traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<ConciliacionBancariaDto>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    private Resultado<Guid> ValidarSesion()
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { Version: 7 } actorId)
        {
            return Error.Funcional(CodigoErrorSesion, "Se requiere una sesión de usuario autenticada.");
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

        if (comandoId.Version != 7)
        {
            return Error.Funcional(CodigoErrorComandoId, "El identificador del comando debe ser un UUID versión 7.");
        }

        return actor.Valor;
    }

    private async Task<Resultado> AutorizarContadorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolContador, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoConciliarCuentaBancaria, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorPermiso,
                "Se requieren el rol Contador y el permiso d9.conciliar_cuenta_bancaria para operar tesorería institucional.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<(EntidadSfn Entidad, bool RegistradaEnOperacion)>> ResolverORegistrarEntidadAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? entidadSfnId,
        Guid? personaEntidadId,
        string? tipoEntidad,
        string? codigoEntidad,
        CancellationToken ct)
    {
        if (entidadSfnId.HasValue)
        {
            var existente = await entidadesSfn.ObtenerPorId(tx, entidadSfnId.Value, ct).ConfigureAwait(false);
            return existente is null
                ? Error.Funcional(CodigoErrorEntidadNoEncontrada, "No se encontró la entidad financiera indicada.")
                : (existente, false);
        }

        if (!personaEntidadId.HasValue || personaEntidadId.Value == Guid.Empty)
        {
            return Error.Funcional(
                EntidadSfn.CodigoErrorDatos,
                "Debe indicar una entidad financiera registrada o los datos de la persona jurídica del banco.");
        }

        if (!await entidadesSfn.ExistePersona(tx, personaEntidadId.Value, ct).ConfigureAwait(false))
        {
            return Error.Funcional(CodigoErrorPersonaNoEncontrada, "La persona jurídica de la entidad financiera no existe.");
        }

        var porPersona = await entidadesSfn.ObtenerPorPersona(tx, personaEntidadId.Value, ct).ConfigureAwait(false);
        if (porPersona is not null)
        {
            return (porPersona, false);
        }

        var creadaRes = EntidadSfn.Crear(
            personaEntidadId.Value,
            tipoEntidad ?? string.Empty,
            codigoEntidad ?? string.Empty);
        if (creadaRes.EsFallo)
        {
            return creadaRes.Error;
        }

        await entidadesSfn.Insertar(tx, creadaRes.Valor, ct).ConfigureAwait(false);
        return (creadaRes.Valor, true);
    }

    private async Task<Resultado<(CuentaInstitucional Cuenta, bool CuentaRegistrada, bool EntidadRegistrada)>> ResolverORegistrarCuentaAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? cuentaInstId,
        Guid? entidadSfnId,
        Guid? personaEntidadId,
        string? tipoEntidad,
        string? codigoEntidad,
        string? numeroCuenta,
        string? tipoCuenta,
        string? firmasAutorizadas,
        Guid? cuentaContableId,
        CancellationToken ct)
    {
        if (cuentaInstId.HasValue)
        {
            var existente = await cuentasInstitucionales.ObtenerPorId(tx, cuentaInstId.Value, ct).ConfigureAwait(false);
            return existente is null
                ? Error.Funcional(CodigoErrorCuentaNoEncontrada, "No se encontró la cuenta institucional indicada.")
                : (existente, false, false);
        }

        var entidadRes = await ResolverORegistrarEntidadAsync(
            tx,
            entidadSfnId,
            personaEntidadId,
            tipoEntidad,
            codigoEntidad,
            ct).ConfigureAwait(false);
        if (entidadRes.EsFallo)
        {
            return entidadRes.Error;
        }

        var numeroLimpio = numeroCuenta?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(numeroLimpio))
        {
            var cuentaExistente = await cuentasInstitucionales
                .ObtenerPorEntidadYNumero(tx, entidadRes.Valor.Entidad.EntidadSfnId, numeroLimpio, ct)
                .ConfigureAwait(false);
            if (cuentaExistente is not null)
            {
                return (cuentaExistente, false, entidadRes.Valor.RegistradaEnOperacion);
            }
        }

        if (!cuentaContableId.HasValue || cuentaContableId.Value == Guid.Empty)
        {
            return Error.Funcional(
                CuentaInstitucional.CodigoErrorDatos,
                "La cuenta contable de mayor es obligatoria para registrar una cuenta institucional nueva.");
        }

        if (!await cuentasInstitucionales.ExisteCuentaContableMovimiento(tx, cuentaContableId.Value, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                CodigoErrorCuentaContableNoEncontrada,
                "La cuenta contable indicada no existe o no admite movimientos.");
        }

        var cuentaRes = CuentaInstitucional.Crear(
            entidadRes.Valor.Entidad.EntidadSfnId,
            numeroLimpio,
            string.IsNullOrWhiteSpace(tipoCuenta) ? CuentaInstitucional.TipoAhorros : tipoCuenta,
            firmasAutorizadas ?? string.Empty,
            cuentaContableId.Value);
        if (cuentaRes.EsFallo)
        {
            return cuentaRes.Error;
        }

        await cuentasInstitucionales.Insertar(tx, cuentaRes.Valor, ct).ConfigureAwait(false);
        return (cuentaRes.Valor, true, entidadRes.Valor.RegistradaEnOperacion);
    }

    private static ConciliacionBancariaDto ProyectarConciliacion(ConciliacionBancaria conciliacion, string huella) =>
        new(
            conciliacion.ConciliacionId,
            conciliacion.CuentaInstId,
            conciliacion.Periodo,
            conciliacion.SaldoEstadoCuenta.Centavos,
            conciliacion.SaldoLibros.Centavos,
            conciliacion.Diferencia.Centavos,
            conciliacion.ElaboradoPor,
            conciliacion.RevisadoPor,
            conciliacion.EstaCuadrada,
            conciliacion.Partidas
                .Select(static p => new PartidaConciliatoriaDto(
                    p.MovBancoId,
                    p.TransaccionId,
                    p.AsientoId,
                    p.Tipo,
                    p.Fecha,
                    p.Valor.Centavos,
                    p.Referencia,
                    p.Categoria,
                    p.Descripcion))
                .ToArray(),
            huella);

    private static string CalcularHuella<T>(T carga)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(carga);
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private static Resultado<T> ValidarHuellaIdempotencia<T>(
        ComandoProcesado existente,
        string huellaEsperada,
        Func<T, string> obtenerHuella)
    {
        var dto = existente.Como<T>();
        return string.Equals(obtenerHuella(dto), huellaEsperada, StringComparison.Ordinal)
            ? dto
            : Error.Funcional(
                CodigoErrorIdempotenciaConflicto,
                "El identificador del comando ya fue procesado con parámetros distintos.");
    }

    private sealed class EstrategiaRegistrarEntidadSfn(
        ServicioConciliarCuentaBancaria servicio,
        RegistrarOActualizarEntidadSfnComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<EntidadSfnDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarEntidad;

        public string EntidadTabla => TablaEntidadSfn;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<EntidadSfnDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<EntidadSfnDto>(existente, huella, static d => d.Huella);

        public async Task<Resultado<SalidaComando<EntidadSfnDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (comando.PersonaId == Guid.Empty)
            {
                return Error.Funcional(EntidadSfn.CodigoErrorDatos, "La persona jurídica de la entidad financiera es obligatoria.");
            }

            if (!await servicio._entidadesSfn.ExistePersona(tx, comando.PersonaId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(CodigoErrorPersonaNoEncontrada, "La persona jurídica de la entidad financiera no existe.");
            }

            EntidadSfn? existente = null;
            if (comando.EntidadSfnId.HasValue)
            {
                existente = await servicio._entidadesSfn.ObtenerPorId(tx, comando.EntidadSfnId.Value, ct).ConfigureAwait(false);
                if (existente is null)
                {
                    return Error.Funcional(CodigoErrorEntidadNoEncontrada, "No se encontró la entidad financiera a actualizar.");
                }
            }
            else
            {
                existente = await servicio._entidadesSfn.ObtenerPorPersona(tx, comando.PersonaId, ct).ConfigureAwait(false);
            }

            if (existente is not null)
            {
                var actualizadaRes = existente.Actualizar(comando.Tipo, comando.CodigoEntidad);
                if (actualizadaRes.EsFallo)
                {
                    return actualizadaRes.Error;
                }

                await servicio._entidadesSfn.Actualizar(tx, actualizadaRes.Valor, ct).ConfigureAwait(false);

                var dtoAct = new EntidadSfnDto(
                    actualizadaRes.Valor.EntidadSfnId,
                    actualizadaRes.Valor.PersonaId,
                    actualizadaRes.Valor.Tipo,
                    actualizadaRes.Valor.CodigoEntidad,
                    FueActualizada: true,
                    huella);

                return new SalidaComando<EntidadSfnDto>(actualizadaRes.Valor.EntidadSfnId.ToString("D"), dtoAct);
            }

            var creadaRes = EntidadSfn.Crear(comando.PersonaId, comando.Tipo, comando.CodigoEntidad);
            if (creadaRes.EsFallo)
            {
                return creadaRes.Error;
            }

            await servicio._entidadesSfn.Insertar(tx, creadaRes.Valor, ct).ConfigureAwait(false);

            var dtoNueva = new EntidadSfnDto(
                creadaRes.Valor.EntidadSfnId,
                creadaRes.Valor.PersonaId,
                creadaRes.Valor.Tipo,
                creadaRes.Valor.CodigoEntidad,
                FueActualizada: false,
                huella);

            return new SalidaComando<EntidadSfnDto>(creadaRes.Valor.EntidadSfnId.ToString("D"), dtoNueva);
        }
    }

    private sealed class EstrategiaRegistrarCuentaInstitucional(
        ServicioConciliarCuentaBancaria servicio,
        RegistrarCuentaInstitucionalComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<CuentaInstitucionalDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarCuenta;

        public string EntidadTabla => TablaCuentaInstitucional;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<CuentaInstitucionalDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<CuentaInstitucionalDto>(existente, huella, static d => d.Huella);

        public async Task<Resultado<SalidaComando<CuentaInstitucionalDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var entidadRes = await servicio.ResolverORegistrarEntidadAsync(
                tx,
                comando.EntidadSfnId,
                comando.PersonaEntidadId,
                comando.TipoEntidad,
                comando.CodigoEntidad,
                ct).ConfigureAwait(false);
            if (entidadRes.EsFallo)
            {
                return entidadRes.Error;
            }

            if (comando.CuentaContableId == Guid.Empty)
            {
                return Error.Funcional(
                    CuentaInstitucional.CodigoErrorDatos,
                    "La cuenta contable de mayor asociada es obligatoria.");
            }

            if (!await servicio._cuentasInstitucionales
                .ExisteCuentaContableMovimiento(tx, comando.CuentaContableId, ct)
                .ConfigureAwait(false))
            {
                return Error.Funcional(
                    CodigoErrorCuentaContableNoEncontrada,
                    "La cuenta contable indicada no existe o no admite movimientos.");
            }

            var cuentaRes = CuentaInstitucional.Crear(
                entidadRes.Valor.Entidad.EntidadSfnId,
                comando.Numero,
                comando.TipoCuenta,
                comando.FirmasAutorizadas,
                comando.CuentaContableId);
            if (cuentaRes.EsFallo)
            {
                return cuentaRes.Error;
            }

            await servicio._cuentasInstitucionales.Insertar(tx, cuentaRes.Valor, ct).ConfigureAwait(false);

            var dto = new CuentaInstitucionalDto(
                cuentaRes.Valor.CuentaInstId,
                cuentaRes.Valor.EntidadSfnId,
                cuentaRes.Valor.Numero,
                cuentaRes.Valor.Tipo,
                cuentaRes.Valor.FirmasAutorizadas,
                cuentaRes.Valor.CuentaContableId,
                entidadRes.Valor.RegistradaEnOperacion,
                huella);

            return new SalidaComando<CuentaInstitucionalDto>(cuentaRes.Valor.CuentaInstId.ToString("D"), dto);
        }
    }

    private sealed class EstrategiaRegistrarMovimientos(
        ServicioConciliarCuentaBancaria servicio,
        RegistrarMovimientosBancariosComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<MovimientosBancariosRegistradosDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarMovimientos;

        public string EntidadTabla => TablaMovimientoBancario;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<MovimientosBancariosRegistradosDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<MovimientosBancariosRegistradosDto>(existente, huella, static d => d.Huella);

        public async Task<Resultado<SalidaComando<MovimientosBancariosRegistradosDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var cuentaRes = await servicio.ResolverORegistrarCuentaAsync(
                tx,
                comando.CuentaInstId,
                comando.EntidadSfnId,
                comando.PersonaEntidadId,
                comando.TipoEntidad,
                comando.CodigoEntidad,
                comando.NumeroCuenta,
                comando.TipoCuenta,
                comando.FirmasAutorizadas,
                comando.CuentaContableId,
                ct).ConfigureAwait(false);
            if (cuentaRes.EsFallo)
            {
                return cuentaRes.Error;
            }

            var (cuenta, cuentaRegistrada, entidadRegistrada) = cuentaRes.Valor;
            var registrados = new List<MovimientoBancarioDto>(comando.Movimientos.Count);

            foreach (var entrada in comando.Movimientos)
            {
                if (entrada.TransaccionId.HasValue)
                {
                    if (entrada.TransaccionId.Value == Guid.Empty)
                    {
                        return Error.Funcional(
                            MovimientoBancario.CodigoErrorDatos,
                            "El identificador de la transacción vinculada no es válido.");
                    }

                    if (!await servicio._cuentasInstitucionales
                        .ExisteTransaccionVigente(tx, entrada.TransaccionId.Value, ct)
                        .ConfigureAwait(false))
                    {
                        return Error.Funcional(
                            CodigoErrorTransaccionNoEncontrada,
                            "La transacción vinculada al movimiento bancario no existe o no está vigente.");
                    }
                }

                var movRes = cuenta.RegistrarMovimiento(
                    entrada.Tipo,
                    entrada.Fecha,
                    Dinero.DeCentavos(entrada.ValorCentavos),
                    entrada.Referencia,
                    entrada.TransaccionId);
                if (movRes.EsFallo)
                {
                    return movRes.Error;
                }

                await servicio._cuentasInstitucionales.InsertarMovimiento(tx, movRes.Valor, ct).ConfigureAwait(false);

                registrados.Add(new MovimientoBancarioDto(
                    movRes.Valor.MovBancoId,
                    movRes.Valor.Tipo,
                    movRes.Valor.CuentaInstId,
                    movRes.Valor.TransaccionId,
                    movRes.Valor.Fecha,
                    movRes.Valor.Valor.Centavos,
                    movRes.Valor.Referencia));
            }

            var dto = new MovimientosBancariosRegistradosDto(
                cuenta.CuentaInstId,
                cuenta.EntidadSfnId,
                cuentaRegistrada,
                entidadRegistrada,
                registrados,
                huella);

            return new SalidaComando<MovimientosBancariosRegistradosDto>(cuenta.CuentaInstId.ToString("D"), dto);
        }
    }

    private sealed class EstrategiaConciliarCuenta(
        ServicioConciliarCuentaBancaria servicio,
        ConciliarCuentaBancariaComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<ConciliacionBancariaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionConciliar;

        public string EntidadTabla => TablaConciliacionBancaria;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<ConciliacionBancariaDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<ConciliacionBancariaDto>(existente, huella, static d => d.Huella);

        public async Task<Resultado<SalidaComando<ConciliacionBancariaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var periodoRes = ConciliacionBancaria.ValidarPeriodo(comando.Periodo);
            if (periodoRes.EsFallo)
            {
                return periodoRes.Error;
            }

            var cuenta = await servicio._cuentasInstitucionales
                .ObtenerPorId(tx, comando.CuentaInstId, ct)
                .ConfigureAwait(false);
            if (cuenta is null)
            {
                return Error.Funcional(
                    CodigoErrorCuentaNoEncontrada,
                    "No se encontró la cuenta institucional indicada para conciliar.");
            }

            var (periodoNormalizado, desde, hasta) = periodoRes.Valor;

            var saldoLibros = await servicio._cuentasInstitucionales
                .ObtenerSaldoLibrosAlCorte(tx, cuenta.CuentaContableId, hasta, ct)
                .ConfigureAwait(false);
            var movimientosBanco = await servicio._cuentasInstitucionales
                .ListarMovimientosPorPeriodo(tx, cuenta.CuentaInstId, desde, hasta, ct)
                .ConfigureAwait(false);
            var movimientosLibros = await servicio._cuentasInstitucionales
                .ListarMovimientosContablesPeriodo(tx, cuenta.CuentaContableId, desde, hasta, ct)
                .ConfigureAwait(false);

            var conciliacionRes = cuenta.Conciliar(
                periodoNormalizado,
                Dinero.DeCentavos(comando.SaldoEstadoCuentaCentavos),
                saldoLibros,
                actorId,
                movimientosBanco,
                movimientosLibros);
            if (conciliacionRes.EsFallo)
            {
                return conciliacionRes.Error;
            }

            await servicio._cuentasInstitucionales
                .InsertarConciliacion(tx, conciliacionRes.Valor, ct)
                .ConfigureAwait(false);

            var dto = ProyectarConciliacion(conciliacionRes.Valor, huella);
            return new SalidaComando<ConciliacionBancariaDto>(conciliacionRes.Valor.ConciliacionId.ToString("D"), dto);
        }
    }
}
