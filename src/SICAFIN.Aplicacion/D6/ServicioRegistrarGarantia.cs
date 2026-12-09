using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.CobranzaYGarantias;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Garantias;


namespace SICAFIN.Aplicacion.D6;

/// <summary>Comando idempotente para registrar y vincular una garantía real o autoliquidable (<c>SCRUM-71 CA-1</c>).</summary>
public sealed record RegistrarGarantiaRealComando(
    Guid ComandoId,
    Guid CreditoId,
    string Tipo,
    string NumeroRegistro,
    Guid PersonaPropietariaId,
    string Descripcion,
    long ValorAvaluoCentavos,
    long ValorRealizacionCentavos,
    DateOnly FechaAvaluo,
    string? Perito,
    long ValorCubiertoCentavos,
    Guid? GarantiaExistenteId = null);

/// <summary>Proyección libre de dominio de la garantía real vinculada a un crédito (<c>SCRUM-71 CA-1</c>).</summary>
public sealed record GarantiaRealRegistradaDto(
    Guid CreditoId,
    Guid GarantiaId,
    string Tipo,
    string NumeroRegistro,
    Guid PersonaPropietariaId,
    string Descripcion,
    long ValorAvaluoCentavos,
    long ValorRealizacionCentavos,
    DateOnly FechaAvaluo,
    string? Perito,
    long ValorCubiertoCentavos,
    DateOnly Desde,
    DateOnly? Hasta,
    string HuellaSolicitud);

/// <summary>Comando idempotente para registrar un garante solidario y bloquear su ahorro (<c>SCRUM-71 CA-1</c>).</summary>
public sealed record RegistrarGaranteCreditoComando(
    Guid ComandoId,
    Guid CreditoId,
    Guid SocioGaranteId,
    long PctBloqueoMillonesimas);

/// <summary>Proyección libre de dominio del garante solidario y bloqueo aplicado (<c>SCRUM-71 CA-1</c>).</summary>
public sealed record GaranteCreditoRegistradoDto(
    Guid CreditoId,
    Guid GaranteId,
    Guid SocioGaranteId,
    long PctBloqueoMillonesimas,
    Guid BloqueoId,
    Guid CuentaAhorroId,
    long MontoBloqueadoCentavos,
    long SaldoBloqueadoCuentaCentavos,
    DateOnly Desde,
    string EstadoBloqueo,
    string HuellaSolicitud);

/// <summary>Comando idempotente para actualizar el avalúo vigente de una garantía real (<c>SCRUM-71 CA-2</c>).</summary>
public sealed record RevaluarGarantiaRealComando(
    Guid ComandoId,
    Guid GarantiaId,
    long NuevoValorAvaluoCentavos,
    long NuevoValorRealizacionCentavos,
    DateOnly NuevaFechaAvaluo,
    string? NuevoPerito = null);

/// <summary>Proyección libre de dominio de la garantía real revaluada (<c>SCRUM-71 CA-2</c>).</summary>
public sealed record GarantiaRealRevaluadaDto(
    Guid GarantiaId,
    string Tipo,
    string NumeroRegistro,
    long ValorAvaluoCentavos,
    long ValorRealizacionCentavos,
    DateOnly FechaAvaluo,
    string? Perito,
    string HuellaSolicitud);

/// <summary>Comando idempotente para liberar garantías reales y bloqueos de garantes de un crédito cancelado.</summary>
public sealed record LiberarGarantiasCreditoComando(
    Guid ComandoId,
    Guid CreditoId);

/// <summary>Resumen libre de dominio de las garantías liberadas al cancelar un crédito.</summary>
public sealed record GarantiasCreditoLiberadasDto(
    Guid CreditoId,
    int GarantiasRealesLiberadas,
    int BloqueosGarantesLiberados,
    long MontoBloqueosLiberadosCentavos,
    DateOnly FechaLiberacion,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D6.5 Registrar garantía</c> (<c>SD-D6.5</c>, <c>SCRUM-71</c>):
/// registra garantías reales o autoliquidables con su avalúo y cobertura, vincula garantes
/// personales bloqueando el porcentaje pactado en su cuenta de ahorro, revalúa garantías reales
/// y libera garantías cuando el crédito ha sido cancelado.
/// </summary>
public sealed class ServicioRegistrarGarantia(
    EjecutorComandoIdempotente ejecutor,
    IGarantiaCreditoRepositorio garantias,
    ICreditoRepositorio creditos,
    ICuentaAhorroRepositorio cuentas,
    IBloqueoAhorroRepositorio bloqueos,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesionesUsuario,
    ISesion sesion)
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D6.5</c>.</summary>
    public const string PermisoRegistrarGarantia = "d6.registrar_garantia";

    public const string OperacionRegistrarGarantiaReal = "D6.RegistrarGarantiaReal";
    public const string OperacionRegistrarGarante = "D6.RegistrarGaranteCredito";
    public const string OperacionRevaluarGarantiaReal = "D6.RevaluarGarantiaReal";
    public const string OperacionLiberarGarantias = "D6.LiberarGarantiasCredito";

    private const string RolOficialCredito = "OFICIAL_CREDITO";
    private const string RolAuditor = "AUDITOR";

    private const string TablaCreditoGarantia = "cre_credito_garantia";
    private const string TablaGaranteCredito = "cre_garante_credito";
    private const string TablaGarantiaReal = "cre_garantia_real";
    private const string TablaBloqueoAhorro = "aho_bloqueo_ahorro";

    private readonly EjecutorComandoIdempotente _ejecutor =
        ejecutor ?? throw new ArgumentNullException(nameof(ejecutor));
    private readonly IGarantiaCreditoRepositorio _garantias =
        garantias ?? throw new ArgumentNullException(nameof(garantias));
    private readonly ICreditoRepositorio _creditos =
        creditos ?? throw new ArgumentNullException(nameof(creditos));
    private readonly ICuentaAhorroRepositorio _cuentas =
        cuentas ?? throw new ArgumentNullException(nameof(cuentas));
    private readonly IBloqueoAhorroRepositorio _bloqueos =
        bloqueos ?? throw new ArgumentNullException(nameof(bloqueos));
    private readonly IUsuarioAccesoRepositorio _usuarios =
        usuarios ?? throw new ArgumentNullException(nameof(usuarios));
    private readonly ISesionUsuarioRepositorio _sesionesUsuario =
        sesionesUsuario ?? throw new ArgumentNullException(nameof(sesionesUsuario));
    private readonly ISesion _sesion =
        sesion ?? throw new ArgumentNullException(nameof(sesion));

    /// <summary>Registra o vincula una garantía real/autoliquidable y su cobertura sobre el crédito (<c>CA-1</c>).</summary>
    public Task<RespuestaAplicacion<GarantiaRealRegistradaDto>> RegistrarGarantiaRealParaServicio(
        RegistrarGarantiaRealComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<GarantiaRealRegistradaDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.CreditoId,
            Tipo = comando.Tipo?.Trim().ToUpperInvariant(),
            NumeroRegistro = comando.NumeroRegistro?.Trim(),
            comando.PersonaPropietariaId,
            Descripcion = comando.Descripcion?.Trim(),
            comando.ValorAvaluoCentavos,
            comando.ValorRealizacionCentavos,
            comando.FechaAvaluo,
            Perito = string.IsNullOrWhiteSpace(comando.Perito) ? null : comando.Perito.Trim(),
            comando.ValorCubiertoCentavos,
            comando.GarantiaExistenteId,
        });

        return _ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarGarantiaReal(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Registra un garante solidario y bloquea en su cuenta de ahorro el porcentaje pactado (<c>CA-1</c>).</summary>
    public Task<RespuestaAplicacion<GaranteCreditoRegistradoDto>> RegistrarGaranteParaServicio(
        RegistrarGaranteCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<GaranteCreditoRegistradoDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.CreditoId,
            comando.SocioGaranteId,
            comando.PctBloqueoMillonesimas,
        });

        return _ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarGarante(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Actualiza el avalúo vigente de una garantía real (<c>CA-2</c>).</summary>
    public Task<RespuestaAplicacion<GarantiaRealRevaluadaDto>> RevaluarGarantiaRealParaServicio(
        RevaluarGarantiaRealComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<GarantiaRealRevaluadaDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.GarantiaId,
            comando.NuevoValorAvaluoCentavos,
            comando.NuevoValorRealizacionCentavos,
            comando.NuevaFechaAvaluo,
            NuevoPerito = string.IsNullOrWhiteSpace(comando.NuevoPerito) ? null : comando.NuevoPerito.Trim(),
        });

        return _ejecutor.EjecutarParaServicio(
            new EstrategiaRevaluarGarantiaReal(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Libera las garantías reales vigentes y bloqueos de garantes de un crédito cancelado.</summary>
    public Task<RespuestaAplicacion<GarantiasCreditoLiberadasDto>> LiberarGarantiasPorCancelacionParaServicio(
        LiberarGarantiasCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<GarantiasCreditoLiberadasDto>(actor.Error));
        }

        var huella = CalcularHuella(new { comando.CreditoId });

        return _ejecutor.EjecutarParaServicio(
            new EstrategiaLiberarGarantias(this, comando, actor.Valor, huella),
            ct);
    }

    private Resultado<Guid> ValidarSesionYComando(Guid comandoId)
    {
        if (!_sesion.Autenticada
            || _sesion.EsSistema
            || _sesion.UsuarioId is not { Version: 7 } actorId
            || _sesion.SesionId is not { Version: 7 })
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión con un usuario válido para gestionar garantías de crédito.");
        }

        if (comandoId.Version != 7)
        {
            return Error.Funcional(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7.");
        }

        return actorId;
    }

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
                "El usuario de la sesión no se encuentra activo para operar garantías.");
        }

        var rolesYPermisos = await _sesionesUsuario.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal)
            && !rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede registrar garantías.");
        }

        if (!rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoRegistrarGarantia, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Oficial de crédito vigente con el permiso d6.registrar_garantia puede ejecutar esta acción.");
        }

        return Resultado.Exito();
    }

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
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue procesado con parámetros distintos.");
    }

    private sealed class EstrategiaRegistrarGarantiaReal(
        ServicioRegistrarGarantia servicio,
        RegistrarGarantiaRealComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<GarantiaRealRegistradaDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarGarantiaReal;
        public string EntidadTabla => TablaCreditoGarantia;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Resultado<GarantiaRealRegistradaDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<GarantiaRealRegistradaDto>(existente, huella, static d => d.HuellaSolicitud);

        public async Task<Resultado<SalidaComando<GarantiaRealRegistradaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (comando.CreditoId == Guid.Empty)
            {
                return Error.Funcional("E-CRE-CREDITO-ID", "El identificador del crédito es obligatorio.");
            }

            var fechaOperativa = await servicio._usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (!fechaOperativa.HasValue)
            {
                return Error.Funcional(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para registrar garantías.");
            }

            var credito = await servicio._creditos.ObtenerPorId(tx, comando.CreditoId, ct).ConfigureAwait(false);
            if (credito is null)
            {
                return Error.Funcional("E-CRE-CREDITO-NO-ENCONTRADO", "El crédito indicado no existe.");
            }

            var estadoRes = ReglasGarantiaCredito.ValidarCreditoAdmiteGarantia(credito);
            if (estadoRes.EsFallo)
            {
                return estadoRes.Error;
            }

            GarantiaReal garantia;
            if (comando.GarantiaExistenteId is { } existenteId)
            {
                if (existenteId == Guid.Empty)
                {
                    return Error.Funcional("E-CRE-GARANTIA-ID", "El identificador de la garantía existente no es válido.");
                }

                var encontrada = await servicio._garantias
                    .ObtenerGarantiaRealPorId(tx, existenteId, ct)
                    .ConfigureAwait(false);
                if (encontrada is null)
                {
                    return Error.Funcional("E-CRE-GARANTIA-NO-ENCONTRADA", "La garantía real indicada no existe.");
                }

                garantia = encontrada;
            }
            else
            {
                if (comando.PersonaPropietariaId == Guid.Empty
                    || !await servicio._garantias.ExistePersona(tx, comando.PersonaPropietariaId, ct).ConfigureAwait(false))
                {
                    return Error.Funcional(
                        "E-PER-PERSONA-NO-ENCONTRADA",
                        "La persona propietaria de la garantía real no existe.");
                }

                var tipoRes = GarantiaReal.ParsearTipo(comando.Tipo);
                if (tipoRes.EsFallo)
                {
                    return tipoRes.Error;
                }

                var garantiaRes = GarantiaReal.Crear(
                    Guid.CreateVersion7(),
                    tipoRes.Valor,
                    comando.NumeroRegistro,
                    comando.PersonaPropietariaId,
                    comando.Descripcion,
                    Dinero.DeCentavos(comando.ValorAvaluoCentavos),
                    Dinero.DeCentavos(comando.ValorRealizacionCentavos),
                    comando.FechaAvaluo,
                    comando.Perito);
                if (garantiaRes.EsFallo)
                {
                    return garantiaRes.Error;
                }

                garantia = garantiaRes.Valor;
                await servicio._garantias.InsertarGarantiaReal(tx, garantia, ct).ConfigureAwait(false);
            }

            var vinculosVigentes = await servicio._garantias
                .ListarVinculosVigentesPorGarantia(tx, garantia.GarantiaId, ct)
                .ConfigureAwait(false);
            var coberturaOtras = vinculosVigentes
                .Where(v => v.CreditoId != credito.CreditoId)
                .Sum(static v => v.ValorCubierto.Centavos);
            var disponibleCentavos = Math.Max(0L, garantia.ValorRealizacion.Centavos - coberturaOtras);

            var vinculoRes = VinculoGarantiaCredito.Crear(
                credito.CreditoId,
                garantia.GarantiaId,
                Dinero.DeCentavos(comando.ValorCubiertoCentavos),
                fechaOperativa.Value,
                Dinero.DeCentavos(disponibleCentavos));
            if (vinculoRes.EsFallo)
            {
                return vinculoRes.Error;
            }

            var vinculo = vinculoRes.Valor;
            await servicio._garantias.InsertarVinculoCreditoGarantia(tx, vinculo, ct).ConfigureAwait(false);

            var dto = new GarantiaRealRegistradaDto(
                credito.CreditoId,
                garantia.GarantiaId,
                garantia.TipoComoTexto(),
                garantia.NumeroRegistro,
                garantia.PersonaPropietariaId,
                garantia.Descripcion,
                garantia.ValorAvaluo.Centavos,
                garantia.ValorRealizacion.Centavos,
                garantia.FechaAvaluo,
                garantia.Perito,
                vinculo.ValorCubierto.Centavos,
                vinculo.Desde,
                vinculo.Hasta,
                huella);

            return new SalidaComando<GarantiaRealRegistradaDto>(
                $"{credito.CreditoId:D}|{garantia.GarantiaId:D}",
                dto);
        }
    }

    private sealed class EstrategiaRegistrarGarante(
        ServicioRegistrarGarantia servicio,
        RegistrarGaranteCreditoComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<GaranteCreditoRegistradoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarGarante;
        public string EntidadTabla => TablaGaranteCredito;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Resultado<GaranteCreditoRegistradoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<GaranteCreditoRegistradoDto>(existente, huella, static d => d.HuellaSolicitud);

        public async Task<Resultado<SalidaComando<GaranteCreditoRegistradoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (comando.CreditoId == Guid.Empty)
            {
                return Error.Funcional("E-CRE-CREDITO-ID", "El identificador del crédito es obligatorio.");
            }

            if (comando.SocioGaranteId == Guid.Empty)
            {
                return Error.Funcional("E-CRE-GARANTE-ID", "El identificador del socio garante es obligatorio.");
            }

            var fechaOperativa = await servicio._usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (!fechaOperativa.HasValue)
            {
                return Error.Funcional(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para registrar garantes.");
            }

            var credito = await servicio._creditos.ObtenerPorId(tx, comando.CreditoId, ct).ConfigureAwait(false);
            if (credito is null)
            {
                return Error.Funcional("E-CRE-CREDITO-NO-ENCONTRADO", "El crédito indicado no existe.");
            }

            if (!await servicio._creditos.ExistenSociosActivos(tx, [comando.SocioGaranteId], ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-CRE-GARANTE-INACTIVO",
                    "El garante solidario debe corresponder a un socio activo registrado.");
            }

            if (await servicio._garantias
                .ExisteGaranteEnCredito(tx, credito.CreditoId, comando.SocioGaranteId, ct)
                .ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-CRE-GARANTE-DUPLICADO",
                    "El socio indicado ya se encuentra registrado como garante de este crédito.");
            }

            var cuentaGarante = await servicio._cuentas
                .ObtenerPorSocioId(tx, comando.SocioGaranteId, ct)
                .ConfigureAwait(false);
            if (cuentaGarante is null)
            {
                return Error.Funcional(
                    "E-AHO-CUENTA-NO-ENCONTRADA",
                    "El socio garante no posee una cuenta de ahorro activa para respaldar el bloqueo.");
            }

            var (_, saldoDisponibleVista) = await servicio._bloqueos
                .ObtenerDisponibilidadCuenta(tx, cuentaGarante.CuentaAhorroId, ct)
                .ConfigureAwait(false);

            var bloqueoRes = ReglasGarantiaCredito.BloquearAhorroGarante(
                credito,
                comando.SocioGaranteId,
                Tasa.DeMillonesimas(comando.PctBloqueoMillonesimas),
                cuentaGarante,
                saldoDisponibleVista,
                fechaOperativa.Value);
            if (bloqueoRes.EsFallo)
            {
                return bloqueoRes.Error;
            }

            var resultado = bloqueoRes.Valor;
            await servicio._garantias.InsertarGaranteCredito(tx, resultado.Garante, ct).ConfigureAwait(false);
            await servicio._bloqueos.Insertar(tx, resultado.Bloqueo, ct).ConfigureAwait(false);
            await servicio._bloqueos.ActualizarEstadoYSaldoBloqueadoCuenta(tx, resultado.CuentaGarante, ct).ConfigureAwait(false);

            var dto = new GaranteCreditoRegistradoDto(
                credito.CreditoId,
                resultado.Garante.GaranteId,
                resultado.Garante.SocioGaranteId,
                resultado.Garante.PctBloqueo.Millonesimas,
                resultado.Bloqueo.BloqueoId,
                resultado.CuentaGarante.CuentaAhorroId,
                resultado.Bloqueo.Valor.Centavos,
                resultado.CuentaGarante.SaldoBloqueado.Centavos,
                resultado.Bloqueo.Desde,
                resultado.Bloqueo.EstadoComoTexto(),
                huella);

            return new SalidaComando<GaranteCreditoRegistradoDto>(
                resultado.Garante.GaranteId.ToString("D"),
                dto);
        }
    }

    private sealed class EstrategiaRevaluarGarantiaReal(
        ServicioRegistrarGarantia servicio,
        RevaluarGarantiaRealComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<GarantiaRealRevaluadaDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRevaluarGarantiaReal;
        public string EntidadTabla => TablaGarantiaReal;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Resultado<GarantiaRealRevaluadaDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<GarantiaRealRevaluadaDto>(existente, huella, static d => d.HuellaSolicitud);

        public async Task<Resultado<SalidaComando<GarantiaRealRevaluadaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (comando.GarantiaId == Guid.Empty)
            {
                return Error.Funcional("E-CRE-GARANTIA-ID", "El identificador de la garantía real es obligatorio.");
            }

            var garantia = await servicio._garantias
                .ObtenerGarantiaRealPorId(tx, comando.GarantiaId, ct)
                .ConfigureAwait(false);
            if (garantia is null)
            {
                return Error.Funcional("E-CRE-GARANTIA-NO-ENCONTRADA", "La garantía real indicada no existe.");
            }

            var revaluarRes = garantia.Revaluar(
                Dinero.DeCentavos(comando.NuevoValorAvaluoCentavos),
                Dinero.DeCentavos(comando.NuevoValorRealizacionCentavos),
                comando.NuevaFechaAvaluo,
                comando.NuevoPerito);
            if (revaluarRes.EsFallo)
            {
                return revaluarRes.Error;
            }

            await servicio._garantias.ActualizarAvaluoGarantiaReal(tx, garantia, ct).ConfigureAwait(false);

            var dto = new GarantiaRealRevaluadaDto(
                garantia.GarantiaId,
                garantia.TipoComoTexto(),
                garantia.NumeroRegistro,
                garantia.ValorAvaluo.Centavos,
                garantia.ValorRealizacion.Centavos,
                garantia.FechaAvaluo,
                garantia.Perito,
                huella);

            return new SalidaComando<GarantiaRealRevaluadaDto>(
                garantia.GarantiaId.ToString("D"),
                dto);
        }
    }

    private sealed class EstrategiaLiberarGarantias(
        ServicioRegistrarGarantia servicio,
        LiberarGarantiasCreditoComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<GarantiasCreditoLiberadasDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionLiberarGarantias;
        public string EntidadTabla => TablaBloqueoAhorro;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Resultado<GarantiasCreditoLiberadasDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<GarantiasCreditoLiberadasDto>(existente, huella, static d => d.HuellaSolicitud);

        public async Task<Resultado<SalidaComando<GarantiasCreditoLiberadasDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (comando.CreditoId == Guid.Empty)
            {
                return Error.Funcional("E-CRE-CREDITO-ID", "El identificador del crédito es obligatorio.");
            }

            var fechaOperativa = await servicio._usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (!fechaOperativa.HasValue)
            {
                return Error.Funcional(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para liberar garantías.");
            }

            var credito = await servicio._creditos.ObtenerPorId(tx, comando.CreditoId, ct).ConfigureAwait(false);
            if (credito is null)
            {
                return Error.Funcional("E-CRE-CREDITO-NO-ENCONTRADO", "El crédito indicado no existe.");
            }

            var vinculos = await servicio._garantias
                .ListarVinculosPorCredito(tx, credito.CreditoId, ct)
                .ConfigureAwait(false);
            var bloqueos = await servicio._garantias
                .ListarBloqueosGaranteVigentesPorCredito(tx, credito.CreditoId, ct)
                .ConfigureAwait(false);

            var cuentas = new Dictionary<Guid, CuentaAhorro>();
            foreach (var cuentaId in bloqueos
                .Where(static b => b.CuentaAhorroId.HasValue)
                .Select(static b => b.CuentaAhorroId!.Value)
                .Distinct())
            {
                var cuenta = await servicio._cuentas.ObtenerPorId(tx, cuentaId, ct).ConfigureAwait(false);
                if (cuenta is not null)
                {
                    cuentas[cuentaId] = cuenta;
                }
            }

            var liberacionRes = ReglasGarantiaCredito.LiberarAlCancelarCredito(
                credito,
                fechaOperativa.Value,
                vinculos,
                bloqueos,
                cuentas);
            if (liberacionRes.EsFallo)
            {
                return liberacionRes.Error;
            }

            var liberacion = liberacionRes.Valor;
            foreach (var vinculo in liberacion.VinculosLiberados)
            {
                await servicio._garantias.ActualizarVinculoCreditoGarantia(tx, vinculo, ct).ConfigureAwait(false);
            }

            foreach (var bloqueo in liberacion.BloqueosLiberados)
            {
                await servicio._bloqueos.Actualizar(tx, bloqueo, ct).ConfigureAwait(false);
            }

            foreach (var cuenta in liberacion.CuentasActualizadas)
            {
                await servicio._bloqueos.ActualizarEstadoYSaldoBloqueadoCuenta(tx, cuenta, ct).ConfigureAwait(false);
            }

            var montoBloqueosLiberados = liberacion.BloqueosLiberados.Sum(static b => b.Valor.Centavos);
            var dto = new GarantiasCreditoLiberadasDto(
                credito.CreditoId,
                liberacion.VinculosLiberados.Count,
                liberacion.BloqueosLiberados.Count,
                montoBloqueosLiberados,
                fechaOperativa.Value,
                huella);

            return new SalidaComando<GarantiasCreditoLiberadasDto>(
                credito.CreditoId.ToString("D"),
                dto);
        }
    }
}
