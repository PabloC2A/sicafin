using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.Reportes;

/// <summary>Respuesta de aplicación del tablero con indicadores ya agregados.</summary>
public sealed record ResumenTableroPorRolDto(
    DateOnly FechaDesde,
    DateOnly FechaHasta,
    string Agrupacion,
    string RolPrincipal,
    IReadOnlyList<BloqueTableroPorRolDto> Bloques,
    IReadOnlyList<ErrorBloqueTableroDto> ErroresBloques);

/// <summary>Bloque de tablero autorizado para la sesión actual.</summary>
public sealed record BloqueTableroPorRolDto(string Clave, TableroBloqueAgregado Datos, bool MostrarIrAVentanilla);

/// <summary>Error controlado limitado al bloque solicitado.</summary>
public sealed record ErrorBloqueTableroDto(string Clave, string Mensaje);

/// <summary>Consulta del resumen agregado del tablero de acuerdo con los permisos efectivos.</summary>
public sealed class ServicioObtenerResumenTableroPorRol(
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    ITableroIndicadoresRepositorio tablero,
    ITraductorErrores traductor,
    TimeProvider reloj,
    Action<string, string>? registrarAdvertencia = null)
{
    private static readonly string[] ClavesBloque =
    [
        "TURNO_Y_PROYECCION", "SUPERVISION_CAJA", "SOCIOS", "RESUMEN_AHORROS", "RESUMEN_CARTERA",
        "FLUJO_FINANCIERO", "MORA_Y_VENCIMIENTOS", "RANKING_AHORROS", "CONTABILIDAD_Y_TESORERIA",
        "CUMPLIMIENTO_PLA", "GOBIERNO_Y_DERECHOS", "AUDITORIA_Y_SEGURIDAD",
    ];

    /// <summary>Devuelve únicamente bloques autorizados; cada fallo de lectura queda aislado por bloque.</summary>
    public async Task<RespuestaAplicacion<ResumenTableroPorRolDto>> Consultar(
        string? fechaDesde,
        string? fechaHasta,
        string? preset,
        IReadOnlyCollection<string>? bloquesSolicitados,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(tablero);
        ArgumentNullException.ThrowIfNull(traductor);
        ArgumentNullException.ThrowIfNull(reloj);

        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty
            || sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<ResumenTableroPorRolDto>("E-SEG-SESION", "Debe iniciar sesión para consultar el tablero.");
        }

        var hoy = RelojNegocio.FechaActual(reloj);
        var periodo = DeterminarPeriodo(fechaDesde, fechaHasta, preset, hoy);
        if (periodo is null)
        {
            return RespuestaAplicacion.Fallo<ResumenTableroPorRolDto>("E-REP-FECHA", "El período del tablero no es válido.");
        }

        if (bloquesSolicitados is { Count: > 12 }
            || bloquesSolicitados?.Any(b => string.IsNullOrWhiteSpace(b) || b.Length > 60) == true)
        {
            return RespuestaAplicacion.Fallo<ResumenTableroPorRolDto>("E-REP-BLOQUES", "La solicitud contiene bloques no válidos.");
        }

        try
        {
            if (!await tablero.UsuarioActivo(usuarioId, ct).ConfigureAwait(false))
            {
                return RespuestaAplicacion.Fallo<ResumenTableroPorRolDto>("E-SEG-USUARIO-INACTIVO", "El usuario no está activo.");
            }

            var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(usuarioId, ct).ConfigureAwait(false);
            var roles = rolesYPermisos.Roles.ToHashSet(StringComparer.Ordinal);
            var permisos = ExpandirPermisos(rolesYPermisos.Permisos);
            var autorizados = ClavesBloque.Where(clave => EstaAutorizado(clave, roles, permisos)).ToHashSet(StringComparer.Ordinal);
            var pedidos = bloquesSolicitados is { Count: > 0 }
                ? bloquesSolicitados.Where(autorizados.Contains).Distinct(StringComparer.Ordinal).ToArray()
                : [.. autorizados];
            var errores = new List<ErrorBloqueTableroDto>();
            if (bloquesSolicitados is { Count: > 0 })
            {
                foreach (var bloque in bloquesSolicitados.Distinct(StringComparer.Ordinal).Where(b => !autorizados.Contains(b)))
                {
                    errores.Add(new ErrorBloqueTableroDto(bloque, "El bloque solicitado no está autorizado para su sesión."));
                }
            }

            var bloques = new List<BloqueTableroPorRolDto>(pedidos.Length);
            foreach (var bloque in pedidos)
            {
                try
                {
                    var datosBloque = await tablero.ConsultarBloque(bloque, usuarioId, periodo.Value.Desde, periodo.Value.Hasta, ct).ConfigureAwait(false);
                    bloques.Add(new BloqueTableroPorRolDto(bloque, datosBloque, bloque == "TURNO_Y_PROYECCION" && roles.Contains("CAJERO")));
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    registrarAdvertencia?.Invoke(bloque, ex.GetType().Name);
                    errores.Add(new ErrorBloqueTableroDto(bloque, "No fue posible consultar este bloque. Puede reintentarlo."));
                }
            }

            return RespuestaAplicacion.Exito(new ResumenTableroPorRolDto(
                periodo.Value.Desde,
                periodo.Value.Hasta,
                (periodo.Value.Hasta.DayNumber - periodo.Value.Desde.DayNumber) <= 31
                    ? "Diaria"
                    : (periodo.Value.Hasta.DayNumber - periodo.Value.Desde.DayNumber) <= 180 ? "Semanal" : "Mensual",
                roles.OrderBy(r => r, StringComparer.Ordinal).FirstOrDefault() ?? string.Empty,
                bloques,
                errores));
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde<ResumenTableroPorRolDto>(traductor.Traducir(ex));
        }
    }

    private static HashSet<string> ExpandirPermisos(IReadOnlyList<string> codigos)
    {
        var conjunto = new HashSet<string>(StringComparer.Ordinal);
        foreach (var codigo in codigos)
        {
            foreach (var equivalente in PermisosSistema.ExpandirEquivalentes(codigo))
            {
                conjunto.Add(equivalente);
            }
        }

        return conjunto;
    }

    private static bool EstaAutorizado(string bloque, HashSet<string> roles, HashSet<string> permisos) => bloque switch
    {
        "TURNO_Y_PROYECCION" => TieneRol(roles, "CAJERO", "SUPERVISOR", "OPERADOR_INTEGRAL"),
        "SUPERVISION_CAJA" => TieneRol(roles, "SUPERVISOR", "REPRESENTANTE_LEGAL", "AUDITOR", "ADMINISTRADOR_SISTEMA"),
        "SOCIOS" => TieneRol(roles, "REPRESENTANTE_LEGAL", "OPERADOR_INTEGRAL", "AUDITOR", "ADMINISTRADOR_SISTEMA"),
        "RESUMEN_AHORROS" => TieneRol(roles, "REPRESENTANTE_LEGAL", "OPERADOR_INTEGRAL", "AUDITOR", "ADMINISTRADOR_SISTEMA"),
        "RESUMEN_CARTERA" => TieneRol(roles, "OFICIAL_CREDITO", "REPRESENTANTE_LEGAL", "OPERADOR_INTEGRAL", "AUDITOR", "ADMINISTRADOR_SISTEMA")
            || TienePermiso(permisos, "d6.gestionar_cobranza", "d7.calificar_y_provisionar_cartera", "d10.consultar_reportes_contables_basicos", "d10.consultar_otros_reportes_contables"),
        "FLUJO_FINANCIERO" => TieneRol(roles, "REPRESENTANTE_LEGAL", "OPERADOR_INTEGRAL", "CONTADOR", "AUDITOR", "ADMINISTRADOR_SISTEMA"),
        "MORA_Y_VENCIMIENTOS" => TieneRol(roles, "OFICIAL_CREDITO", "REPRESENTANTE_LEGAL", "SUPERVISOR", "AUDITOR", "ADMINISTRADOR_SISTEMA"),
        "RANKING_AHORROS" => TieneRol(roles, "REPRESENTANTE_LEGAL", "AUDITOR"),
        "CONTABILIDAD_Y_TESORERIA" => TieneRol(roles, "CONTADOR", "REPRESENTANTE_LEGAL", "AUDITOR", "ADMINISTRADOR_SISTEMA"),
        "CUMPLIMIENTO_PLA" => TieneRol(roles, "OFICIAL_CUMPLIMIENTO", "AUDITOR"),
        "GOBIERNO_Y_DERECHOS" => TieneRol(roles, "SECRETARIO", "AUDITOR", "ADMINISTRADOR_SISTEMA"),
        "AUDITORIA_Y_SEGURIDAD" => TieneRol(roles, "AUDITOR", "ADMINISTRADOR_SISTEMA"),
        _ => false,
    };

    private static bool TienePermiso(HashSet<string> permisos, params string[] codigos) => codigos.Any(permisos.Contains);

    private static bool TieneRol(HashSet<string> roles, params string[] valores) => valores.Any(roles.Contains);

    private static (DateOnly Desde, DateOnly Hasta)? DeterminarPeriodo(string? desdeTexto, string? hastaTexto, string? preset, DateOnly hoy)
    {
        if (!string.IsNullOrWhiteSpace(desdeTexto) || !string.IsNullOrWhiteSpace(hastaTexto))
        {
            if ((!string.IsNullOrWhiteSpace(desdeTexto) && !DateOnly.TryParseExact(desdeTexto, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _))
                || (!string.IsNullOrWhiteSpace(hastaTexto) && !DateOnly.TryParseExact(hastaTexto, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _)))
            {
                return null;
            }

            var hasta = string.IsNullOrWhiteSpace(hastaTexto) ? hoy : DateOnly.ParseExact(hastaTexto, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            var desde = string.IsNullOrWhiteSpace(desdeTexto) ? DateOnly.FromDayNumber(Math.Max(0, hasta.DayNumber - 29)) : DateOnly.ParseExact(desdeTexto, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            return desde <= hasta && hasta <= hoy && (hasta.DayNumber - desde.DayNumber) <= 366 ? (desde, hasta) : null;
        }

        if (string.Equals(preset, "PERSONALIZADO", StringComparison.Ordinal))
        {
            return null;
        }

        var rango = preset switch
        {
            "30D" or null or "" => (hoy.AddDays(-29), hoy),
            "90D" => (hoy.AddDays(-89), hoy),
            "6M" => (hoy.AddMonths(-6).AddDays(1), hoy),
            "12M" => (hoy.AddMonths(-12).AddDays(1), hoy),
            "ANIO" => (new DateOnly(hoy.Year, 1, 1), hoy),
            _ => ((DateOnly Desde, DateOnly Hasta)?)null,
        };
        return rango;
    }
}
