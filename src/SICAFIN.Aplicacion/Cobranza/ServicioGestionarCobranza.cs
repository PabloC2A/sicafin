using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Cobranza;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Dominio.Cobranza;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;


namespace SICAFIN.Aplicacion.Cobranza;

/// <summary>Consulta de cartera en mora para gestión de cobranza.</summary>
public sealed record ConsultarMoraConsulta(Guid? CreditoId = null);

/// <summary>Proyección libre de dominio de un crédito en mora con su etapa sugerida.</summary>
public sealed record CreditoEnMoraDto(
    Guid CreditoId,
    string NumeroOperacion,
    Guid SocioId,
    string NumeroSocio,
    string NombreSocio,
    long SaldoCapitalCentavos,
    long CapitalVencidoCentavos,
    int DiasMora,
    int CuotasVencidas,
    string EstadoCartera,
    string EtapaSugerida,
    bool ElegibleEtapaJudicial,
    DateOnly FechaVencimientoMasAntigua);

/// <summary>Resultado de consultar créditos en mora a la fecha operativa.</summary>
public sealed record CarteraEnMoraDto(
    DateOnly FechaCorte,
    int DiasMoraJudicialVigente,
    IReadOnlyList<CreditoEnMoraDto> Creditos);

/// <summary>Comando idempotente para registrar una gestión de cobranza sin cargo al socio.</summary>
public sealed record RegistrarGestionCobranzaComando(
    Guid ComandoId,
    Guid CreditoId,
    string Etapa,
    string Medio,
    string Resultado,
    DateOnly? CompromisoPago = null,
    string? NumeroJuicio = null,
    string? AbogadoPatrocinador = null,
    bool EsProrrogaOJustificacion = false,
    Guid? ArchivoRespaldoId = null,
    long CargoNotificacionCentavos = 0);

/// <summary>Proyección libre de dominio de una gestión de cobranza registrada.</summary>
public sealed record GestionCobranzaRegistradaDto(
    Guid GestionId,
    Guid CreditoId,
    string Etapa,
    DateOnly Fecha,
    string Medio,
    string Resultado,
    DateOnly? CompromisoPago,
    string? NumeroJuicio,
    string? AbogadoPatrocinador,
    Guid? ArchivoRespaldoId,
    Guid GestorId,
    long CargoCobradoCentavos,
    string HuellaSolicitud);

/// <summary>Comando idempotente para aplicar diferimiento extraordinario (<c>JPRFM-2026-051-F</c>).</summary>
public sealed record DiferirCreditoComando(
    Guid ComandoId,
    Guid CreditoId,
    Guid MedidaId,
    int DiasDiferimiento,
    Guid ResolucionId,
    Guid ArchivoEvidenciaId,
    bool EvaluacionAfectacionRealizada,
    bool TablaInformadaAlDeudor,
    bool AceptacionEscritaDeudor);

/// <summary>Proyección libre de dominio del diferimiento extraordinario aplicado.</summary>
public sealed record DiferimientoCreditoAplicadoDto(
    Guid CreditoId,
    Guid MedidaId,
    string PeriodoGracia,
    int NumeroPeriodosGracia,
    int DiasDiferimiento,
    Guid ResolucionId,
    Guid ArchivoEvidenciaId,
    int CuotasDiferidas,
    DateOnly NuevaFechaVencimiento,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso Gestionar cobranza:
/// consulta créditos en mora con días y etapa sugerida desde <see cref="IParametrosVigentes.DiasMoraJudicial"/>,
/// registra gestiones sin cargo al socio en etapas preventiva/extrajudicial/judicial
/// y aplica diferimientos extraordinarios potestativos bajo <c>JPRFM-2026-051-F</c>.
/// </summary>
public sealed class ServicioGestionarCobranza(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ICobranzaRepositorio cobranza,
    ICreditoRepositorio creditos,
    IMedidaAlivioRepositorio medidasAlivio,
    IParametrosVigentes parametrosVigentes,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesionesUsuario,
    ISesion sesion,
    ITraductorErrores traductorErrores,
    ControlAcceso.EvaluadorCapacidadInstitucional? evaluadorCapacidades = null)
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar.</summary>
    public const string PermisoGestionarCobranza = "d6.gestionar_cobranza";

    public const string OperacionRegistrarGestion = "D6.RegistrarGestionCobranza";
    public const string OperacionDiferirCredito = "D6.DiferirCredito";

    private const string RolOficialCredito = "OFICIAL_CREDITO";
    private const string RolAuditor = "AUDITOR";
    private const string TablaGestionCobranza = "cre_gestion_cobranza";
    private const string TablaCreditoAlivio = "cre_credito_alivio";
    private const string CodigoParametroDiasMoraJudicial = "DIAS_MORA_JUDICIAL";

    private readonly EjecutorComandoIdempotente _ejecutor =
        ejecutor ?? throw new ArgumentNullException(nameof(ejecutor));
    private readonly IUnidadDeTrabajo _unidadDeTrabajo =
        unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
    private readonly ICobranzaRepositorio _cobranza =
        cobranza ?? throw new ArgumentNullException(nameof(cobranza));
    private readonly ICreditoRepositorio _creditos =
        creditos ?? throw new ArgumentNullException(nameof(creditos));
    private readonly IMedidaAlivioRepositorio _medidasAlivio =
        medidasAlivio ?? throw new ArgumentNullException(nameof(medidasAlivio));
    private readonly IParametrosVigentes _parametrosVigentes =
        parametrosVigentes ?? throw new ArgumentNullException(nameof(parametrosVigentes));
    private readonly IUsuarioAccesoRepositorio _usuarios =
        usuarios ?? throw new ArgumentNullException(nameof(usuarios));
    private readonly ISesionUsuarioRepositorio _sesionesUsuario =
        sesionesUsuario ?? throw new ArgumentNullException(nameof(sesionesUsuario));
    private readonly ISesion _sesion =
        sesion ?? throw new ArgumentNullException(nameof(sesion));
    private readonly ITraductorErrores _traductorErrores =
        traductorErrores ?? throw new ArgumentNullException(nameof(traductorErrores));

    /// <summary>Consulta los créditos en mora a la fecha operativa con días de mora y etapa sugerida.</summary>
    public async Task<RespuestaAplicacion<CarteraEnMoraDto>> ConsultarMora(
        ConsultarMoraConsulta? consulta = null,
        CancellationToken ct = default)
    {
        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Desde<CarteraEnMoraDto>(actor.Error);
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autRes = await AutorizarActorConsultaAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Desde<CarteraEnMoraDto>(autRes.Error);
            }

            var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fechaOperativa is not { } fecha)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CarteraEnMoraDto>(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para consultar la cartera en mora.");
            }

            var moraDatos = await _cobranza.ListarCreditosEnMora(tx, fecha, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            var diasJudicialRes = await ObtenerDiasMoraJudicialVigenteAsync(fecha, ct).ConfigureAwait(false);
            if (diasJudicialRes.EsFallo)
            {
                return RespuestaAplicacion.Desde<CarteraEnMoraDto>(diasJudicialRes.Error);
            }

            var diasJudicial = diasJudicialRes.Valor;
            var filtrados = consulta?.CreditoId is { } filtroId && filtroId != Guid.Empty
                ? moraDatos.Where(c => c.CreditoId == filtroId)
                : moraDatos;

            var items = filtrados
                .Select(c =>
                {
                    var etapa = GestionCobranza.DeterminarEtapaSugerida(c.DiasMora, diasJudicial);
                    var etapaTexto = etapa switch
                    {
                        EtapaCobranza.Preventiva => "PREVENTIVA",
                        EtapaCobranza.Extrajudicial => "EXTRAJUDICIAL",
                        EtapaCobranza.Judicial => "JUDICIAL",
                        _ => "EXTRAJUDICIAL",
                    };

                    return new CreditoEnMoraDto(
                        c.CreditoId,
                        c.NumeroOperacion,
                        c.SocioId,
                        c.NumeroSocio,
                        c.NombreSocio,
                        c.SaldoCapitalCentavos,
                        c.CapitalVencidoCentavos,
                        c.DiasMora,
                        c.CuotasVencidas,
                        c.EstadoCartera,
                        etapaTexto,
                        c.DiasMora >= diasJudicial,
                        c.FechaVencimientoMasAntigua);
                })
                .ToArray();

            return RespuestaAplicacion.Exito(new CarteraEnMoraDto(fecha, diasJudicial, items));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return RespuestaAplicacion.Desde<CarteraEnMoraDto>(_traductorErrores.Traducir(ex));
        }
    }

    /// <summary>Registra una gestión de cobranza sin cargo al socio.</summary>
    public Task<RespuestaAplicacion<GestionCobranzaRegistradaDto>> RegistrarGestion(
        RegistrarGestionCobranzaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<GestionCobranzaRegistradaDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.CreditoId,
            Etapa = string.IsNullOrWhiteSpace(comando.Etapa) ? null : comando.Etapa.Trim().ToUpperInvariant(),
            Medio = string.IsNullOrWhiteSpace(comando.Medio) ? null : comando.Medio.Trim().ToUpperInvariant(),
            Resultado = string.IsNullOrWhiteSpace(comando.Resultado) ? null : comando.Resultado.Trim().ToUpperInvariant(),
            comando.CompromisoPago,
            NumeroJuicio = string.IsNullOrWhiteSpace(comando.NumeroJuicio) ? null : comando.NumeroJuicio.Trim(),
            Abogado = string.IsNullOrWhiteSpace(comando.AbogadoPatrocinador) ? null : comando.AbogadoPatrocinador.Trim(),
            comando.EsProrrogaOJustificacion,
            comando.ArchivoRespaldoId,
            comando.CargoNotificacionCentavos,
        });

        return _ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarGestion(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Aplica el diferimiento extraordinario potestativo (<c>JPRFM-2026-051-F</c>).</summary>
    public Task<RespuestaAplicacion<DiferimientoCreditoAplicadoDto>> Diferir(
        DiferirCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<DiferimientoCreditoAplicadoDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.CreditoId,
            comando.MedidaId,
            comando.DiasDiferimiento,
            comando.ResolucionId,
            comando.ArchivoEvidenciaId,
            comando.EvaluacionAfectacionRealizada,
            comando.TablaInformadaAlDeudor,
            comando.AceptacionEscritaDeudor,
        });

        return _ejecutor.EjecutarParaServicio(
            new EstrategiaDiferirCredito(this, comando, actor.Valor, huella),
            ct);
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada
        || _sesion.EsSistema
        || _sesion.UsuarioId is not { Version: 7 } actorId
        || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión con un usuario válido para gestionar cobranza.")
            : actorId;

    private Resultado<Guid> ValidarSesionYComando(Guid comandoId)
    {
        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comandoId.Version != 7)
        {
            return Error.Funcional(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7.");
        }

        return actor.Valor;
    }

    private async Task<Resultado> AutorizarActorConsultaAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        if (evaluadorCapacidades is not null)
        {
            var capacidad = await evaluadorCapacidades
                .ExigirConsultaPermitida(Dominio.Institucion.CodigosCapacidad.Cobranza, ct)
                .ConfigureAwait(false);
            if (capacidad.EsFallo)
            {
                return capacidad.Error;
            }
        }

        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para consultar cobranza.");
        }

        var rolesYPermisos = await _sesionesUsuario.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal))
        {
            return Resultado.Exito();
        }

        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoGestionarCobranza,
                "Se requiere el permiso vigente d6.gestionar_cobranza para consultar cobranza.")
            .Evaluar(rolesYPermisos);
    }

    private async Task<Resultado> AutorizarActorEscrituraAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        if (evaluadorCapacidades is not null)
        {
            var capacidad = await evaluadorCapacidades
                .ExigirOperacionPermitida(Dominio.Institucion.CodigosCapacidad.Cobranza, ct)
                .ConfigureAwait(false);
            if (capacidad.EsFallo)
            {
                return capacidad.Error;
            }
        }

        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para registrar cobranza.");
        }

        var rolesYPermisos = await _sesionesUsuario.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede registrar gestiones de cobranza.");
        }

        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoGestionarCobranza,
                "Se requiere el permiso vigente d6.gestionar_cobranza para ejecutar esta acción.")
            .Evaluar(rolesYPermisos);
    }

    private async Task<Resultado<int>> ObtenerDiasMoraJudicialVigenteAsync(DateOnly fecha, CancellationToken ct)
    {
        var diasRes = await _parametrosVigentes.DiasMoraJudicial(fecha, ct).ConfigureAwait(false);
        if (diasRes.EsFallo)
        {
            return diasRes.Error;
        }

        if (diasRes.Valor is > 0)
        {
            return diasRes.Valor.Value;
        }

        var bruto = await _parametrosVigentes
            .ObtenerVigente(CodigoParametroDiasMoraJudicial, fecha, ct)
            .ConfigureAwait(false);
        if (bruto is { Valor: > 0 })
        {
            return checked((int)bruto.Valor);
        }

        return Error.Funcional(
            "E-REG-PARAMETRO-MORA-JUDICIAL",
            "No existe un valor vigente configurado para el parámetro normativo DIAS_MORA_JUDICIAL.");
    }

    private static int CalcularDiasMoraCredito(Dominio.Credito.Credito credito, DateOnly fechaOperativa)
    {
        var diasMora = credito.DiasMora;
        foreach (var cuota in credito.Cuotas)
        {
            if (cuota.Estado != EstadoCuotaCredito.Pagada
                && cuota.Vencimiento < fechaOperativa
                && (cuota.CapitalPendiente.Centavos > 0 || cuota.InteresPendiente.Centavos > 0))
            {
                diasMora = Math.Max(diasMora, fechaOperativa.DayNumber - cuota.Vencimiento.DayNumber);
            }
        }

        return diasMora;
    }

    private static string CalcularHuella(object payload) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload))).ToLowerInvariant();

    private static Resultado<TDto> ValidarHuellaIdempotencia<TDto>(
        ComandoProcesado existente,
        string huellaActual,
        Func<TDto, string> selectorHuella)
    {
        var dto = existente.Como<TDto>();
        if (!string.Equals(selectorHuella(dto), huellaActual, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue ejecutado con parámetros distintos.");
        }

        return dto;
    }

    private sealed class EstrategiaRegistrarGestion(
        ServicioGestionarCobranza servicio,
        RegistrarGestionCobranzaComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<GestionCobranzaRegistradaDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarGestion;
        public string EntidadTabla => TablaGestionCobranza;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEscrituraAsync(tx, actorId, ct);

        public Resultado<GestionCobranzaRegistradaDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<GestionCobranzaRegistradaDto>(existente, huella, static d => d.HuellaSolicitud);

        public async Task<Resultado<SalidaComando<GestionCobranzaRegistradaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (comando.CreditoId == Guid.Empty)
            {
                return Error.Funcional("E-CRE-CREDITO-ID", "El identificador del crédito es obligatorio.");
            }

            var etapaRes = GestionCobranza.ParsearEtapa(comando.Etapa);
            if (etapaRes.EsFallo)
            {
                return etapaRes.Error;
            }

            var medioRes = GestionCobranza.ParsearMedio(comando.Medio);
            if (medioRes.EsFallo)
            {
                return medioRes.Error;
            }

            var resultadoRes = GestionCobranza.ParsearResultado(comando.Resultado);
            if (resultadoRes.EsFallo)
            {
                return resultadoRes.Error;
            }

            var fechaOperativa = await servicio._usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fechaOperativa is not { } fecha)
            {
                return Error.Funcional(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para registrar la gestión de cobranza.");
            }

            var credito = await servicio._creditos.ObtenerPorId(tx, comando.CreditoId, ct).ConfigureAwait(false);
            if (credito is null)
            {
                return Error.Funcional("E-CRE-CREDITO-NO-ENCONTRADO", "El crédito indicado no existe.");
            }

            if (credito.Estado != EstadoCredito.Vigente)
            {
                return Error.Funcional(
                    "E-CRE-COB-ESTADO-CREDITO",
                    "Solo se registran gestiones de cobranza sobre créditos en estado VIGENTE.");
            }

            var diasJudicialRes = await servicio.ObtenerDiasMoraJudicialVigenteAsync(fecha, ct).ConfigureAwait(false);
            if (diasJudicialRes.EsFallo)
            {
                return diasJudicialRes.Error;
            }

            if (comando.ArchivoRespaldoId is { } archivoId && archivoId != Guid.Empty)
            {
                var existeArchivo = await servicio._cobranza.ExisteArchivoDigital(tx, archivoId, ct).ConfigureAwait(false);
                if (!existeArchivo)
                {
                    return Error.Funcional(
                        "E-CMP-ARCHIVO-NO-ENCONTRADO",
                        "El archivo digital de respaldo indicado no existe en el repositorio documental.");
                }
            }

            var diasMoraActual = CalcularDiasMoraCredito(credito, fecha);
            var gestionId = Guid.CreateVersion7();
            var gestionRes = GestionCobranza.Registrar(
                gestionId,
                credito.CreditoId,
                etapaRes.Valor,
                fecha,
                medioRes.Valor,
                resultadoRes.Valor,
                actorId,
                diasMoraActual,
                diasJudicialRes.Valor,
                comando.CompromisoPago,
                comando.NumeroJuicio,
                comando.AbogadoPatrocinador,
                comando.EsProrrogaOJustificacion,
                comando.ArchivoRespaldoId,
                comando.CargoNotificacionCentavos > 0
                    ? Dinero.DeCentavos(comando.CargoNotificacionCentavos)
                    : null);

            if (gestionRes.EsFallo)
            {
                return gestionRes.Error;
            }

            var gestion = gestionRes.Valor;
            await servicio._cobranza.InsertarGestion(tx, gestion, ct).ConfigureAwait(false);

            var dto = new GestionCobranzaRegistradaDto(
                gestion.GestionId,
                gestion.CreditoId,
                gestion.EtapaComoTexto(),
                gestion.Fecha,
                gestion.MedioComoTexto(),
                gestion.ResultadoComoTexto(),
                gestion.CompromisoPago,
                gestion.NumeroJuicio,
                gestion.AbogadoPatrocinador,
                gestion.ArchivoRespaldoId,
                gestion.GestorId,
                CargoCobradoCentavos: 0L,
                huella);

            return new SalidaComando<GestionCobranzaRegistradaDto>(
                gestion.GestionId.ToString("D"),
                dto);
        }
    }

    private sealed class EstrategiaDiferirCredito(
        ServicioGestionarCobranza servicio,
        DiferirCreditoComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<DiferimientoCreditoAplicadoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionDiferirCredito;
        public string EntidadTabla => TablaCreditoAlivio;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEscrituraAsync(tx, actorId, ct);

        public Resultado<DiferimientoCreditoAplicadoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<DiferimientoCreditoAplicadoDto>(existente, huella, static d => d.HuellaSolicitud);

        public async Task<Resultado<SalidaComando<DiferimientoCreditoAplicadoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (comando.CreditoId == Guid.Empty)
            {
                return Error.Funcional("E-CRE-CREDITO-ID", "El identificador del crédito es obligatorio.");
            }

            if (comando.MedidaId == Guid.Empty)
            {
                return Error.Funcional("E-CRE-ALIVIO-MEDIDA", "El identificador de la medida de alivio es obligatorio.");
            }

            var fechaOperativa = await servicio._usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fechaOperativa is not { } fecha)
            {
                return Error.Funcional(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para aplicar el diferimiento extraordinario.");
            }

            var credito = await servicio._creditos.ObtenerPorId(tx, comando.CreditoId, ct).ConfigureAwait(false);
            if (credito is null)
            {
                return Error.Funcional("E-CRE-CREDITO-NO-ENCONTRADO", "El crédito indicado no existe.");
            }

            var medida = await servicio._medidasAlivio.ObtenerPorId(tx, comando.MedidaId, ct).ConfigureAwait(false);
            if (medida is null)
            {
                return Error.Funcional("E-CRE-ALIVIO-MEDIDA-NO-ENCONTRADA", "La medida de alivio indicada no existe.");
            }

            if (comando.ResolucionId != Guid.Empty)
            {
                var existeResolucion = await servicio._cobranza
                    .ExisteResolucionOrgano(tx, comando.ResolucionId, ct)
                    .ConfigureAwait(false);
                if (!existeResolucion)
                {
                    return Error.Funcional(
                        "E-GOB-RESOLUCION-NO-ENCONTRADA",
                        "La resolución del órgano indicada no existe.");
                }
            }

            if (comando.ArchivoEvidenciaId != Guid.Empty)
            {
                var existeArchivo = await servicio._cobranza
                    .ExisteArchivoDigital(tx, comando.ArchivoEvidenciaId, ct)
                    .ConfigureAwait(false);
                if (!existeArchivo)
                {
                    return Error.Funcional(
                        "E-CMP-ARCHIVO-NO-ENCONTRADO",
                        "El archivo digital de evidencia indicado no existe.");
                }
            }

            var tieneDiferimientoPrevio = await servicio._cobranza
                .DeudorTieneDiferimientoRegistrado(tx, credito.SocioId, ct)
                .ConfigureAwait(false);

            var alivioRes = AlivioDiferimientoCredito.AplicarDiferimientoExtraordinario(
                credito,
                medida,
                fecha,
                comando.DiasDiferimiento,
                comando.ResolucionId,
                comando.ArchivoEvidenciaId,
                tieneDiferimientoPrevio,
                comando.EvaluacionAfectacionRealizada,
                comando.TablaInformadaAlDeudor,
                comando.AceptacionEscritaDeudor);

            if (alivioRes.EsFallo)
            {
                return alivioRes.Error;
            }

            var alivio = alivioRes.Valor;
            await servicio._cobranza.InsertarCreditoAlivio(tx, alivio, ct).ConfigureAwait(false);
            await servicio._cobranza.TrasladarVencimientoCuotas(
                tx,
                alivio.CreditoId,
                alivio.CuotasDiferidas,
                alivio.NuevaFechaVencimientoCredito,
                ct).ConfigureAwait(false);

            var dto = new DiferimientoCreditoAplicadoDto(
                alivio.CreditoId,
                alivio.MedidaId,
                alivio.PeriodoGraciaComoTexto(),
                alivio.NumeroPeriodosGracia,
                alivio.DiasDiferimiento,
                alivio.ResolucionId,
                alivio.ArchivoId,
                alivio.CuotasDiferidas.Count,
                alivio.NuevaFechaVencimientoCredito,
                huella);

            return new SalidaComando<DiferimientoCreditoAplicadoDto>(
                $"{alivio.CreditoId:D}:{alivio.MedidaId:D}",
                dto);
        }
    }
}
