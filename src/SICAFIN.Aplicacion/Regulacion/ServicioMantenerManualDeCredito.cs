using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Productos;


namespace SICAFIN.Aplicacion.Regulacion;

/// <summary>Entrada para registrar un nivel de aprobación del manual de crédito (<c>cre_nivel_aprobacion</c>).</summary>
public sealed record NivelAprobacionEntrada(
    long MontoDesdeCentavos,
    long? MontoHastaCentavos,
    string RiesgoMax,
    Guid OrganoId,
    int FirmasRequeridas);

/// <summary>Entrada para registrar un requisito documental asociado a un producto de crédito (<c>cre_requisito_documental</c>).</summary>
public sealed record RequisitoDocumentalManualEntrada(
    Guid ProductoId,
    string Documento,
    bool Obligatorio,
    bool AplicaGarante);

/// <summary>Respaldo digital del manual de crédito a archivar con huella SHA-256 (<c>cmp_archivo_digital</c>).</summary>
public sealed record ArchivoManualEntrada(
    string Nombre,
    string Clasificacion,
    byte[] Contenido,
    string? HuellaSha256Esperada = null);

/// <summary>Comando idempotente para crear una nueva versión del manual de crédito.</summary>
public sealed record VersionarManualCreditoComando(
    Guid ComandoId,
    Guid ResolucionAprobacionId,
    DateOnly VigenteDesde,
    IReadOnlyList<NivelAprobacionEntrada> NivelesAprobacion,
    DateOnly? FechaUltimaRevision = null,
    DateOnly? FechaEnvioSeps = null,
    Guid? ArchivoId = null,
    ArchivoManualEntrada? NuevoArchivo = null,
    IReadOnlyList<RequisitoDocumentalManualEntrada>? RequisitosDocumentales = null);

/// <summary>Proyección libre de dominio de <see cref="NivelAprobacion"/>.</summary>
public sealed record NivelAprobacionDto(
    Guid NivelId,
    Guid VersionManualId,
    long MontoDesdeCentavos,
    long? MontoHastaCentavos,
    string RiesgoMax,
    Guid OrganoId,
    int FirmasRequeridas,
    DateTimeOffset RegistradoEnUtc);

/// <summary>Proyección libre de dominio de <see cref="RequisitoDocumental"/>.</summary>
public sealed record RequisitoDocumentalManualDto(
    Guid RequisitoDocumentalId,
    Guid ProductoId,
    string Documento,
    bool Obligatorio,
    bool AplicaGarante);

/// <summary>Proyección libre de dominio de <see cref="VersionManualCredito"/>.</summary>
public sealed record VersionManualCreditoDto(
    Guid VersionManualId,
    Guid ManualId,
    int Version,
    Guid ResolucionAprobacionId,
    DateOnly VigenteDesde,
    DateOnly? FechaUltimaRevision,
    DateOnly? FechaEnvioSeps,
    Guid? ArchivoId,
    string? HuellaArchivoSha256,
    IReadOnlyList<NivelAprobacionDto> NivelesAprobacion,
    IReadOnlyList<RequisitoDocumentalManualDto> RequisitosDocumentales);

/// <summary>Proyección libre de dominio del manual de crédito y su historial de versiones.</summary>
public sealed record ManualCreditoDto(
    Guid ManualId,
    string Tipo,
    VersionManualCreditoDto? VersionVigente,
    IReadOnlyList<VersionManualCreditoDto> HistorialVersiones);

/// <summary>
/// Orquestador de Mantener manual de crédito: valida resolución del
/// órgano directivo, crea el manual si no existe, versiona sin sobrescribir historial,
/// registra niveles de aprobación, requisitos documentales y respaldo digital SHA-256 con idempotencia
/// y bitácora encadenada.
/// </summary>
public sealed class ServicioMantenerManualDeCredito(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IManualCreditoRepositorio manuales,
    INivelAprobacionRepositorio niveles,
    IRequisitoDocumentalRepositorio requisitos,
    IArchivoDigitalRepositorio archivos,
    IParametrosVigentes parametrosVigentes,
    ITraductorErrores traductorErrores,
    TimeProvider? reloj = null,
    IAlmacenArchivoDigital? almacen = null)
{
    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;
    public const string RolPermitido = "REPRESENTANTE_LEGAL";
    public const string PermisoMantenerManualDeCredito = "d12.mantener_manual_de_credito";

    private const string TablaVersionManual = "pla_version_manual";

    /// <summary>
    /// Registra una nueva versión del manual de crédito preservando las versiones previas en el historial
    /// (<c>ServicioMantenerManualDeCredito.versionarManual</c>).
    /// </summary>
    public Task<RespuestaAplicacion<VersionManualCreditoDto>> VersionarManual(
        VersionarManualCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<VersionManualCreditoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaVersionarManual(this, comando, actorId),
            ct);
    }

    /// <summary>Consulta el manual de crédito vigente a la fecha de referencia y su historial completo.</summary>
    public async Task<RespuestaAplicacion<ManualCreditoDto?>> ConsultarManualCredito(
        DateOnly? fechaReferencia = null,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<ManualCreditoDto?>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar el manual de crédito.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            try
            {
                var autorizado = await AutorizarActorAsync(tx, usuarioId, ct).ConfigureAwait(false);
                if (autorizado.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return RespuestaAplicacion.Desde(Resultado<ManualCreditoDto?>.Fallo(autorizado.Error));
                }

                var manual = await manuales.ObtenerManualCredito(tx, ct).ConfigureAwait(false);
                if (manual is null)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return RespuestaAplicacion.Exito<ManualCreditoDto?>(null);
                }

                var fechaRef = fechaReferencia
                    ?? await manuales.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false)
                    ?? RelojNegocio.FechaActual(_reloj);

                var huellas = new Dictionary<Guid, string>();
                foreach (var version in manual.Versiones)
                {
                    if (version.ArchivoId is { } archivoId && !huellas.ContainsKey(archivoId))
                    {
                        var archivo = await archivos.ObtenerPorId(tx, archivoId, ct).ConfigureAwait(false);
                        if (archivo is not null)
                        {
                            huellas[archivoId] = archivo.Huella;
                        }
                    }
                }

                var vigente = manual.VersionVigente(fechaRef);
                var historialDto = manual.Versiones
                    .OrderByDescending(static v => v.Version)
                    .Select(v => ProyectarVersionDto(
                        v,
                        v.ArchivoId is { } id && huellas.TryGetValue(id, out var h) ? h : null,
                        []))
                    .ToArray();

                var vigenteDto = vigente is null
                    ? null
                    : historialDto.FirstOrDefault(v => v.VersionManualId == vigente.VersionManualId);

                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Exito<ManualCreditoDto?>(
                    new ManualCreditoDto(manual.ManualId, manual.Tipo, vigenteDto, historialDto));
            }
            catch (DbException ex)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Desde(Resultado<ManualCreditoDto?>.Fallo(traductorErrores.Traducir(ex)));
            }
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde(Resultado<ManualCreditoDto?>.Fallo(traductorErrores.Traducir(ex)));
        }
    }

    private RespuestaAplicacion<T>? ValidarSesionYComando<T>(Guid comandoId, out Guid actorId)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            actorId = Guid.Empty;
            return RespuestaAplicacion.Fallo<T>(
                "E-SEG-SESION",
                "Debe iniciar sesión para mantener el manual de crédito.");
        }

        if (comandoId == Guid.Empty || comandoId.Version != 7)
        {
            actorId = Guid.Empty;
            return RespuestaAplicacion.Fallo<T>(
                "E-COM-COMANDO-ID",
                "Ingrese un identificador de comando UUIDv7 válido.");
        }

        actorId = usuarioId;
        return null;
    }

    private async Task<Resultado> AutorizarActorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolPermitido, StringComparer.Ordinal) ||
            !rolesYPermisos.Permisos.Contains(PermisoMantenerManualDeCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Se requieren el rol Representante Legal y el permiso para mantener el manual de crédito.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<VersionManualCreditoDto>>> EjecutarVersionarAsync(
        ITransaccionUnidadDeTrabajo tx,
        VersionarManualCreditoComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (!await manuales.EsResolucionDeOrganoDirectivoCompetente(tx, comando.ResolucionAprobacionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-COMPETENTE",
                "El versionamiento del manual de crédito requiere una resolución aprobada con cuórum y materia CREDITO o REGLAMENTO del Órgano directivo en sesión no informativa.");
        }

        var fechaOperativa = await manuales.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para versionar el manual de crédito.");
        }

        if (comando.NivelesAprobacion is null || comando.NivelesAprobacion.Count == 0)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-NIVELES",
                "Debe registrar al menos un nivel de aprobación para la nueva versión del manual de crédito.");
        }

        var topeActivos = await parametrosVigentes.TopeActivos(fechaOperativa.Value, ct).ConfigureAwait(false);
        if (topeActivos.EsFallo)
        {
            return topeActivos.Error;
        }

        if (topeActivos.Valor is { } tope)
        {
            foreach (var nivelEntrada in comando.NivelesAprobacion)
            {
                if (Dinero.DeCentavos(nivelEntrada.MontoDesdeCentavos) > tope ||
                    (nivelEntrada.MontoHastaCentavos is { } hasta && Dinero.DeCentavos(hasta) > tope))
                {
                    return Error.Funcional(
                        "E-CRE-NIVEL-SUPERA-TOPE",
                        "Los límites de monto de los niveles de aprobación no pueden superar el tope normativo de activos vigente.");
                }
            }
        }

        var organoIds = comando.NivelesAprobacion.Select(static n => n.OrganoId).ToArray();
        if (!await manuales.ExistenOrganos(tx, organoIds, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-ORGANO-INEXISTENTE",
                "Uno o más órganos referenciados en los niveles de aprobación no existen.");
        }

        var requisitosEntradas = comando.RequisitosDocumentales ?? [];
        foreach (var productoId in requisitosEntradas.Select(static r => r.ProductoId).Distinct())
        {
            if (productoId == Guid.Empty ||
                !await requisitos.ExisteProductoCredito(tx, productoId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-CRE-PRODUCTO-INEXISTENTE",
                    "El producto de crédito asociado al requisito documental no existe.");
            }
        }

        var ahoraUtc = _reloj.GetUtcNow();
        Guid? archivoIdFinal = comando.ArchivoId;
        string? huellaArchivo = null;
        byte[]? contenidoArchivoNuevo = null;

        if (comando.NuevoArchivo is { } nuevoArchivo)
        {
            var clasificacion = ArchivoDigital.ParsearClasificacion(nuevoArchivo.Clasificacion);
            if (clasificacion.EsFallo)
            {
                return clasificacion.Error;
            }

            var politicaRetencionId = await manuales.ObtenerPoliticaRetencionDigital(tx, ct).ConfigureAwait(false);
            if (politicaRetencionId is null)
            {
                return Error.Tecnico(
                    "E-CMP-POLITICA-RETENCION",
                    "No existe una política de retención digital configurada para archivar el manual de crédito.");
            }

            var nuevoArchivoId = Guid.CreateVersion7();
            var archivoRes = ArchivoDigital.RegistrarDocumento(
                nuevoArchivoId,
                nuevoArchivo.Nombre,
                TipoDocumental.Manual,
                clasificacion.Valor,
                nuevoArchivo.Contenido ?? [],
                ahoraUtc,
                actorId,
                politicaRetencionId.Value,
                conservarHasta: null,
                huellaEsperada: nuevoArchivo.HuellaSha256Esperada);

            if (archivoRes.EsFallo)
            {
                return archivoRes.Error;
            }

            await archivos.Insertar(tx, archivoRes.Valor, ct).ConfigureAwait(false);
            archivoIdFinal = archivoRes.Valor.ArchivoId;
            huellaArchivo = archivoRes.Valor.Huella;
            contenidoArchivoNuevo = nuevoArchivo.Contenido;
        }
        else if (archivoIdFinal is { } idExistente)
        {
            var existente = await archivos.ObtenerPorId(tx, idExistente, ct).ConfigureAwait(false);
            if (existente is null)
            {
                return Error.Funcional(
                    "E-CMP-ARCHIVO-INEXISTENTE",
                    "El archivo digital referenciado para el manual de crédito no existe.");
            }

            huellaArchivo = existente.Huella;
        }

        var manual = await manuales.ObtenerManualCredito(tx, ct).ConfigureAwait(false);
        var esManualNuevo = manual is null;
        if (manual is null)
        {
            var manualRes = ManualCredito.Crear(Guid.CreateVersion7());
            if (manualRes.EsFallo)
            {
                return manualRes.Error;
            }

            manual = manualRes.Valor;
        }

        var versionManualId = Guid.CreateVersion7();
        var nivelesConstruidos = new List<NivelAprobacion>(comando.NivelesAprobacion.Count);
        foreach (var entrada in comando.NivelesAprobacion)
        {
            var riesgoRes = NivelAprobacion.ParsearRiesgo(entrada.RiesgoMax);
            if (riesgoRes.EsFallo)
            {
                return riesgoRes.Error;
            }

            var nivelRes = NivelAprobacion.Crear(
                Guid.CreateVersion7(),
                versionManualId,
                Dinero.DeCentavos(entrada.MontoDesdeCentavos),
                entrada.MontoHastaCentavos is { } h ? Dinero.DeCentavos(h) : null,
                riesgoRes.Valor,
                entrada.OrganoId,
                entrada.FirmasRequeridas,
                ahoraUtc);

            if (nivelRes.EsFallo)
            {
                return nivelRes.Error;
            }

            nivelesConstruidos.Add(nivelRes.Valor);
        }

        var requisitosConstruidos = new List<RequisitoDocumental>(requisitosEntradas.Count);
        foreach (var reqEntrada in requisitosEntradas)
        {
            var reqRes = RequisitoDocumental.Crear(
                Guid.CreateVersion7(),
                reqEntrada.ProductoId,
                reqEntrada.Documento,
                reqEntrada.Obligatorio,
                reqEntrada.AplicaGarante);
            if (reqRes.EsFallo)
            {
                return reqRes.Error;
            }

            requisitosConstruidos.Add(reqRes.Valor);
        }

        var versionRes = manual.NuevaVersion(
            versionManualId,
            comando.ResolucionAprobacionId,
            comando.VigenteDesde,
            nivelesConstruidos,
            comando.FechaUltimaRevision,
            comando.FechaEnvioSeps,
            archivoIdFinal);
        if (versionRes.EsFallo)
        {
            return versionRes.Error;
        }

        if (esManualNuevo)
        {
            await manuales.InsertarManual(tx, manual, ct).ConfigureAwait(false);
        }

        var version = versionRes.Valor;
        await manuales.InsertarVersion(tx, version, ct).ConfigureAwait(false);
        await niveles.InsertarLote(tx, version.NivelesAprobacion, ct).ConfigureAwait(false);

        if (requisitosConstruidos.Count > 0)
        {
            await requisitos.InsertarLote(tx, requisitosConstruidos, ct).ConfigureAwait(false);
        }

        if (almacen is not null && archivoIdFinal is { } archivoGuardadoId && contenidoArchivoNuevo is not null)
        {
            await almacen.Guardar(archivoGuardadoId, contenidoArchivoNuevo, ct).ConfigureAwait(false);
        }

        var dto = ProyectarVersionDto(version, huellaArchivo, requisitosConstruidos);
        return new SalidaComando<VersionManualCreditoDto>(version.VersionManualId.ToString("D"), dto);
    }

    private static VersionManualCreditoDto ProyectarVersionDto(
        VersionManualCredito version,
        string? huellaArchivoSha256,
        IReadOnlyList<RequisitoDocumental> requisitosRegistrados) =>
        new(
            version.VersionManualId,
            version.ManualId,
            version.Version,
            version.ResolucionAprobacionId,
            version.VigenteDesde,
            version.FechaUltimaRevision,
            version.FechaEnvioSeps,
            version.ArchivoId,
            huellaArchivoSha256,
            [.. version.NivelesAprobacion.Select(static n => new NivelAprobacionDto(
                n.NivelId,
                n.VersionManualId,
                n.MontoDesde.Centavos,
                n.MontoHasta?.Centavos,
                n.RiesgoComoTexto(),
                n.OrganoId,
                n.FirmasRequeridas,
                n.RegistradoEnUtc))],
            [.. requisitosRegistrados.Select(static r => new RequisitoDocumentalManualDto(
                r.RequisitoDocumentalId,
                r.ProductoId,
                r.Documento,
                r.Obligatorio,
                r.AplicaGarante))]);

    private sealed class EstrategiaVersionarManual(
        ServicioMantenerManualDeCredito servicio,
        VersionarManualCreditoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<VersionManualCreditoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "VERSIONAR_MANUAL_CREDITO";
        public string EntidadTabla => TablaVersionManual;
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<VersionManualCreditoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarVersionarAsync(transaccion, comando, actorId, ct);
    }
}
