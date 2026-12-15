using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Reportes;


namespace SICAFIN.Aplicacion.Reportes;

/// <summary>Definición de entrada de un campo de estructura regulatoria.</summary>
public sealed record CampoEstructuraEntrada(
    int Orden,
    string Nombre,
    string Dominio,
    int Longitud,
    bool Obligatorio,
    string Origen,
    Guid? CatalogoId = null);

/// <summary>Definición de entrada de una regla de cuadre contable.</summary>
public sealed record ReglaCuadreEntrada(
    string Descripcion,
    Guid CuentaContableId,
    string Filtro,
    long ToleranciaCentavos = 0L);

/// <summary>Comando idempotente para configurar una versión de estructura regulatoria.</summary>
public sealed record ConfigurarEstructuraReporteComando(
    Guid ComandoId,
    Guid EnteId,
    string Codigo,
    string VersionManual,
    string Formato,
    string PatronNombre,
    string Aplicabilidad,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null,
    Guid? RequiereEstructuraId = null,
    Guid? CerrarEstructuraAnteriorId = null,
    DateOnly? FechaCierreAnterior = null,
    IReadOnlyList<CampoEstructuraEntrada>? Campos = null,
    IReadOnlyList<ReglaCuadreEntrada>? ReglasCuadre = null);

/// <summary>Proyección de salida de una estructura de reporte configurada.</summary>
public sealed record EstructuraReporteConfiguradaDto(
    Guid EstructuraId,
    Guid EnteId,
    string Codigo,
    string VersionManual,
    string Formato,
    string PatronNombre,
    string Aplicabilidad,
    Guid? RequiereEstructuraId,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    int CantidadCampos,
    int CantidadReglasCuadre);

/// <summary>
/// Caso de uso Configurar estructuras de reporte (<c>N-05</c>):
/// registra estructuras regulatorias versionadas (<c>rep_estructura_reporte</c>) con sus campos
/// (<c>rep_campo_estructura</c>) y reglas de cuadre contable (<c>rep_regla_cuadre</c>).
/// </summary>
public sealed class ServicioConfigurarEstructurasDeReporte(
    EjecutorComandoIdempotente ejecutor,
    IReportesEIndicadoresRepositorio repositorio,
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones)
{
    /// <summary>Permiso funcional requerido para configurar estructuras de reporte.</summary>
    public const string PermisoConfigurarEstructuras = "d10.configurar_estructuras_de_reporte";

    private const string OperacionConfigurar = "D10.ConfigurarEstructuraReporte";
    private const string TablaEstructura = "rep_estructura_reporte";

    /// <summary>Configura una nueva estructura de reporte con sus campos y reglas de cuadre de forma atómica e idempotente.</summary>
    public Task<RespuestaAplicacion<EstructuraReporteConfiguradaDto>> ConfigurarEstructura(
        ConfigurarEstructuraReporteComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EstructuraReporteConfiguradaDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para configurar estructuras de reporte."));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EstructuraReporteConfiguradaDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7."));
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaConfigurarEstructura(this, comando, actorId),
            ct);
    }

    /// <summary>Lista las estructuras de reporte configuradas (solo lectura).</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<EstructuraReporteConfiguradaDto>>> ListarEstructuras(
        string? codigoFiltro = null,
        bool soloVigentes = false,
        DateOnly? fechaReferencia = null,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<EstructuraReporteConfiguradaDto>>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar estructuras de reporte.");
        }

        await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            if (!sesion.EsSistema)
            {
                var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
                var autorizado = rolesYPermisos.Permisos.Contains(PermisoConfigurarEstructuras, StringComparer.Ordinal)
                    || rolesYPermisos.Roles.Contains("CONTADOR", StringComparer.Ordinal)
                    || rolesYPermisos.Roles.Contains("ADMINISTRADOR_SISTEMA", StringComparer.Ordinal)
                    || rolesYPermisos.Roles.Contains("AUDITOR", StringComparer.Ordinal);
                if (!autorizado)
                {
                    return RespuestaAplicacion.Fallo<IReadOnlyList<EstructuraReporteConfiguradaDto>>(
                        "E-SEG-PERMISO-DENEGADO",
                        "No cuenta con autorización vigente para consultar estructuras de reporte.");
                }
            }

            var estructuras = await repositorio.ListarEstructuras(tx, codigoFiltro, soloVigentes, fechaReferencia, ct)
                .ConfigureAwait(false);

            var salida = new List<EstructuraReporteConfiguradaDto>(estructuras.Count);
            foreach (var est in estructuras)
            {
                var campos = await repositorio.ListarCamposEstructura(tx, est.EstructuraId, ct).ConfigureAwait(false);
                var reglas = await repositorio.ListarReglasCuadre(tx, est.EstructuraId, ct).ConfigureAwait(false);
                salida.Add(MapearDto(est, campos.Count, reglas.Count));
            }

            return RespuestaAplicacion.Exito<IReadOnlyList<EstructuraReporteConfiguradaDto>>(salida);
        }
        finally
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
        }
    }

    private async Task<Resultado> AutorizarEscrituraAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        if (sesion.EsSistema)
        {
            return Resultado.Exito();
        }

        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return rolesYPermisos.Permisos.Contains(PermisoConfigurarEstructuras, StringComparer.Ordinal)
            ? Resultado.Exito()
            : Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                $"El usuario no cuenta con el permiso {PermisoConfigurarEstructuras}.");
    }

    private async Task<Resultado<SalidaComando<EstructuraReporteConfiguradaDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        ConfigurarEstructuraReporteComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        var autorizacion = await AutorizarEscrituraAsync(tx, actorId, ct).ConfigureAwait(false);
        if (autorizacion.EsFallo)
        {
            return autorizacion.Error;
        }

        var formatoRes = EstructuraReporte.ParsearFormato(comando.Formato);
        if (formatoRes.EsFallo)
        {
            return formatoRes.Error;
        }

        var aplicabilidadRes = EstructuraReporte.ParsearAplicabilidad(comando.Aplicabilidad);
        if (aplicabilidadRes.EsFallo)
        {
            return aplicabilidadRes.Error;
        }

        if (comando.CerrarEstructuraAnteriorId is { } anteriorId && anteriorId != Guid.Empty)
        {
            var fechaCierre = comando.FechaCierreAnterior ?? comando.VigenteDesde.AddDays(-1);
            await repositorio.CerrarVigenciaEstructura(tx, anteriorId, fechaCierre, ct).ConfigureAwait(false);
        }

        var estructuraRes = EstructuraReporte.Crear(
            comando.EnteId,
            comando.Codigo,
            comando.VersionManual,
            formatoRes.Valor,
            comando.PatronNombre,
            aplicabilidadRes.Valor,
            comando.VigenteDesde,
            comando.VigenteHasta,
            comando.RequiereEstructuraId);
        if (estructuraRes.EsFallo)
        {
            return estructuraRes.Error;
        }

        var estructura = estructuraRes.Valor;
        await repositorio.InsertarEstructura(tx, estructura, ct).ConfigureAwait(false);

        var camposEntrada = comando.Campos ?? [];
        foreach (var item in camposEntrada)
        {
            var dominioRes = CampoEstructura.ParsearDominio(item.Dominio);
            if (dominioRes.EsFallo)
            {
                return dominioRes.Error;
            }

            var campoRes = CampoEstructura.Crear(
                estructura.EstructuraId,
                item.Orden,
                item.Nombre,
                dominioRes.Valor,
                item.Longitud,
                item.Obligatorio,
                item.Origen,
                item.CatalogoId);
            if (campoRes.EsFallo)
            {
                return campoRes.Error;
            }

            await repositorio.InsertarCampoEstructura(tx, campoRes.Valor, ct).ConfigureAwait(false);
        }

        var reglasEntrada = comando.ReglasCuadre ?? [];
        foreach (var item in reglasEntrada)
        {
            var reglaRes = ReglaCuadre.Crear(
                estructura.EstructuraId,
                item.Descripcion,
                item.CuentaContableId,
                item.Filtro,
                item.ToleranciaCentavos);
            if (reglaRes.EsFallo)
            {
                return reglaRes.Error;
            }

            await repositorio.InsertarReglaCuadre(tx, reglaRes.Valor, ct).ConfigureAwait(false);
        }

        var dto = MapearDto(estructura, camposEntrada.Count, reglasEntrada.Count);
        return new SalidaComando<EstructuraReporteConfiguradaDto>(estructura.EstructuraId.ToString("D"), dto);
    }

    private static EstructuraReporteConfiguradaDto MapearDto(
        EstructuraReporte est,
        int cantidadCampos,
        int cantidadReglas) =>
        new(
            est.EstructuraId,
            est.EnteId,
            est.Codigo,
            est.VersionManual,
            est.FormatoComoTexto(),
            est.PatronNombre,
            est.AplicabilidadComoTexto(),
            est.RequiereEstructuraId,
            est.VigenteDesde,
            est.VigenteHasta,
            cantidadCampos,
            cantidadReglas);

    private sealed class EstrategiaConfigurarEstructura(
        ServicioConfigurarEstructurasDeReporte servicio,
        ConfigurarEstructuraReporteComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<EstructuraReporteConfiguradaDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionConfigurar;
        public string EntidadTabla => TablaEstructura;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarEscrituraAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<EstructuraReporteConfiguradaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct) =>
            servicio.EjecutarEnTransaccionAsync(tx, comando, actorId, ct);
    }
}
