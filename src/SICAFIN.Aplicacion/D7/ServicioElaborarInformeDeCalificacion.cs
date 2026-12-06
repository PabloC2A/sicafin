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

/// <summary>Comando idempotente para elaborar el informe trimestral de calificación (<c>SCRUM-100 / CU-D7.3</c>).</summary>
public sealed record ElaborarInformeCalificacionComando(
    Guid ComandoId,
    DateOnly FechaCorte,
    bool GenerarAsientoAjuste = true,
    string? GlosaAjuste = null);

/// <summary>Comando idempotente para aprobar un informe de calificación (<c>SCRUM-100 / CU-D7.3</c>).</summary>
public sealed record AprobarInformeCalificacionComando(
    Guid ComandoId,
    Guid InformeCalificacionId,
    Guid FirmadoRepresentante,
    Guid ResolucionDirectivoId,
    Guid ResolucionControlId,
    Guid ArchivoId,
    string Recomendaciones,
    Guid? AsientoId = null);

/// <summary>Comando idempotente para registrar la presentación ante la SEPS (<c>SCRUM-100 / CU-D7.3</c>).</summary>
public sealed record PresentarInformeCalificacionComando(
    Guid ComandoId,
    Guid InformeCalificacionId,
    DateOnly FechaPresentacion);

/// <summary>Proyección libre de dominio de un renglón del informe de calificación.</summary>
public sealed record LineaInformeCalificacionDto(
    int Renglon,
    string TipoActivo,
    Guid? SegmentoId,
    string? Categoria,
    string Agrupacion,
    long SaldoCentavos,
    long ProvisionRequeridaCentavos,
    long ProvisionMinimaCentavos,
    long ProvisionConstituidaCentavos,
    long AjusteRequeridoCentavos,
    long DiferenciaCentavos);

/// <summary>Proyección libre de dominio del informe de calificación de activos de riesgo.</summary>
public sealed record InformeCalificacionDto(
    Guid InformeCalificacionId,
    Guid PeriodoContableId,
    DateOnly FechaCorte,
    Guid ElaboradoPor,
    string Estado,
    Guid? FirmadoRepresentante,
    Guid? ResolucionDirectivoId,
    Guid? ResolucionControlId,
    Guid? ArchivoId,
    Guid? AsientoId,
    DateOnly? FechaPresentacion,
    string? Recomendaciones,
    long TotalAjusteRequeridoCentavos,
    IReadOnlyList<LineaInformeCalificacionDto> Renglones,
    string Huella);

/// <summary>
/// Caso de uso <c>CU-D7.3 Elaborar informe de calificación</c> (<c>SCRUM-100</c>, <c>ES-15</c>):
/// consolida los cortes de cartera y otros activos de riesgo, genera el asiento de ajuste cuando algún
/// renglón no cubre el 100 % de su provisión mínima (sin compensar bandas), registra la aprobación de los
/// órganos directivo y de control con la firma del representante legal y marca su presentación ante la SEPS.
/// </summary>
public sealed class ServicioElaborarInformeDeCalificacion(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IRiesgoYProvisionesRepositorio repositorio,
    IAsientoContableRepositorio asientos,
    IParametrosVigentes parametrosVigentes,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion)
{
    public const string RolContador = "CONTADOR";
    public const string PermisoElaborarInforme = "d7.elaborar_informe_de_calificacion";
    public const string OperacionElaborarInforme = "D7.ElaborarInformeCalificacion";
    public const string OperacionAprobarInforme = "D7.AprobarInformeCalificacion";
    public const string OperacionPresentarInforme = "D7.PresentarInformeCalificacion";

    private const string TablaInforme = "cre_informe_calificacion";
    private const string CodigoParametroPctConstitucion = "PCT_CONSTITUCION_PROVISION";
    private const string CodigoCuentaGastoConsumo = "440220";
    private const string CodigoCuentaProvisionConsumo = "149910";
    private const string CodigoCuentaGastoMicro = "440240";
    private const string CodigoCuentaProvisionMicro = "149920";

    private readonly IRiesgoYProvisionesRepositorio _repositorio = repositorio;
    private readonly IAsientoContableRepositorio _asientos = asientos;
    private readonly IParametrosVigentes _parametrosVigentes = parametrosVigentes;
    private readonly ISesion _sesion = sesion;

    /// <summary>Elabora el informe trimestral de calificación en estado <c>BORRADOR</c> y genera ajuste si falta cobertura.</summary>
    public Task<RespuestaAplicacion<InformeCalificacionDto>> ElaborarInforme(
        ElaborarInformeCalificacionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<InformeCalificacionDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.FechaCorte,
            comando.GenerarAsientoAjuste,
            Glosa = string.IsNullOrWhiteSpace(comando.GlosaAjuste) ? null : comando.GlosaAjuste.Trim(),
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaElaborarInforme(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Aprueba el informe con firmas, resoluciones de órganos directivo y control y cobertura 100 % por banda.</summary>
    public Task<RespuestaAplicacion<InformeCalificacionDto>> AprobarInforme(
        AprobarInformeCalificacionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<InformeCalificacionDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.InformeCalificacionId,
            comando.FirmadoRepresentante,
            comando.ResolucionDirectivoId,
            comando.ResolucionControlId,
            comando.ArchivoId,
            Recomendaciones = comando.Recomendaciones?.Trim(),
            comando.AsientoId,
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaAprobarInforme(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Registra la fecha de presentación ante la SEPS y transiciona el informe a <c>PRESENTADO</c>.</summary>
    public Task<RespuestaAplicacion<InformeCalificacionDto>> PresentarInforme(
        PresentarInformeCalificacionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<InformeCalificacionDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.InformeCalificacionId,
            comando.FechaPresentacion,
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaPresentarInforme(this, comando, actor.Valor, huella),
            ct);
    }

    /// <summary>Consulta en solo lectura un informe de calificación y sus renglones.</summary>
    public async Task<RespuestaAplicacion<InformeCalificacionDto>> ConsultarInforme(
        Guid informeCalificacionId,
        CancellationToken ct = default)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Desde<InformeCalificacionDto>(actor.Error);
        }

        if (informeCalificacionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<InformeCalificacionDto>(
                CodigosError.PersistenciaValidacion,
                "El identificador del informe de calificación es obligatorio.");
        }

        await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        var autorizado = await AutorizarContadorAsync(tx, actor.Valor, ct).ConfigureAwait(false);
        if (autorizado.EsFallo)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return RespuestaAplicacion.Desde<InformeCalificacionDto>(autorizado.Error);
        }

        var informe = await _repositorio.ObtenerInformePorId(tx, informeCalificacionId, ct).ConfigureAwait(false);
        await tx.Deshacer(ct).ConfigureAwait(false);

        if (informe is null)
        {
            return RespuestaAplicacion.Fallo<InformeCalificacionDto>(
                "E-CRE-INFORME-NO-ENCONTRADO",
                "No se encontró el informe de calificación solicitado.");
        }

        return RespuestaAplicacion.Exito(Proyectar(informe, string.Empty));
    }

    private Resultado<Guid> ValidarSesion()
    {
        if (!_sesion.Autenticada ||
            _sesion.EsSistema ||
            _sesion.UsuarioId is not { } actorId ||
            actorId == Guid.Empty ||
            _sesion.SesionId is not { } sesionId ||
            sesionId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario activa para operar informes de calificación.");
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
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        return actor.Valor;
    }

    private async Task<Resultado> AutorizarContadorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolContador, StringComparer.Ordinal) ||
            !rolesYPermisos.Permisos.Contains(PermisoElaborarInforme, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso d7.elaborar_informe_de_calificacion para esta operación.");
        }

        return Resultado.Exito();
    }

    private static InformeCalificacionDto Proyectar(InformeCalificacion informe, string huella) =>
        new(
            informe.InformeCalificacionId,
            informe.PeriodoContableId,
            informe.FechaCorte,
            informe.ElaboradoPor,
            informe.EstadoComoTexto(),
            informe.FirmadoRepresentante,
            informe.ResolucionDirectivoId,
            informe.ResolucionControlId,
            informe.ArchivoId,
            informe.AsientoId,
            informe.FechaPresentacion,
            informe.Recomendaciones,
            informe.TotalAjusteRequerido.Centavos,
            informe.Renglones.Select(static r => new LineaInformeCalificacionDto(
                r.Renglon,
                r.TipoActivo,
                r.SegmentoId,
                r.Categoria,
                r.Agrupacion,
                r.Saldo.Centavos,
                r.ProvisionRequerida.Centavos,
                r.ProvisionMinima.Centavos,
                r.ProvisionConstituida.Centavos,
                r.AjusteRequerido.Centavos,
                r.Diferencia.Centavos)).ToArray(),
            huella);

    private static string CalcularHuella<T>(T carga) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(carga)));

    private sealed class EstrategiaElaborarInforme(
        ServicioElaborarInformeDeCalificacion padre,
        ElaborarInformeCalificacionComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<InformeCalificacionDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionElaborarInforme;
        public string EntidadTabla => TablaInforme;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => padre.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<InformeCalificacionDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<InformeCalificacionDto>();
            if (!string.Equals(previo.Huella, huella, StringComparison.Ordinal))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado para elaborar otro informe.");
            }

            return previo;
        }

        public async Task<Resultado<SalidaComando<InformeCalificacionDto>>> Ejecutar(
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

            var existente = await padre._repositorio.ObtenerInformePorFecha(tx, comando.FechaCorte, ct).ConfigureAwait(false);
            if (existente is not null)
            {
                return Error.Funcional(
                    CodigosError.PersistenciaDuplicado,
                    "Ya existe un informe de calificación registrado para la fecha de corte indicada.");
            }

            var paramPct = await padre._parametrosVigentes
                .ObtenerVigente(CodigoParametroPctConstitucion, comando.FechaCorte, ct)
                .ConfigureAwait(false);
            if (paramPct is null || paramPct.Valor <= 0)
            {
                return Error.Funcional(
                    "E-REG-PARAMETRO-NO-VIGENTE",
                    "No existe un valor vigente del parámetro PCT_CONSTITUCION_PROVISION para la fecha de corte.");
            }

            var cortes = await padre._repositorio.ListarCortesPorFecha(tx, comando.FechaCorte, ct).ConfigureAwait(false);
            var activos = await padre._repositorio.ListarCalificacionesActivoPorFecha(tx, comando.FechaCorte, ct).ConfigureAwait(false);

            if (cortes.Count == 0 && activos.Count == 0)
            {
                return Error.Funcional(
                    "E-CRE-INFORME-VACIO",
                    "Debe calificar cartera u otros activos de riesgo para la fecha de corte antes de elaborar el informe.");
            }

            var informeRes = InformeCalificacion.CrearBorrador(periodo.PeriodoContableId, comando.FechaCorte, actorId);
            if (informeRes.EsFallo)
            {
                return informeRes.Error;
            }

            var informe = informeRes.Valor;

            foreach (var grupo in cortes.GroupBy(static c => (c.SegmentoId, c.Categoria)))
            {
                var saldo = Dinero.DeCentavos(grupo.Sum(static x => x.SaldoTotalCentavos));
                var requerida = Dinero.DeCentavos(grupo.Sum(static x => x.ProvisionRequeridaCentavos));
                var constituida = Dinero.DeCentavos(grupo.Sum(static x => x.ProvisionConstituidaCentavos));
                var minimaRes = CalculadorProvision.Minima(requerida, paramPct.Valor);
                if (minimaRes.EsFallo)
                {
                    return minimaRes.Error;
                }

                var add = informe.AgregarRenglon(
                    MotorCalificacion.TipoActivoCartera,
                    grupo.Key.SegmentoId,
                    grupo.Key.Categoria,
                    InformeCalificacion.AgrupacionCategoria,
                    saldo,
                    requerida,
                    minimaRes.Valor,
                    constituida);
                if (add.EsFallo)
                {
                    return add.Error;
                }
            }

            foreach (var grupo in activos.GroupBy(static a => (a.TipoActivo, a.Categoria)))
            {
                var saldo = Dinero.DeCentavos(grupo.Sum(static x => x.SaldoCentavos));
                var requerida = Dinero.DeCentavos(grupo.Sum(static x => x.ProvisionRequeridaCentavos));
                var constituida = Dinero.DeCentavos(grupo.Sum(static x => x.ProvisionConstituidaCentavos));
                var minimaRes = CalculadorProvision.Minima(requerida, paramPct.Valor);
                if (minimaRes.EsFallo)
                {
                    return minimaRes.Error;
                }

                var add = informe.AgregarRenglon(
                    grupo.Key.TipoActivo,
                    segmentoId: null,
                    grupo.Key.Categoria,
                    InformeCalificacion.AgrupacionCategoria,
                    saldo,
                    requerida,
                    minimaRes.Valor,
                    constituida);
                if (add.EsFallo)
                {
                    return add.Error;
                }
            }

            await padre._repositorio.InsertarInformeCalificacion(tx, informe, ct).ConfigureAwait(false);
            foreach (var linea in informe.Renglones)
            {
                await padre._repositorio.InsertarLineaInforme(tx, informe.InformeCalificacionId, linea, ct).ConfigureAwait(false);
            }

            if (comando.GenerarAsientoAjuste && informe.TotalAjusteRequerido.Centavos > 0)
            {
                var ajusteAsiento = await GenerarAsientoAjusteProvisionAsync(
                    tx,
                    periodo,
                    informe.TotalAjusteRequerido,
                    ct).ConfigureAwait(false);
                if (ajusteAsiento.EsFallo)
                {
                    return ajusteAsiento.Error;
                }

                var regAjuste = informe.RegistrarAjuste(ajusteAsiento.Valor);
                if (regAjuste.EsFallo)
                {
                    return regAjuste.Error;
                }

                await padre._repositorio
                    .ActualizarAsientoInforme(tx, informe.InformeCalificacionId, ajusteAsiento.Valor, ct)
                    .ConfigureAwait(false);
            }

            var dto = Proyectar(informe, huella);
            return new SalidaComando<InformeCalificacionDto>(informe.InformeCalificacionId.ToString("D"), dto);
        }

        private async Task<Resultado<Guid>> GenerarAsientoAjusteProvisionAsync(
            ITransaccionUnidadDeTrabajo tx,
            PeriodoContableContexto periodo,
            Dinero totalAjuste,
            CancellationToken ct)
        {
            var cuentaDebe = await padre._repositorio
                .ObtenerCuentaContableMovimientoPorCodigo(tx, CodigoCuentaGastoMicro, comando.FechaCorte, ct)
                .ConfigureAwait(false)
                ?? await padre._repositorio
                    .ObtenerCuentaContableMovimientoPorCodigo(tx, CodigoCuentaGastoConsumo, comando.FechaCorte, ct)
                    .ConfigureAwait(false);

            var cuentaHaber = await padre._repositorio
                .ObtenerCuentaContableMovimientoPorCodigo(tx, CodigoCuentaProvisionMicro, comando.FechaCorte, ct)
                .ConfigureAwait(false)
                ?? await padre._repositorio
                    .ObtenerCuentaContableMovimientoPorCodigo(tx, CodigoCuentaProvisionConsumo, comando.FechaCorte, ct)
                    .ConfigureAwait(false);

            if (cuentaDebe is null || cuentaHaber is null)
            {
                return Error.Funcional(
                    CodigosError.Con013,
                    "No se encontraron cuentas vigentes de provisión (4402* / 1499*) para generar el asiento de ajuste.");
            }

            var numero = await padre._asientos.GenerarSiguienteNumeroAsiento(tx, comando.FechaCorte, ct).ConfigureAwait(false);
            var glosa = string.IsNullOrWhiteSpace(comando.GlosaAjuste)
                ? $"Ajuste de provisión al 100 % según informe de calificación al {comando.FechaCorte:yyyy-MM-dd}"
                : comando.GlosaAjuste.Trim();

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
            var d = asiento.Debitar(cuentaDebe.Value, totalAjuste, null, "AJUSTE-PROVISION-INFORME");
            if (d.EsFallo)
            {
                return d.Error;
            }

            var h = asiento.Acreditar(cuentaHaber.Value, totalAjuste, null, "AJUSTE-PROVISION-INFORME");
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

    private sealed class EstrategiaAprobarInforme(
        ServicioElaborarInformeDeCalificacion padre,
        AprobarInformeCalificacionComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<InformeCalificacionDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionAprobarInforme;
        public string EntidadTabla => TablaInforme;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => padre.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<InformeCalificacionDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<InformeCalificacionDto>();
            if (!string.Equals(previo.Huella, huella, StringComparison.Ordinal))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado para otra aprobación de informe.");
            }

            return previo;
        }

        public async Task<Resultado<SalidaComando<InformeCalificacionDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var informe = await padre._repositorio
                .ObtenerInformePorId(tx, comando.InformeCalificacionId, ct)
                .ConfigureAwait(false);
            if (informe is null)
            {
                return Error.Funcional(
                    "E-CRE-INFORME-NO-ENCONTRADO",
                    "No se encontró el informe de calificación solicitado.");
            }

            if (comando.AsientoId is { } asientoExplicito && asientoExplicito != Guid.Empty)
            {
                var reg = informe.RegistrarAjuste(asientoExplicito);
                if (reg.EsFallo)
                {
                    return reg.Error;
                }
            }

            var tipoDirectivo = await padre._repositorio
                .ObtenerTipoOrganoDeResolucion(tx, comando.ResolucionDirectivoId, ct)
                .ConfigureAwait(false);
            var tipoControl = await padre._repositorio
                .ObtenerTipoOrganoDeResolucion(tx, comando.ResolucionControlId, ct)
                .ConfigureAwait(false);

            Dinero? montoAsientoAprobado = null;
            if (informe.AsientoId is { } asientoId)
            {
                var resumenAsiento = await padre._repositorio
                    .ObtenerAsientoProvision(tx, asientoId, ct)
                    .ConfigureAwait(false);

                if (resumenAsiento is not null &&
                    string.Equals(resumenAsiento.Estado, "APROBADO", StringComparison.Ordinal) &&
                    string.Equals(resumenAsiento.Tipo, "PROVISION", StringComparison.Ordinal))
                {
                    montoAsientoAprobado = Dinero.DeCentavos(resumenAsiento.TotalDebeCentavos);
                }
            }

            var aprobacion = informe.Aprobar(
                comando.FirmadoRepresentante,
                comando.ResolucionDirectivoId,
                tipoDirectivo,
                comando.ResolucionControlId,
                tipoControl,
                comando.ArchivoId,
                comando.Recomendaciones,
                montoAsientoAprobado);

            if (aprobacion.EsFallo)
            {
                return aprobacion.Error;
            }

            await padre._repositorio.AprobarInforme(tx, informe, ct).ConfigureAwait(false);
            var dto = Proyectar(informe, huella);
            return new SalidaComando<InformeCalificacionDto>(informe.InformeCalificacionId.ToString("D"), dto);
        }
    }

    private sealed class EstrategiaPresentarInforme(
        ServicioElaborarInformeDeCalificacion padre,
        PresentarInformeCalificacionComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<InformeCalificacionDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionPresentarInforme;
        public string EntidadTabla => TablaInforme;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => padre.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<InformeCalificacionDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<InformeCalificacionDto>();
            if (!string.Equals(previo.Huella, huella, StringComparison.Ordinal))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado para presentar otro informe.");
            }

            return previo;
        }

        public async Task<Resultado<SalidaComando<InformeCalificacionDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var informe = await padre._repositorio
                .ObtenerInformePorId(tx, comando.InformeCalificacionId, ct)
                .ConfigureAwait(false);
            if (informe is null)
            {
                return Error.Funcional(
                    "E-CRE-INFORME-NO-ENCONTRADO",
                    "No se encontró el informe de calificación solicitado.");
            }

            var presentacion = informe.Presentar(comando.FechaPresentacion);
            if (presentacion.EsFallo)
            {
                return presentacion.Error;
            }

            await padre._repositorio
                .PresentarInforme(tx, informe.InformeCalificacionId, comando.FechaPresentacion, ct)
                .ConfigureAwait(false);

            var dto = Proyectar(informe, huella);
            return new SalidaComando<InformeCalificacionDto>(informe.InformeCalificacionId.ToString("D"), dto);
        }
    }
}
